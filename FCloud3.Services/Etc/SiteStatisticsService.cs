using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;

namespace FCloud3.Services.Etc
{
    public class SiteStatisticsService(WikiItemRepo wikiItemRepo, UserRepo userRepo)
    {
        public SiteStatistics Get()
        {
            return new SiteStatistics(
                wikiCount: wikiItemRepo.ExistingCount,
                userCount: userRepo.ExistingCount);
        }
    }

    public record SiteStatistics(int wikiCount, int userCount);
}
