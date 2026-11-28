using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Messages
{
    public class ChatMessageRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<Message>(context, userIdProvider)
    {
        /// <summary>当前用户参与的全部私聊消息</summary>
        public IQueryable<Message> Mine
            => Existing.Where(x => x.CreatorUserId == _userIdProvider.Get()
                || x.ReceiverId == _userIdProvider.Get());

        /// <summary>两个用户之间的全部私聊消息</summary>
        public IQueryable<Message> Between(int userIdA, int userIdB)
            => Existing.Where(x =>
                (x.CreatorUserId == userIdA && x.ReceiverId == userIdB)
                || (x.CreatorUserId == userIdB && x.ReceiverId == userIdA));

        public IQueryable<Message> UnreadForCurrentUser
            => Existing.Where(x => x.ReceiverId == _userIdProvider.Get() && !x.Read);

        public int Add(Message message)
        {
            base.Add(message);
            return message.Id;
        }

        public void MarkConversationRead(int peerUserId)
        {
            int currentUserId = _userIdProvider.Get();
            Existing
                .Where(x => x.CreatorUserId == peerUserId
                    && x.ReceiverId == currentUserId
                    && !x.Read)
                .ExecuteUpdate(x => x
                    .SetProperty(m => m.Read, true)
                    .SetProperty(m => m.Updated, DateTime.Now));
            AfterDataChange();
        }
    }
}
