using System.Collections.Concurrent;

namespace FCloud3.Services.Messages
{
    /// <summary>
    /// 记录“当前打开了哪个群聊会话页面”的用户。
    /// 与私聊的全站在线（最近一次请求即在线）口径不同：这里只统计在某个群聊会话页面内停留的成员，
    /// 前端进入页面后周期性上报心跳，超过 <see cref="OnlineWindow"/> 未上报即视为已离开该群聊页面。
    /// 进程内存储，站点重启清零。
    /// </summary>
    public class GroupPresenceTracker
    {
        /// <summary>超过这个时间没有上报心跳就算已离开该群聊页面</summary>
        public static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(60);

        private readonly ConcurrentDictionary<int, ConcurrentDictionary<int, DateTime>> _rooms = new();

        public void Touch(int groupId, int userId)
        {
            if (groupId < 0 || userId <= 0)
                return;
            var room = _rooms.GetOrAdd(groupId, _ => new ConcurrentDictionary<int, DateTime>());
            room[userId] = DateTime.Now;
        }

        /// <summary>返回该群聊页面内当前仍在线的用户 id（顺带清理已超时的记录）</summary>
        public List<int> OnlineUserIds(int groupId)
        {
            if (!_rooms.TryGetValue(groupId, out var room))
                return [];
            var cutoff = DateTime.Now - OnlineWindow;
            var result = new List<int>();
            foreach (var (userId, lastSeen) in room)
            {
                if (lastSeen < cutoff)
                {
                    if (room.TryRemove(userId, out _))
                        continue;
                }
                result.Add(userId);
            }
            return result;
        }

        public int OnlineCount(int groupId) => OnlineUserIds(groupId).Count;
    }
}
