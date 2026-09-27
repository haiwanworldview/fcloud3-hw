using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace FCloud3.Services.Ai
{
    /// <summary>
    /// 对话上下文内存缓存（问题清单 15）：以 conversationId 为 key，缓存上一轮实际发送给
    /// 供应商的完整消息列表（含工具调用、工具结果、思考内容），下一轮在有效期内直接复用，
    /// 使命中供应商前缀缓存并保持思考模型的推理连续性。
    /// 不持久化；过期、重启或上下文漂移（模型/系统提示/端点/消息数变化）时自动失效，
    /// 回退到 DB 纯文本回放。多实例部署下各实例缓存独立，未命中仅退化为旧行为，无正确性问题。
    /// </summary>
    public class AiConversationContextCache
    {
        /// <summary>有效期：对齐供应商前缀缓存寿命（如 Kimi 约 5~10 分钟），取 10 分钟</summary>
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
        /// <summary>条目数上限：超出时先清过期项，仍超则淘汰最旧项</summary>
        internal const int MaxEntries = 200;

        private readonly ConcurrentDictionary<int, Entry> _dict = [];

        public sealed class Entry(
            List<ChatMessage> messages, string modelName, string systemPrompt,
            string apiBaseUrl, int expectedDbMessageCount, int wikiItemId, DateTime created)
        {
            /// <summary>上一轮最后一次请求的完整消息列表 + 最终答复（assistant）消息</summary>
            public List<ChatMessage> Messages { get; } = messages;
            public string ModelName { get; } = modelName;
            public string SystemPrompt { get; } = systemPrompt;
            public string ApiBaseUrl { get; } = apiBaseUrl;
            /// <summary>本轮保存成功后数据库应有的消息数；不一致说明消息被删或保存失败，缓存应失效</summary>
            public int ExpectedDbMessageCount { get; } = expectedDbMessageCount;
            /// <summary>快照中注入的绑定词条 Id（0 表示未注入）；不一致说明绑定已切换/解除或页面上下文变化，缓存应失效</summary>
            public int WikiItemId { get; } = wikiItemId;
            public DateTime Created { get; } = created;
        }

        public void Set(int conversationId, Entry entry)
        {
            _dict.AddOrUpdate(conversationId, entry, (_, _) => entry);
            if (_dict.Count <= MaxEntries)
                return;
            var now = DateTime.Now;
            foreach (var key in _dict.Where(kvp => now - kvp.Value.Created > Ttl)
                         .Select(kvp => kvp.Key).ToList())
                _dict.TryRemove(key, out _);
            var excess = _dict.Count - MaxEntries;
            if (excess > 0)
            {
                var oldestKeys = _dict.OrderBy(kvp => kvp.Value.Created)
                    .Take(excess).Select(kvp => kvp.Key).ToList();
                foreach (var key in oldestKeys)
                    _dict.TryRemove(key, out _);
            }
        }

        public bool TryGet(int conversationId, string modelName, string systemPrompt,
            string apiBaseUrl, int dbMessageCount, int wikiItemId, out List<ChatMessage>? messages)
        {
            messages = null;
            if (!_dict.TryGetValue(conversationId, out var entry))
                return false;
            bool valid =
                DateTime.Now - entry.Created <= Ttl &&
                entry.ModelName == modelName &&
                entry.SystemPrompt == systemPrompt &&
                entry.ApiBaseUrl == apiBaseUrl &&
                entry.ExpectedDbMessageCount == dbMessageCount &&
                entry.WikiItemId == wikiItemId;
            if (!valid)
            {
                _dict.TryRemove(conversationId, out _);
                return false;
            }
            messages = entry.Messages;
            return true;
        }

        public void Evict(int conversationId) => _dict.TryRemove(conversationId, out _);

        public void Clear() => _dict.Clear();
    }
}
