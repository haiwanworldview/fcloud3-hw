using System.Collections.Concurrent;

namespace FCloud3.Services.Ai
{
    /// <summary>
    /// 会话级 AI 生成状态管理器（断线重连）：按对话保存进行中/刚完成的生成会话，
    /// 生成任务把 chunk 追加到会话缓冲区，任意数量的订阅者（含断线重连）都可从指定序号补发。
    /// 会话在完成后保留一段时间供重连取数，超时惰性清理。
    /// </summary>
    public class AiGenerationSessionManager
    {
        /// <summary>完成后的保留时长：超时清理，前端回退为加载持久化消息</summary>
        private static readonly TimeSpan RetentionAfterComplete = TimeSpan.FromMinutes(20);
        private readonly ConcurrentDictionary<int, GenerationSession> _sessions = new();

        public GenerationSession? Get(int conversationId)
        {
            Cleanup();
            return _sessions.TryGetValue(conversationId, out var s) ? s : null;
        }

        /// <summary>开始新的生成会话；同一对话已有未完成的生成时返回 null（拒绝并发生成）</summary>
        public GenerationSession? TryStart(int conversationId, int ownerUserId)
        {
            Cleanup();
            var session = new GenerationSession(conversationId, ownerUserId);
            var actual = _sessions.AddOrUpdate(conversationId, session,
                (_, old) => old.IsCompleted ? session : old);
            return ReferenceEquals(actual, session) ? session : null;
        }

        public void Evict(int conversationId) => _sessions.TryRemove(conversationId, out _);

        /// <summary>惰性清理已完成且超过保留时长的会话（在 Get/TryStart 时顺带执行）</summary>
        private void Cleanup()
        {
            var now = DateTime.Now;
            foreach (var (key, s) in _sessions)
            {
                if (s.CompletedAt.HasValue && now - s.CompletedAt.Value > RetentionAfterComplete)
                    _sessions.TryRemove(key, out _);
            }
        }

        /// <summary>
        /// 单轮生成的共享状态：生成线程追加 chunk，订阅线程按序号读取；
        /// 用 TaskCompletionSource 信号通知新数据，支持多个订阅者各自完整接收。
        /// </summary>
        public class GenerationSession(int conversationId, int ownerUserId)
        {
            /// <summary>缓冲区上限：超出时丢弃最旧 chunk（AI 回复的 chunk 数远低于此值）</summary>
            private const int MaxBufferedChunks = 1000;
            private readonly object _sync = new();
            private TaskCompletionSource _signal = NewSignal();
            private readonly List<(int Seq, AiChatChunk Chunk)> _chunks = [];
            private readonly List<AiToolCallInfo> _toolCalls = [];
            private string _fullResponse = "";

            public int ConversationId { get; } = conversationId;
            public int OwnerUserId { get; } = ownerUserId;
            public bool IsCompleted { get; private set; }
            public bool Success { get; private set; }
            public string? ErrorMessage { get; private set; }
            public string? FinishReason { get; private set; }
            public DateTime StartedAt { get; } = DateTime.Now;
            public DateTime? CompletedAt { get; private set; }
            public int LastSeq { get; private set; }

            public string FullResponse
            {
                get { lock (_sync) return _fullResponse; }
            }

            public void AppendText(string text)
            {
                lock (_sync) _fullResponse += text;
            }

            public void SetFinishReason(string? finishReason)
            {
                lock (_sync) FinishReason = finishReason;
            }

            /// <summary>记录一次工具调用；TextOffset 取当前已生成文本长度</summary>
            public void AddToolCall(string name, string args, string? callId = null)
            {
                lock (_sync) _toolCalls.Add(new AiToolCallInfo(name, args, _fullResponse.Length, callId));
            }

            /// <summary>
            /// 回填一次工具调用的结果（由 FunctionInvoker 包装在执行完毕后调用）；
            /// CallId 不为空时按 CallId 精确匹配，为空（供应商未携带）时回填最早未回填的调用
            /// </summary>
            public void CompleteToolCall(string? callId, string? result)
            {
                lock (_sync)
                {
                    var target = callId is not null
                        ? _toolCalls.FirstOrDefault(x => x.CallId == callId)
                        : _toolCalls.FirstOrDefault(x => x.Result is null);
                    if (target is not null)
                    {
                        _toolCalls[_toolCalls.IndexOf(target)] = target with { Result = result };
                    }
                }
            }

            public List<AiToolCallInfo> ToolCallsSnapshot()
            {
                lock (_sync) return [.. _toolCalls];
            }

            /// <summary>追加一个 chunk 并唤醒等待中的订阅者，返回其序号</summary>
            public int AppendChunk(AiChatChunk chunk)
            {
                lock (_sync)
                {
                    LastSeq++;
                    _chunks.Add((LastSeq, chunk));
                    if (_chunks.Count > MaxBufferedChunks)
                        _chunks.RemoveAt(0);
                    Pulse();
                    return LastSeq;
                }
            }

            /// <summary>
            /// 读取 fromSeq 之后的 chunk；无新数据且生成未完成时，
            /// 通过 waitForNew 返回等待新数据的任务
            /// </summary>
            public List<(int Seq, AiChatChunk Chunk)> ReadAfter(int fromSeq, out Task? waitForNew)
            {
                lock (_sync)
                {
                    var pending = _chunks.Where(x => x.Seq > fromSeq).ToList();
                    waitForNew = pending.Count == 0 && !IsCompleted ? _signal.Task : null;
                    return pending;
                }
            }

            public void MarkSucceeded()
            {
                lock (_sync) Success = true;
            }

            public void MarkFailed(string error)
            {
                lock (_sync)
                {
                    Success = false;
                    ErrorMessage = error;
                }
            }

            /// <summary>标记完成（在持久化之后调用），唤醒所有订阅者收尾</summary>
            public void Complete()
            {
                lock (_sync)
                {
                    IsCompleted = true;
                    CompletedAt = DateTime.Now;
                    Pulse();
                }
            }

            private void Pulse()
            {
                var s = _signal;
                _signal = NewSignal();
                s.TrySetResult();
            }

            private static TaskCompletionSource NewSignal() =>
                new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
