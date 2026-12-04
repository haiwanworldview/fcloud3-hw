using System.Collections.Concurrent;

namespace FCloud3.App.Services
{
    /// <summary>
    /// 记录用户最近一次请求的时间，用于私聊页显示对方是否在线。
    /// 进程内存储，站点重启后清零；单机部署足够用。
    /// </summary>
    public class OnlinePresenceTracker
    {
        /// <summary>超过这个时间没有请求就算离线</summary>
        public static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(90);

        private readonly ConcurrentDictionary<int, DateTime> _lastSeen = new();

        public void Touch(int userId)
        {
            if (userId > 0)
                _lastSeen[userId] = DateTime.Now;
        }

        public DateTime? LastSeen(int userId)
        {
            if (userId <= 0)
                return null;
            return _lastSeen.TryGetValue(userId, out var time) ? time : null;
        }

        public bool IsOnline(int userId)
        {
            var time = LastSeen(userId);
            return time is not null && DateTime.Now - time.Value <= OnlineWindow;
        }
    }
}
