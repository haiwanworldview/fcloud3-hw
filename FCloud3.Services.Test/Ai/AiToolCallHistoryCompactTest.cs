using System.Text.Json;
using FCloud3.DbContexts;
using FCloud3.Entities.Ai;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Ai;
using FCloud3.Services.Identities;
using FCloud3.Services.Test.TestSupport;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiChatService.ToolCallHistoryCompact"/>：对创建超过一周的消息，
    /// get_wiki_paras / get_wiki_content 的结果超过 200 字符时截断为前 100 + "\n...\n" + 后 100
    /// </summary>
    [TestClass]
    public class AiToolCallHistoryCompactTest
    {
        private static readonly string LongResult = new string('x', 300);
        private static readonly string CompactExpected =
            new string('x', 97) + "\n...\n" + new string('x', 97);

        private static string BuildToolCallsJson((string name, string? result)[] calls)
            => JsonSerializer.Serialize(calls.Select(c =>
                new AiToolCallInfo(c.name, "{\"pathName\":\"a\"}", 0, "call_1", c.result)));

        [TestMethod]
        public void CompactToolCallsJson_LongTargetResult_Truncated()
        {
            var json = BuildToolCallsJson([("get_wiki_content", LongResult)]);

            var result = AiChatService.CompactToolCallsJson(json);

            Assert.IsNotNull(result);
            var toolCalls = JsonSerializer.Deserialize<List<AiToolCallInfo>>(result);
            Assert.AreEqual(1, toolCalls?.Count);
            Assert.AreEqual(CompactExpected, toolCalls?[0].Result);
            // 其他字段原样保留
            Assert.AreEqual("get_wiki_content", toolCalls?[0].Name);
            Assert.AreEqual("{\"pathName\":\"a\"}", toolCalls?[0].Arguments);
            Assert.AreEqual("call_1", toolCalls?[0].CallId);
        }

        [TestMethod]
        public void CompactToolCallsJson_ResultExactly200_NotTruncated()
        {
            var json = BuildToolCallsJson([("get_wiki_paras", new string('x', 200))]);

            Assert.IsNull(AiChatService.CompactToolCallsJson(json));
        }

        [TestMethod]
        public void CompactToolCallsJson_NonTargetTool_NotTruncated()
        {
            var json = BuildToolCallsJson([("search_wiki", LongResult)]);

            Assert.IsNull(AiChatService.CompactToolCallsJson(json));
        }

        [TestMethod]
        public void CompactToolCallsJson_NullResult_NotTruncated()
        {
            var json = BuildToolCallsJson([("get_wiki_content", null)]);

            Assert.IsNull(AiChatService.CompactToolCallsJson(json));
        }

        [TestMethod]
        public void CompactToolCallsJson_InvalidJson_ReturnsNull()
        {
            Assert.IsNull(AiChatService.CompactToolCallsJson("{not json"));
            Assert.IsNull(AiChatService.CompactToolCallsJson(null));
            Assert.IsNull(AiChatService.CompactToolCallsJson(""));
        }

        [TestMethod]
        public void CompactToolCallsJson_MixedCalls_OnlyTargetsTruncated()
        {
            var json = BuildToolCallsJson([
                ("search_wiki", LongResult),
                ("get_wiki_paras", LongResult),
                ("get_wiki_content", new string('y', 200))
            ]);

            var result = AiChatService.CompactToolCallsJson(json);

            Assert.IsNotNull(result);
            var toolCalls = JsonSerializer.Deserialize<List<AiToolCallInfo>>(result);
            Assert.AreEqual(3, toolCalls?.Count);
            Assert.AreEqual(LongResult, toolCalls?[0].Result, "非目标工具不截断");
            Assert.AreEqual(CompactExpected, toolCalls?[1].Result, "目标工具截断");
            Assert.AreEqual(new string('y', 200), toolCalls?[2].Result, "未超长的目标工具不截断");
        }

        [TestMethod]
        public void CompactToolCallsJson_AlreadyCompacted_NotReTruncated()
        {
            // 压缩结果为 199 字符，不超过 200 阈值，天然幂等
            Assert.AreEqual(199, CompactExpected.Length);
            var json = BuildToolCallsJson([("get_wiki_content", CompactExpected)]);

            Assert.IsNull(AiChatService.CompactToolCallsJson(json));
        }

        [TestMethod]
        public void CompactToolCallsJson_SurrogatePairBoundary_NotSplit()
        {
            // 结尾第 97 字符恰为 emoji 的低代理项：'x'*200 + emoji + 'y'*96，总长 298
            var tailCase = new string('x', 200) + "\U0001F600" + new string('y', 96);
            // 开头第 97 字符恰为 emoji 的高代理项：'x'*96 + emoji + 'y'*200
            var headCase = new string('x', 96) + "\U0001F600" + new string('y', 200);
            var json = BuildToolCallsJson([("get_wiki_content", tailCase), ("get_wiki_paras", headCase)]);

            var result = AiChatService.CompactToolCallsJson(json);

            Assert.IsNotNull(result);
            var toolCalls = JsonSerializer.Deserialize<List<AiToolCallInfo>>(result);
            var tailCompacted = toolCalls?[0].Result;
            var headCompacted = toolCalls?[1].Result;
            Assert.IsNotNull(tailCompacted);
            Assert.IsNotNull(headCompacted);
            foreach (var compacted in new[] { tailCompacted, headCompacted })
            {
                for (var i = 0; i < compacted.Length; i++)
                {
                    if (char.IsHighSurrogate(compacted[i]))
                        Assert.IsTrue(i + 1 < compacted.Length && char.IsLowSurrogate(compacted[i + 1]),
                            "高代理项后必须紧跟低代理项");
                    if (char.IsLowSurrogate(compacted[i]))
                        Assert.IsTrue(i > 0 && char.IsHighSurrogate(compacted[i - 1]),
                            "低代理项前必须是高代理项");
                }
            }
            // 尾部边界：低代理项被移除，保留 96 个 'y'
            StringAssert.EndsWith(tailCompacted, new string('y', 96));
            Assert.IsFalse(tailCompacted.EndsWith(new string('y', 97)));
            // 头部边界：高代理项被移除，保留 96 个 'x'
            StringAssert.StartsWith(headCompacted, new string('x', 96));
            Assert.IsFalse(headCompacted.StartsWith(new string('x', 97)));
        }

        private class PassThroughEncryption : IAiApiKeyEncryption
        {
            public string Encrypt(string? plainText) => plainText ?? "";
            public string Decrypt(string? cipherText) => cipherText ?? "";
            public bool IsEncrypted(string? value) => false;
        }

        [TestMethod]
        public void ToolCallHistoryCompact_OldMessageTruncated_RecentUntouched()
        {
            var provider = new TestingServiceProvider(1);
            var ctx = provider.Get<FCloudContext>();
            var configService = new AiInstanceConfigService(
                provider.Get<AiInstanceConfigRepo>(),
                provider.Get<UserGroupRepo>(),
                provider.Get<UserToGroupRepo>(),
                provider.Get<UserRepo>(),
                new PassThroughEncryption(),
                provider.Get<StubUserIdProvider>());
            var svc = new AiChatService(
                configService,
                provider.Get<AiToolService>(),
                provider.Get<AiConversationRepo>(),
                provider.Get<AiMessageRepo>(),
                provider.Get<AiUsageRecorder>(),
                provider.Get<AiUsageService>(),
                provider.Get<WikiItemRepo>(),
                provider.Get<AiConversationContextCache>(),
                provider.Get<AiGenerationSessionManager>(),
                provider.Get<StubUserIdProvider>(),
                new FakeLogger<AiChatService>());

            var old = new AiMessage
            {
                ConversationId = 0,
                Role = AiMessageRole.Assistant,
                Content = "回答",
                ToolCalls = BuildToolCallsJson([("get_wiki_content", LongResult)]),
                Status = AiMessageStatus.Received,
                Created = DateTime.Now - TimeSpan.FromDays(8),
                CreatorUserId = 1
            };
            var recent = new AiMessage
            {
                ConversationId = 0,
                Role = AiMessageRole.Assistant,
                Content = "回答",
                ToolCalls = BuildToolCallsJson([("get_wiki_content", LongResult)]),
                Status = AiMessageStatus.Received,
                Created = DateTime.Now,
                CreatorUserId = 1
            };
            ctx.AddRange(old, recent);
            ctx.SaveChanges();

            var changed = svc.ToolCallHistoryCompact();

            Assert.AreEqual(1, changed);
            var oldReloaded = ctx.Set<AiMessage>().Single(m => m.Id == old.Id);
            var recentReloaded = ctx.Set<AiMessage>().Single(m => m.Id == recent.Id);
            var oldResult = JsonSerializer
                .Deserialize<List<AiToolCallInfo>>(oldReloaded.ToolCalls ?? "")?[0].Result;
            Assert.AreEqual(CompactExpected, oldResult);
            var recentResult = JsonSerializer
                .Deserialize<List<AiToolCallInfo>>(recentReloaded.ToolCalls ?? "")?[0].Result;
            Assert.AreEqual(LongResult, recentResult, "一周内的消息不应被压缩");

            // 再次执行：已压缩的消息结果已不足 200 字符，不应再改动
            Assert.AreEqual(0, svc.ToolCallHistoryCompact());
        }
    }
}
