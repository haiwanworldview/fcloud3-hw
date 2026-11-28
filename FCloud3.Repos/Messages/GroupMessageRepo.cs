using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Messages
{
    public class GroupMessageRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<GroupMessage>(context, userIdProvider)
    {
        public IQueryable<GroupMessage> OfGroup(int groupId)
            => Existing.Where(x => x.GroupId == groupId);

        public GroupMessage? LastOfGroup(int groupId)
            => OfGroup(groupId).OrderByDescending(x => x.Id).FirstOrDefault();

        public int Add(GroupMessage message)
        {
            base.Add(message);
            return message.Id;
        }
    }
}
