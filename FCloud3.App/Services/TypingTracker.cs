using System.Collections.Concurrent;

namespace FCloud3.App.Services
{
    /// <summary>
    /// 记录私聊中用户最近一次“正在输入”的时间，用于对方界面显示“对方正在输入”。
    /// 进程内存储，站点重启后清零；单机部署足够用。
    /// </summary>
    public class TypingTracker
    {
        /// <summary>超过这个时间没有输入就认为已停止输入</summary>
        public static readonly TimeSpan TypingWindow = TimeSpan.FromSeconds(6);

        private readonly ConcurrentDictionary<int, DateTime> _lastTyping = new();

        public void Touch(int userId)
        {
            if (userId > 0)
                _lastTyping[userId] = DateTime.Now;
        }

        public bool IsTyping(int userId)
        {
            if (userId <= 0)
                return false;
            return _lastTyping.TryGetValue(userId, out var time)
                && DateTime.Now - time <= TypingWindow;
        }
    }
}
