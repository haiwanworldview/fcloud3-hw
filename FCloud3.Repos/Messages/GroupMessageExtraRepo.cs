using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;

namespace FCloud3.Repos.Messages
{
    public class GroupMessageExtraRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<GroupMessageExtra>(context, userIdProvider)
    {
        public GroupMessageExtra? GetByMessageId(int groupMessageId)
        {
            if (groupMessageId <= 0)
                return null;
            return Existing.FirstOrDefault(x => x.GroupMessageId == groupMessageId);
        }

        public Dictionary<int, GroupMessageExtra> GetByMessageIds(IEnumerable<int> messageIds)
        {
            var ids = messageIds.Where(x => x > 0).Distinct().ToList();
            if (ids.Count == 0)
                return [];
            return Existing
                .Where(x => ids.Contains(x.GroupMessageId))
                .ToDictionary(x => x.GroupMessageId);
        }

        public int Add(GroupMessageExtra extra)
        {
            base.Add(extra);
            return extra.Id;
        }
    }
}
