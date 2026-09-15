using FCloud3.Services.Ai;
using Microsoft.Extensions.AI;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiConversationContextCache"/>（问题清单 15）的读写、有效期、
    /// 漂移校验与容量淘汰行为。
    /// </summary>
    [TestClass]
    public class AiConversationContextCacheTest
    {
        private const string Model = "kimi-k2-thinking";
        private const string Prompt = "系统提示";
        private const string Url = "https://api.example.com/v1";

        private static AiConversationContextCache.Entry MakeEntry(
            string model = Model, string prompt = Prompt, string url = Url,
            int expectedDbCount = 4, int wikiItemId = 0, DateTime? created = null)
            => new([new ChatMessage(ChatRole.User, "你好")], model, prompt, url,
                expectedDbCount, wikiItemId, created ?? DateTime.Now);

        [TestMethod]
        public void SetThenTryGet_ReturnsMessages()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry());

            var ok = cache.TryGet(1, Model, Prompt, Url, 4, 0, out var messages);

            Assert.IsTrue(ok);
            Assert.IsNotNull(messages);
            Assert.AreEqual(1, messages.Count);
            Assert.AreEqual("你好", messages[0].Text);
        }

        [TestMethod]
        public void TryGet_UnknownConversation_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            Assert.IsFalse(cache.TryGet(999, Model, Prompt, Url, 4, 0, out var messages));
            Assert.IsNull(messages);
        }

        [TestMethod]
        public void TryGet_Expired_ReturnsFalseAndEvicts()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry(created: DateTime.Now.AddMinutes(-20)));

            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 0, out _));
            // 过期项已被移除，后续同参数查询仍不命中（不会残留）
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 0, out _));
        }

        [TestMethod]
        public void TryGet_ModelChanged_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry());
            Assert.IsFalse(cache.TryGet(1, "gpt-4o", Prompt, Url, 4, 0, out _));
        }

        [TestMethod]
        public void TryGet_SystemPromptChanged_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry());
            Assert.IsFalse(cache.TryGet(1, Model, "另一个系统提示", Url, 4, 0, out _));
        }

        [TestMethod]
        public void TryGet_ApiBaseUrlChanged_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry());
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, "https://other.example.com/v1", 4, 0, out _));
        }

        [TestMethod]
        public void TryGet_DbMessageCountDrifted_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry(expectedDbCount: 4));
            // 消息被删除或保存失败导致 DB 计数与预期不符 → 缓存失效
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 3, 0, out _));
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 5, 0, out _));
        }

        [TestMethod]
        public void TryGet_WikiItemIdChanged_ReturnsFalse()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry(wikiItemId: 7));
            Assert.IsTrue(cache.TryGet(1, Model, Prompt, Url, 4, 7, out _));
            // 绑定切换/解除或页面上下文变化 → 校验失败并移除该条目
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 0, out _));
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 7, out _));
        }

        [TestMethod]
        public void Evict_RemovesEntry()
        {
            var cache = new AiConversationContextCache();
            cache.Set(1, MakeEntry());
            cache.Evict(1);
            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 0, out _));
        }

        [TestMethod]
        public void Set_BeyondCapacity_EvictsOldest()
        {
            var cache = new AiConversationContextCache();
            var baseTime = DateTime.Now.AddMinutes(-5);
            // 最旧的是 conversationId=1
            for (var i = 1; i <= AiConversationContextCache.MaxEntries + 1; i++)
                cache.Set(i, MakeEntry(created: baseTime.AddSeconds(i)));

            Assert.IsFalse(cache.TryGet(1, Model, Prompt, Url, 4, 0, out _), "最旧的条目应被淘汰");
            Assert.IsTrue(
                cache.TryGet(AiConversationContextCache.MaxEntries + 1, Model, Prompt, Url, 4, 0, out _),
                "最新的条目应保留");
        }
    }
}
