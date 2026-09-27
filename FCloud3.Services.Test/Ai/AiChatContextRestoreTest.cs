using System.Runtime.CompilerServices;
using FCloud3.DbContexts;
using FCloud3.Entities.Ai;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Ai;
using FCloud3.Services.Identities;
using FCloud3.Services.Test.TestSupport;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiChatService.StartGeneration"/> + <see cref="AiChatService.Subscribe"/>
    /// 的上下文还原组装逻辑（问题清单 15）：缓存命中时用上一轮完整消息序列（含工具调用/工具结果/思考内容）作为前缀，
    /// 未命中或漂移时回退为 DB 纯文本回放。
    /// </summary>
    [TestClass]
    public class AiChatContextRestoreTest
    {
        /// <summary>按脚本逐次返回流式响应的假客户端，记录每次收到的请求消息。</summary>
        private class ScriptedClient(
            Queue<List<ChatResponseUpdate>> script, List<List<ChatMessage>> received) : IChatClient
        {
            public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                [EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                received.Add(messages.ToList());
                foreach (var update in script.Dequeue())
                {
                    await Task.Yield();
                    yield return update;
                }
            }

            public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
                ChatOptions? options = null, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public object? GetService(Type serviceType, object? serviceKey = null) => null;
            public void Dispose() { }
        }

        private class PassThroughEncryption : IAiApiKeyEncryption
        {
            public string Encrypt(string? plainText) => plainText ?? "";
            public string Decrypt(string? cipherText) => cipherText ?? "";
            public bool IsEncrypted(string? value) => false;
        }

        /// <summary>替换聊天客户端创建为脚本化假客户端的 AiChatService。</summary>
        private class TestableAiChatService(
            AiInstanceConfigService configService,
            AiToolService toolService,
            AiConversationRepo conversationRepo,
            AiMessageRepo messageRepo,
            AiUsageRecorder usageRecorder,
            AiUsageService usageService,
            WikiItemRepo wikiItemRepo,
            AiConversationContextCache contextCache,
            AiGenerationSessionManager sessionManager,
            IOperatingUserIdProvider userIdProvider,
            ILogger<AiChatService> logger,
            Queue<List<ChatResponseUpdate>> script,
            List<List<ChatMessage>> received)
            : AiChatService(configService, toolService, conversationRepo, messageRepo,
                usageRecorder, usageService, wikiItemRepo, contextCache, sessionManager,
                userIdProvider, logger)
        {
            protected override IChatClient CreateChatClient(string apiKey, string apiBaseUrl, string modelName)
                => new ScriptedClient(script, received);
        }

        private const int UserId = 1;
        private readonly TestingServiceProvider _provider;
        private readonly FCloudContext _ctx;
        private readonly AiConversationContextCache _cache;
        private readonly AiInstanceConfigService _configService;
        private readonly int _configId;
        private readonly int _conversationId;

        public AiChatContextRestoreTest()
        {
            _provider = new TestingServiceProvider(UserId);
            _ctx = _provider.Get<FCloudContext>();
            _cache = _provider.Get<AiConversationContextCache>();
            _configService = new AiInstanceConfigService(
                _provider.Get<AiInstanceConfigRepo>(),
                _provider.Get<UserGroupRepo>(),
                _provider.Get<UserToGroupRepo>(),
                _provider.Get<UserRepo>(),
                new PassThroughEncryption(),
                _provider.Get<StubUserIdProvider>());

            var time = new DateTime(2024, 1, 1);
            var user = new User { Name = "u1" };
            var group = new UserGroup { Name = "g1", OwnerUserId = UserId, Updated = time };
            _ctx.AddRange(user, group);
            _ctx.SaveChanges();
            var config = new AiInstanceConfig
            {
                GroupId = group.Id,
                InstanceName = "测试实例",
                ApiKey = "fake-key",
                Enabled = true,
                ExtendedConfig = new AiInstanceExtendedConfig
                {
                    ApiBaseUrl = "https://api.example.com/v1",
                    DefaultModelName = "test-model"
                }.ToJson(),
                CreatorUserId = UserId,
                Created = time,
                Updated = time
            };
            _ctx.Add(new UserToGroup { UserId = UserId, GroupId = group.Id, Type = UserToGroupType.Member, Updated = time });
            _ctx.Add(config);
            _ctx.SaveChanges();
            _configId = config.Id;
            _provider.Get<UserGroupRepo>().ClearCache();
            _provider.Get<UserToGroupRepo>().ClearCache();
            _provider.Get<UserRepo>().ClearCache();

            var conversation = new AiConversation
            {
                UserId = UserId,
                AiInstanceConfigId = _configId,
                ModelName = "test-model",
                MessageCount = 0,
                CreatorUserId = UserId,
                Created = time,
                Updated = time
            };
            _ctx.Add(conversation);
            _ctx.SaveChanges();
            _conversationId = conversation.Id;
        }

        private TestableAiChatService CreateService(
            Queue<List<ChatResponseUpdate>> script, List<List<ChatMessage>> received)
            => new(
                _configService,
                _provider.Get<AiToolService>(),
                _provider.Get<AiConversationRepo>(),
                _provider.Get<AiMessageRepo>(),
                _provider.Get<AiUsageRecorder>(),
                _provider.Get<AiUsageService>(),
                _provider.Get<WikiItemRepo>(),
                _cache,
                _provider.Get<AiGenerationSessionManager>(),
                _provider.Get<StubUserIdProvider>(),
                new FakeLogger<AiChatService>(),
                script, received);

        /// <summary>启动一轮生成并排干订阅流（断言启动成功且流中无错误 chunk）</summary>
        private async Task StartAndDrainAsync(TestableAiChatService svc, string prompt)
        {
            Assert.IsTrue(svc.StartGeneration(_configId, prompt, _conversationId, null, null, out var startErr),
                $"启动生成失败：{startErr}");
            await foreach (var chunk in svc.Subscribe(_conversationId, 0, false, CancellationToken.None))
                Assert.IsNull(chunk.Error, $"流式响应不应出错：{chunk.Error}");
        }

        private void AddHistoryMessage(AiMessageRole role, string content, int order)
        {
            _ctx.Add(new AiMessage
            {
                ConversationId = _conversationId,
                Role = role,
                Content = content,
                Status = role == AiMessageRole.User ? AiMessageStatus.Sent : AiMessageStatus.Received,
                Order = order,
                CreatorUserId = UserId
            });
            _ctx.SaveChanges();
        }

        [TestMethod]
        public async Task CacheMiss_FallsBackToDbPlainTextReplay()
        {
            AddHistoryMessage(AiMessageRole.User, "问题1", 1);
            AddHistoryMessage(AiMessageRole.Assistant, "回答1", 2);

            Queue<List<ChatResponseUpdate>> script = new([
                [new ChatResponseUpdate(ChatRole.Assistant, "回答2") { FinishReason = ChatFinishReason.Stop }]
            ]);
            List<List<ChatMessage>> received = [];
            var svc = CreateService(script, received);

            await StartAndDrainAsync(svc, "问题2");

            Assert.AreEqual(1, received.Count, "无工具调用时应只有一次请求");
            var messages = received[0];
            Assert.AreEqual(4, messages.Count);
            Assert.AreEqual(ChatRole.System, messages[0].Role);
            Assert.AreEqual(ChatRole.User, messages[1].Role);
            Assert.AreEqual("问题1", messages[1].Text);
            Assert.AreEqual(ChatRole.Assistant, messages[2].Role);
            Assert.AreEqual("回答1", messages[2].Text);
            Assert.AreEqual(ChatRole.User, messages[3].Role);
            Assert.AreEqual("问题2", messages[3].Text);
            Assert.IsFalse(messages.SelectMany(m => m.Contents)
                .Any(c => c is FunctionCallContent or FunctionResultContent or TextReasoningContent),
                "DB 纯文本回放不应包含工具调用/思考内容");
        }

        [TestMethod]
        public async Task CacheHit_ReusesFullContextWithToolCallsAndReasoning()
        {
            // 第一轮：模拟带思考与工具调用的完整循环，正常结束后捕获器写入缓存
            Queue<List<ChatResponseUpdate>> script = new([
                [
                    new ChatResponseUpdate(ChatRole.Assistant, (string?)null)
                        { Contents = [new TextReasoningContent("先查词条")] },
                    new ChatResponseUpdate
                    {
                        Role = ChatRole.Assistant,
                        Contents = [new FunctionCallContent("call_1", "get_wiki_content",
                            new Dictionary<string, object?> { ["pathName"] = "a" })],
                        FinishReason = ChatFinishReason.ToolCalls
                    }
                ],
                [
                    new ChatResponseUpdate(ChatRole.Assistant, (string?)null)
                        { Contents = [new TextReasoningContent("根据结果回答")] },
                    new ChatResponseUpdate(ChatRole.Assistant, "最终答复")
                        { FinishReason = ChatFinishReason.Stop }
                ]
            ]);
            List<List<ChatMessage>> received = [];
            var svc = CreateService(script, received);

            await StartAndDrainAsync(svc, "查一下a词条");
            Assert.AreEqual(2, received.Count, "工具调用循环应有两次请求");

            // 第二轮：应命中缓存，以"完整序列 + 新用户消息"发出
            script.Enqueue([new ChatResponseUpdate(ChatRole.Assistant, "第二轮答复")
                { FinishReason = ChatFinishReason.Stop }]);
            await StartAndDrainAsync(svc, "再讲讲");

            Assert.AreEqual(3, received.Count);
            var messages = received[2];
            Assert.AreEqual(6, messages.Count,
                "第二轮应为：缓存的 5 条完整序列 + 新用户消息");

            Assert.AreEqual(ChatRole.System, messages[0].Role);
            Assert.AreEqual(1, messages.Count(m => m.Role == ChatRole.System),
                "命中缓存时不应再追加 system 消息");

            Assert.AreEqual(ChatRole.User, messages[1].Role);
            Assert.AreEqual("查一下a词条", messages[1].Text);

            Assert.AreEqual(ChatRole.Assistant, messages[2].Role);
            Assert.IsTrue(messages[2].Contents.Any(c => c is FunctionCallContent),
                "还原的 assistant 消息应保留工具调用");
            Assert.IsTrue(messages[2].Contents.Any(c => c is TextReasoningContent),
                "还原的 assistant 消息应保留思考内容");

            Assert.AreEqual(ChatRole.Tool, messages[3].Role);
            Assert.IsTrue(messages[3].Contents.Any(c => c is FunctionResultContent),
                "还原的 tool 消息应保留工具结果");

            Assert.AreEqual(ChatRole.Assistant, messages[4].Role);
            Assert.AreEqual("最终答复", messages[4].Text);
            Assert.IsTrue(messages[4].Contents.Any(c => c is TextReasoningContent));

            Assert.AreEqual(ChatRole.User, messages[5].Role);
            Assert.AreEqual("再讲讲", messages[5].Text);
        }

        [TestMethod]
        public async Task DbMessageCountDrifted_CacheMissesAndFallsBack()
        {
            Queue<List<ChatResponseUpdate>> script = new([
                [new ChatResponseUpdate(ChatRole.Assistant, "答复1") { FinishReason = ChatFinishReason.Stop }]
            ]);
            List<List<ChatMessage>> received = [];
            var svc = CreateService(script, received);

            await StartAndDrainAsync(svc, "问题1");
            Assert.AreEqual(1, received.Count);

            // 模拟消息缺失（保存失败/被删除）：DB 计数与缓存期望不符，缓存应失效
            var assistantMsg = _ctx.Set<AiMessage>().Single(m => m.Role == AiMessageRole.Assistant);
            _ctx.Remove(assistantMsg);
            _ctx.SaveChanges();

            script.Enqueue([new ChatResponseUpdate(ChatRole.Assistant, "答复2")
                { FinishReason = ChatFinishReason.Stop }]);
            await StartAndDrainAsync(svc, "问题2");

            Assert.AreEqual(2, received.Count);
            var messages = received[1];
            Assert.AreEqual(3, messages.Count,
                "缓存失效后应回退为 DB 回放：system + 剩余的 1 条历史 + 新用户消息");
            Assert.AreEqual(ChatRole.System, messages[0].Role);
            Assert.AreEqual(ChatRole.User, messages[1].Role);
            Assert.AreEqual("问题1", messages[1].Text);
            Assert.AreEqual(ChatRole.User, messages[2].Role);
            Assert.AreEqual("问题2", messages[2].Text);
            Assert.IsFalse(messages.SelectMany(m => m.Contents)
                .Any(c => c is FunctionCallContent or FunctionResultContent or TextReasoningContent));
        }
    }
}
