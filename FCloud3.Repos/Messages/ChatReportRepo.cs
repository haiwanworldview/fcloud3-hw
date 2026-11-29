using FCloud3.DbContexts;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Messages
{
    public class ChatReportRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<ChatReport>(context, userIdProvider)
    {
        public ChatReport? GetByReporterAndMessage(int reporterUserId,
            ChatReportMessageKind kind, int messageId)
            => Existing.FirstOrDefault(x => x.ReporterUserId == reporterUserId
                && x.MessageKind == kind && x.MessageId == messageId);

        public bool HasValidReportForMessage(ChatReportMessageKind kind, int messageId, int exceptId)
            => Existing.Any(x => x.Id != exceptId
                && x.MessageKind == kind && x.MessageId == messageId
                && x.Status == ChatReportStatus.Valid);

        public List<ChatReport> TakeRange(ChatReportStatus? status, int skip, int take)
        {
            var q = Existing;
            if (status is not null)
                q = q.Where(x => x.Status == status);
            return q.OrderByDescending(x => x.Id).Skip(skip).Take(take).ToList();
        }

        public int Count(ChatReportStatus? status)
        {
            var q = Existing;
            if (status is not null)
                q = q.Where(x => x.Status == status);
            return q.Count();
        }

        public int Add(ChatReport report)
        {
            base.Add(report);
            return report.Id;
        }

        public void Update(ChatReport report)
            => base.Update(report);
    }

    public class ChatRestrictionRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<ChatRestriction>(context, userIdProvider)
    {
        public ChatRestriction? GetByUser(int userId)
            => Existing.FirstOrDefault(x => x.UserId == userId);

        public void Set(int userId, int violationCount, DateTime? muteUntil)
        {
            var existing = GetByUser(userId);
            if (existing is null)
            {
                Add(new ChatRestriction
                {
                    UserId = userId,
                    ViolationCount = violationCount,
                    MuteUntil = muteUntil
                });
                return;
            }
            existing.ViolationCount = violationCount;
            existing.MuteUntil = muteUntil;
            base.Update(existing);
        }

        private void Add(ChatRestriction item)
            => base.Add(item);
    }
}
