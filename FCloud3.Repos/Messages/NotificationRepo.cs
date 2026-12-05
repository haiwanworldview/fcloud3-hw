using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FCloud3.Repos.Messages
{
    public class NotificationRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider) 
        : RepoBase<Notification>(context, userIdProvider)
    {
        /// <summary>通知中心列表：静默通知（免打扰消息）不展示</summary>
        public IQueryable<Notification> TakeRange(int skip, int take) 
            => Mine.Where(x => !x.Silent).OrderByDescending(x=>x.Created).Skip(skip).Take(take);
        public void MarkRead(int id) {
            Mine.Where(x => x.Id == id).ExecuteUpdate(x => x
                .SetProperty(n => n.Read, true)
                .SetProperty(n => n.Updated, DateTime.Now));
            AfterDataChange();
        }
        public void MarkAllRead()
        {
            //只把通知中心里能看到的标为已读，免打扰会话的静默未读保留
            Mine.Where(x => !x.Silent).ExecuteUpdate(x => x
                .SetProperty(n => n.Read, true)
                .SetProperty(n => n.Updated, DateTime.Now));
            AfterDataChange();
        }
        public void MarkGroupChatRead(int groupId)
        {
            MineUnread
                .Where(x => x.Param1 == groupId
                    && (x.Type == NotifType.GroupChat || x.Type == NotifType.GroupMention))
                .ExecuteUpdate(x => x
                    .SetProperty(n => n.Read, true)
                    .SetProperty(n => n.Updated, DateTime.Now));
            AfterDataChange();
        }
        public void MarkPrivateChatRead(int senderUserId)
        {
            MineUnread
                .Where(x => x.Type == NotifType.PrivateChat && x.Param1 == senderUserId)
                .ExecuteUpdate(x => x
                    .SetProperty(n => n.Read, true)
                    .SetProperty(n => n.Updated, DateTime.Now));
            AfterDataChange();
        }

        public IQueryable<Notification> Mine => Existing.Where(x => x.Receiver == _userIdProvider.Get());
        public IQueryable<Notification> MineUnread => Mine.Where(x => !x.Read);
        /// <summary>会提示用户的未读通知：不含静默通知（免打扰消息只用于累计会话未读数）</summary>
        public IQueryable<Notification> MineUnreadLoud => MineUnread.Where(x => !x.Silent);
        /// <summary>会提示用户的全部通知：不含静默通知</summary>
        public IQueryable<Notification> MineVisible => Mine.Where(x => !x.Silent);

        public void Add(Notification notification) => base.Add(notification);
        public void RemoveRangeByIds(List<int> ids)
        {
            if (ids.Count > 0)
                base.RemoveRange(ids);
        }
    }
}
