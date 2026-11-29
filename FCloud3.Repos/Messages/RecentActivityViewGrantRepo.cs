using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;

namespace FCloud3.Repos.Messages
{
    public class RecentActivityViewGrantRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<RecentActivityViewGrant>(context, userIdProvider)
    {
        public bool IsGranted(int viewerUserId, int targetUserId)
        {
            if (viewerUserId <= 0 || targetUserId <= 0)
                return false;
            return Existing.Any(x =>
                x.ViewerUserId == viewerUserId && x.TargetUserId == targetUserId);
        }

        public void Grant(int viewerUserId, int targetUserId, int approvedByUserId)
        {
            var existing = All.FirstOrDefault(x =>
                x.ViewerUserId == viewerUserId && x.TargetUserId == targetUserId);
            if (existing is null)
            {
                Add(new RecentActivityViewGrant
                {
                    ViewerUserId = viewerUserId,
                    TargetUserId = targetUserId,
                    ApprovedByUserId = approvedByUserId
                });
                return;
            }
            if (existing.Deleted)
            {
                existing.Deleted = false;
                existing.ApprovedByUserId = approvedByUserId;
                Update(existing);
            }
        }
    }
}
