using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using FCloud3.Services.Ai;
using Microsoft.Extensions.AI;
using OpenAI;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 问题清单 14 的集成级验证，锁定两个外部依赖假设：
    /// 1. 管线级：MEAI UseFunctionInvocation 流式聚合会把 TextReasoningContent 保留进
    ///    工具调用循环第二轮的 assistant 消息，且 PrepareMessagesForProvider 在管线中位置正确；
    /// 2. 传输级：OpenAI 适配器对 ChatMessage.RawRepresentation 的透传机制使
    ///    reasoning_content 出现在最终 HTTP 请求体中。
    /// </summary>
    [TestClass]
    public class AiChatReasoningIntegrationTest
    {
        /// <summary>
        /// 模拟思考模型供应商的流式假客户端：第一轮返回思考 delta + 工具调用，第二轮返回文本。
        /// </summary>
        private class FakeThinkingClient(AIFunction func) : IChatClient
        {
            public List<List<ChatMessage>> ReceivedRequests { get; } = [];
            private int _callCount;

            public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                ReceivedRequests.Add(messages.ToList());
                _callCount++;
                await Task.Yield();
                if (_callCount == 1)
                {
                    // 思考内容分两个 delta 到达，模拟真实流式响应
                    yield return new ChatResponseUpdate(ChatRole.Assistant, (string?)null)
                        { Contents = [new TextReasoningContent("用户在问词条，")] };
                    yield return new ChatResponseUpdate(ChatRole.Assistant, (string?)null)
                        { Contents = [new TextReasoningContent("我应该先搜索")] };
                    yield return new ChatResponseUpdate
                    {
                        Role = ChatRole.Assistant,
                        Contents = [new FunctionCallContent("call_1", func.Name,
                            new Dictionary<string, object?> { ["keyword"] = "测试" })],
                        FinishReason = ChatFinishReason.ToolCalls
                    };
                }
                else
                {
                    yield return new ChatResponseUpdate(ChatRole.Assistant, "搜索完成，结果如下")
                        { FinishReason = ChatFinishReason.Stop };
                }
            }

            public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
                ChatOptions? options = null, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public object? GetService(Type serviceType, object? serviceKey = null) => null;
            public void Dispose() { }
        }

        /// <summary>截获请求体并返回固定响应的假 HTTP 处理器。</summary>
        private class CapturingHandler : HttpMessageHandler
        {
            public string? LastRequestBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequestBody = request.Content is null
                    ? null
                    : await request.Content.ReadAsStringAsync(cancellationToken);
                const string completionJson = """
                    {"id":"chatcmpl-fake","object":"chat.completion","created":0,"model":"kimi-k2-thinking",
                     "choices":[{"index":0,"message":{"role":"assistant","content":"完成"},"finish_reason":"stop"}]}
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(completionJson, Encoding.UTF8, "application/json")
                };
            }
        }

        [TestMethod]
        public async Task FunctionInvocationLoop_AssistantMessageGetsReasoningWrittenBack()
        {
            var func = AIFunctionFactory.Create(
                (string keyword) => $"找到词条:{keyword}", name: "search_wiki");
            var fake = new FakeThinkingClient(func);
            // 与 AiChatService 相同的管线结构：工具调用循环在外，消息修正在内
            var client = fake.AsBuilder()
                .UseFunctionInvocation()
                .Use(
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        next.GetResponseAsync(AiChatService.PrepareMessagesForProvider(msgs), opts, ct),
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        next.GetStreamingResponseAsync(AiChatService.PrepareMessagesForProvider(msgs), opts, ct))
                .Build();

            var finalText = new StringBuilder();
            await foreach (var update in client.GetStreamingResponseAsync(
                [new ChatMessage(ChatRole.User, "帮我查一下")], new ChatOptions { Tools = [func] }))
            {
                finalText.Append(update.Text);
            }

            Assert.AreEqual("搜索完成，结果如下", finalText.ToString());
            // 工具调用循环发起了第二轮请求
            Assert.AreEqual(2, fake.ReceivedRequests.Count);
            var secondRequest = fake.ReceivedRequests[1];

            // 第二轮请求中的 assistant 消息：思考 delta 已聚合，且被中间件转换
            var assistantMsg = secondRequest.First(m => m.Role == ChatRole.Assistant);
            Assert.IsInstanceOfType<OpenAI.Chat.AssistantChatMessage>(assistantMsg.RawRepresentation);
            using var doc = JsonDocument.Parse(ModelReaderWriter.Write(
                (OpenAI.Chat.AssistantChatMessage)assistantMsg.RawRepresentation!).ToString());
            Assert.AreEqual("用户在问词条，我应该先搜索",
                doc.RootElement.GetProperty("reasoning_content").GetString());
            Assert.AreEqual(1, doc.RootElement.GetProperty("tool_calls").GetArrayLength());

            // tool 结果消息原样透传，不被中间件修改
            var toolMsg = secondRequest.First(m => m.Role == ChatRole.Tool);
            Assert.IsNull(toolMsg.RawRepresentation);
            var result = toolMsg.Contents.OfType<FunctionResultContent>().Single();
            Assert.AreEqual("call_1", result.CallId);
            // MEAI 会把工具返回值序列化为 JsonElement
            Assert.AreEqual("找到词条:测试", (result.Result as JsonElement?)?.GetString());
        }

        [TestMethod]
        public async Task OpenAiAdapter_RequestBodyContainsReasoningContent()
        {
            var handler = new CapturingHandler();
            var openai = new OpenAIClient(
                new ApiKeyCredential("fake-key"),
                new OpenAIClientOptions
                {
                    Endpoint = new Uri("http://localhost/v1"),
                    Transport = new HttpClientPipelineTransport(new HttpClient(handler))
                });
            var chatClient = openai.GetChatClient("kimi-k2-thinking").AsIChatClient();

            // 含特殊字符的思考内容，同时验证 JsonPatch 写入的转义正确性
            const string reasoning = "思考：含\"引号\"和\n换行";
            var toolCallMsg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent(reasoning),
                new FunctionCallContent("call_1", "search_wiki",
                    new Dictionary<string, object?> { ["keyword"] = "测试" })
            ]);
            List<ChatMessage> messages =
            [
                new ChatMessage(ChatRole.User, "查一下"),
                .. AiChatService.PrepareMessagesForProvider([toolCallMsg]),
                new ChatMessage(ChatRole.Tool,
                    [new FunctionResultContent("call_1", "搜索结果")])
            ];

            await chatClient.GetResponseAsync(messages);

            Assert.IsNotNull(handler.LastRequestBody);
            using var doc = JsonDocument.Parse(handler.LastRequestBody);
            JsonElement? assistantWithTools = null;
            foreach (var m in doc.RootElement.GetProperty("messages").EnumerateArray())
            {
                if (m.GetProperty("role").GetString() == "assistant" &&
                    m.TryGetProperty("tool_calls", out _))
                {
                    assistantWithTools = m.Clone();
                }
            }
            Assert.IsTrue(assistantWithTools.HasValue, "请求体中未找到带 tool_calls 的 assistant 消息");
            Assert.AreEqual(reasoning,
                assistantWithTools.Value.GetProperty("reasoning_content").GetString());
            Assert.AreEqual("call_1",
                assistantWithTools.Value.GetProperty("tool_calls")[0].GetProperty("id").GetString());
        }
    }
}
