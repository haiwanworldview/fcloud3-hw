using System.Runtime.CompilerServices;
using FCloud3.Services.Ai;
using Microsoft.Extensions.AI;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="ConversationContextCapture"/>（问题清单 15）的捕获行为：
    /// 只在响应以最终答复正常结束时写入缓存，且写入内容是"请求消息 + 响应消息"的完整序列。
    /// </summary>
    [TestClass]
    public class ConversationContextCaptureTest
    {
        /// <summary>按脚本逐次返回流式响应的假客户端，记录每次收到的请求消息。</summary>
        private class ScriptedClient(Queue<List<ChatResponseUpdate>> script) : IChatClient
        {
            public List<List<ChatMessage>> Requests { get; } = [];
            public bool ThrowAtEnd { get; set; }

            public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                Requests.Add(messages.ToList());
                foreach (var update in script.Dequeue())
                {
                    await Task.Yield();
                    yield return update;
                }
                if (ThrowAtEnd)
                    throw new InvalidOperationException("模拟供应商故障");
            }

            public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
                ChatOptions? options = null, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public object? GetService(Type serviceType, object? serviceKey = null) => null;
            public void Dispose() { }
        }

        private const string Model = "kimi-k2-thinking";
        private const string Prompt = "系统提示";
        private const string Url = "https://api.example.com/v1";

        private static ConversationContextCapture CreateCapture(AiConversationContextCache cache,
            int conversationId = 42, int expectedDbCount = 6, int wikiItemId = 0)
            => new(cache, conversationId, Model, Prompt, Url, expectedDbCount, wikiItemId, null);

        private static async Task Drain(IAsyncEnumerable<ChatResponseUpdate> stream)
        {
            await foreach (var _ in stream) { }
        }

        [TestMethod]
        public async Task FinalAnswerResponse_WritesFullContextToCache()
        {
            var cache = new AiConversationContextCache();
            var capture = CreateCapture(cache);

            // 模拟工具调用循环的两轮迭代
            var iter1Request = new List<ChatMessage> { new(ChatRole.User, "查一下") };
            var iter1Response = new List<ChatResponseUpdate>
            {
                new(ChatRole.Assistant, (string?)null)
                    { Contents = [new TextReasoningContent("先搜索")] },
                new()
                {
                    Role = ChatRole.Assistant,
                    Contents = [new FunctionCallContent("call_1", "search_wiki",
                        new Dictionary<string, object?> { ["keyword"] = "测试" })],
                    FinishReason = ChatFinishReason.ToolCalls
                }
            };
            var assistantWithCall = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("先搜索"),
                new FunctionCallContent("call_1", "search_wiki",
                    new Dictionary<string, object?> { ["keyword"] = "测试" })
            ]);
            var toolResult = new ChatMessage(ChatRole.Tool,
                [new FunctionResultContent("call_1", "搜索结果")]);
            var iter2Request = new List<ChatMessage> { iter1Request[0], assistantWithCall, toolResult };
            var iter2Response = new List<ChatResponseUpdate>
            {
                new(ChatRole.Assistant, (string?)null)
                    { Contents = [new TextReasoningContent("根据结果回答")] },
                new(ChatRole.Assistant, "这是最终答复")
                    { FinishReason = ChatFinishReason.Stop }
            };
            var client = new ScriptedClient(new([iter1Response, iter2Response]));

            // 第一轮：以工具调用收尾，不应写缓存
            await Drain(capture.ProcessStreaming(iter1Request, null, client, CancellationToken.None));
            Assert.IsFalse(cache.TryGet(42, Model, Prompt, Url, 6, 0, out _),
                "以工具调用收尾的响应不应写入缓存");

            // 第二轮：以最终答复收尾，应写入"请求 + 响应"完整序列
            await Drain(capture.ProcessStreaming(iter2Request, null, client, CancellationToken.None));
            Assert.IsTrue(cache.TryGet(42, Model, Prompt, Url, 6, 0, out var cached));
            Assert.IsNotNull(cached);

            // 完整序列：user → assistant(思考+工具调用) → tool(结果) → assistant(思考+最终答复)
            Assert.AreEqual(4, cached.Count);
            Assert.AreEqual(ChatRole.User, cached[0].Role);
            Assert.AreEqual(ChatRole.Assistant, cached[1].Role);
            Assert.IsTrue(cached[1].Contents.Any(c => c is FunctionCallContent));
            Assert.IsTrue(cached[1].Contents.Any(c => c is TextReasoningContent));
            Assert.AreEqual(ChatRole.Tool, cached[2].Role);
            Assert.IsTrue(cached[2].Contents.Any(c => c is FunctionResultContent));
            Assert.AreEqual(ChatRole.Assistant, cached[3].Role);
            Assert.AreEqual("这是最终答复", cached[3].Text);
            Assert.IsTrue(cached[3].Contents.Any(c => c is TextReasoningContent));

            // 漂移校验：DB 计数不符时不命中
            Assert.IsFalse(cache.TryGet(42, Model, Prompt, Url, 7, 0, out _));
        }

        [TestMethod]
        public async Task FailedStream_DoesNotWriteCache()
        {
            var cache = new AiConversationContextCache();
            var capture = CreateCapture(cache);
            var response = new List<ChatResponseUpdate>
            {
                new(ChatRole.Assistant, "写了一半")
            };
            var client = new ScriptedClient(new([response])) { ThrowAtEnd = true };

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
                await Drain(capture.ProcessStreaming([new(ChatRole.User, "hi")], null, client,
                    CancellationToken.None)));
            Assert.IsFalse(cache.TryGet(42, Model, Prompt, Url, 6, 0, out _));
        }

        [TestMethod]
        public async Task ToolCallResponseWithoutFinishReason_DoesNotWriteCache()
        {
            // 部分供应商可能不回传 finish_reason；只要响应含工具调用就不应缓存（避免悬挂 tool_call）
            var cache = new AiConversationContextCache();
            var capture = CreateCapture(cache);
            var response = new List<ChatResponseUpdate>
            {
                new()
                {
                    Role = ChatRole.Assistant,
                    Contents = [new FunctionCallContent("call_1", "search_wiki",
                        new Dictionary<string, object?>())]
                }
            };
            var client = new ScriptedClient(new([response]));

            await Drain(capture.ProcessStreaming([new(ChatRole.User, "hi")], null, client,
                CancellationToken.None));
            Assert.IsFalse(cache.TryGet(42, Model, Prompt, Url, 6, 0, out _));
        }
    }
}
