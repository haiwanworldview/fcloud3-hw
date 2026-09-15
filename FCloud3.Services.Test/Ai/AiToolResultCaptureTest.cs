using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using FCloud3.Services.Ai;
using Microsoft.Extensions.AI;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiChatService.CaptureToolResults"/> 对 FunctionInvoker 的包装：
    /// 正常执行回调 CallId + 结果、异常路径记录错误并继续抛出、复杂结果序列化为 JSON；
    /// 并以与生产相同的管线结构（FakeClient + UseFunctionInvocation）做集成验证，
    /// 锁定"替换 FunctionInvoker 不破坏工具调用循环"的假设
    /// </summary>
    [TestClass]
    public class AiToolResultCaptureTest
    {
        /// <summary>不发起真实请求的桩客户端（仅在管线测试中充当最内层）</summary>
        private class StubInnerClient : IChatClient
        {
            public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
                ChatOptions? options = null, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public object? GetService(Type serviceType, object? serviceKey = null) => null;
            public void Dispose() { }
        }

        [TestMethod]
        public async Task InvokeSuccess_CallbacksCallIdAndResult()
        {
            var captured = new List<(string? CallId, string? Result)>();
            var client = new FunctionInvokingChatClient(new StubInnerClient());
            AiChatService.CaptureToolResults((callId, result) => captured.Add((callId, result)))(client);

            var func = AIFunctionFactory.Create(
                (string keyword) => $"找到词条:{keyword}", name: "search_wiki");
            var args = new Dictionary<string, object?> { ["keyword"] = "甲" };
            var ctx = new FunctionInvocationContext
            {
                Function = func,
                Arguments = new AIFunctionArguments(args),
                CallContent = new FunctionCallContent("call_1", "search_wiki", args)
            };

            var result = await client.FunctionInvoker!(ctx, CancellationToken.None);

            // AIFunction.InvokeAsync 的返回值经 JSON 编组为 JsonElement，字符串取原值
            Assert.AreEqual("找到词条:甲", result?.ToString());
            Assert.AreEqual(1, captured.Count);
            Assert.AreEqual("call_1", captured[0].CallId);
            Assert.AreEqual("找到词条:甲", captured[0].Result);
        }

        [TestMethod]
        public async Task InvokeThrows_RecordsErrorAndRethrows()
        {
            var captured = new List<(string? CallId, string? Result)>();
            var client = new FunctionInvokingChatClient(new StubInnerClient());
            AiChatService.CaptureToolResults((callId, result) => captured.Add((callId, result)))(client);

            var func = AIFunctionFactory.Create(
                new Func<string, string>(keyword => throw new InvalidOperationException("数据库挂了")),
                name: "search_wiki");
            var args = new Dictionary<string, object?> { ["keyword"] = "甲" };
            var ctx = new FunctionInvocationContext
            {
                Function = func,
                Arguments = new AIFunctionArguments(args),
                CallContent = new FunctionCallContent("call_1", "search_wiki", args)
            };

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => client.FunctionInvoker!(ctx, CancellationToken.None).AsTask());

            Assert.AreEqual(1, captured.Count);
            Assert.AreEqual("call_1", captured[0].CallId);
            StringAssert.Contains(captured[0].Result, "工具执行出错");
            StringAssert.Contains(captured[0].Result, "数据库挂了");
        }

        [TestMethod]
        public void FormatToolResult_StringRaw_JsonElementUnwrapped_OthersJson_NullPassthrough()
        {
            Assert.IsNull(AiChatService.FormatToolResult(null));
            Assert.AreEqual("原文", AiChatService.FormatToolResult("原文"));

            // AIFunction.InvokeAsync 的实际返回形态：JSON 编组后的 JsonElement
            var strElement = JsonDocument.Parse("\"编组字符串\"").RootElement;
            Assert.AreEqual("编组字符串", AiChatService.FormatToolResult(strElement));
            var arrElement = JsonDocument.Parse("[1,2]").RootElement;
            Assert.AreEqual("[1,2]", AiChatService.FormatToolResult(arrElement));

            var json = AiChatService.FormatToolResult(new List<int> { 1, 2 });
            Assert.AreEqual("[1,2]", json);
        }

        /// <summary>
        /// 与生产管线同构的集成验证：假客户端第一轮返回工具调用、第二轮返回文本，
        /// CaptureToolResults 接入 UseFunctionInvocation 后，工具循环正常完成且结果回填进会话
        /// </summary>
        private class FakeToolCallingClient(AIFunction func) : IChatClient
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

        [TestMethod]
        public async Task PipelineWithCapture_InvocationLoopCompletesAndSessionGetsResult()
        {
            var func = AIFunctionFactory.Create(
                (string keyword) => $"找到词条:{keyword}", name: "search_wiki");
            var fake = new FakeToolCallingClient(func);
            var session = new AiGenerationSessionManager.GenerationSession(1, 100);

            // 与 AiChatService 生产管线相同的工具中间件接线
            var client = fake.AsBuilder()
                .UseFunctionInvocation(configure: AiChatService.CaptureToolResults(session.CompleteToolCall))
                .Build();

            var finalText = new StringBuilder();
            await foreach (var update in client.GetStreamingResponseAsync(
                [new ChatMessage(ChatRole.User, "帮我查一下")], new ChatOptions { Tools = [func] }))
            {
                finalText.Append(update.Text);
                // 模拟生产中的流式消费：从更新里记录工具调用（含 CallId）
                foreach (var content in update.Contents ?? [])
                {
                    if (content is FunctionCallContent fc && !string.IsNullOrEmpty(fc.Name))
                    {
                        var args = fc.Arguments is not null ? JsonSerializer.Serialize(fc.Arguments) : "";
                        session.AddToolCall(fc.Name, args, fc.CallId);
                    }
                }
            }

            Assert.AreEqual("搜索完成，结果如下", finalText.ToString());
            // 工具调用循环发起了第二轮请求：替换 FunctionInvoker 未破坏中间件行为
            Assert.AreEqual(2, fake.ReceivedRequests.Count);
            // 第二轮请求携带了 tool 结果消息，说明结果确实经过了我们的 invoker
            var toolMsg = fake.ReceivedRequests[1].First(m => m.Role == ChatRole.Tool);
            var resultContent = toolMsg.Contents.OfType<FunctionResultContent>().Single();
            Assert.AreEqual("找到词条:测试", resultContent.Result?.ToString());

            var calls = session.ToolCallsSnapshot();
            Assert.AreEqual(1, calls.Count);
            Assert.AreEqual("call_1", calls[0].CallId);
            Assert.AreEqual("找到词条:测试", calls[0].Result);
        }
    }
}
