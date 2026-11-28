using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;

namespace FCloud3.Repos.Messages
{
    public class ChatMessageExtraRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<ChatMessageExtra>(context, userIdProvider)
    {
        public ChatMessageExtra? GetByMessageId(int messageId)
        {
            if (messageId <= 0)
                return null;
            return Existing.FirstOrDefault(x => x.MessageId == messageId);
        }

        public Dictionary<int, ChatMessageExtra> GetByMessageIds(IEnumerable<int> messageIds)
        {
            var ids = messageIds.Where(x => x > 0).Distinct().ToList();
            if (ids.Count == 0)
                return [];
            return Existing
                .Where(x => ids.Contains(x.MessageId))
                .ToDictionary(x => x.MessageId);
        }

        public int Add(ChatMessageExtra extra)
        {
            base.Add(extra);
            return extra.Id;
        }

        public void RemoveByMessageId(int messageId)
        {
            var extra = GetByMessageId(messageId);
            if (extra is not null)
                base.Remove(extra);
        }
    }
}
