using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;

namespace FCloud3.Services.Etc
{
    public class SiteStatisticsService(WikiItemRepo wikiItemRepo, UserRepo userRepo, UserGroupRepo userGroupRepo)
    {
        public SiteStatistics Get()
        {
            return new SiteStatistics(
                wikiCount: wikiItemRepo.ExistingCount,
                userCount: userRepo.ExistingCount,
                groupCount: userGroupRepo.ExistingCount);
        }
    }

    public record SiteStatistics(int wikiCount, int userCount, int groupCount);
}
