using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Messages
{
    public class GroupMessageReactionRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<GroupMessageReaction>(context, userIdProvider)
    {
        public IQueryable<GroupMessageReaction> OfMessage(int messageId)
            => Existing.Where(x => x.GroupMessageId == messageId);

        public GroupMessageReaction? FindMine(int messageId, string emojiKey, int userId)
            => Existing.FirstOrDefault(x => x.GroupMessageId == messageId
                && x.EmojiKey == emojiKey
                && x.CreatorUserId == userId);

        /// <summary>包含已软删除的记录，用于再次回应时恢复旧行，规避唯一索引冲突</summary>
        public GroupMessageReaction? FindMineAny(int messageId, string emojiKey, int userId)
            => All.FirstOrDefault(x => x.GroupMessageId == messageId
                && x.EmojiKey == emojiKey
                && x.CreatorUserId == userId);

        public List<GroupMessageReaction> OfMessages(IEnumerable<int> messageIds)
        {
            var ids = messageIds.Distinct().ToList();
            if (ids.Count == 0)
                return [];
            return Existing.Where(x => ids.Contains(x.GroupMessageId)).ToList();
        }

        public int AddReaction(GroupMessageReaction reaction)
        {
            base.Add(reaction);
            return reaction.Id;
        }

        public void RestoreReaction(GroupMessageReaction reaction)
        {
            reaction.Deleted = false;
            base.Update(reaction);
        }

        public void RemoveReaction(GroupMessageReaction reaction)
            => base.Remove(reaction);
    }
}
