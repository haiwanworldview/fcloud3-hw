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
        public IQueryable<Notification> TakeRange(int skip, int take) 
            => Mine.OrderByDescending(x=>x.Created).Skip(skip).Take(take);
        public void MarkRead(int id) {
            Mine.Where(x => x.Id == id).ExecuteUpdate(x => x
                .SetProperty(n => n.Read, true)
                .SetProperty(n => n.Updated, DateTime.Now));
            AfterDataChange();
        }
        public void MarkAllRead()
        {
            Mine.ExecuteUpdate(x => x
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

        public void Add(Notification notification) => base.Add(notification);
        public void RemoveRangeByIds(List<int> ids)
        {
            if (ids.Count > 0)
                base.RemoveRange(ids);
        }
    }
}
