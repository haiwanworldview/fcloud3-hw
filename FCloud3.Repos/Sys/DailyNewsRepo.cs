using FCloud3.DbContexts;
using FCloud3.Entities.Sys;
using FCloud3.Repos.Etc;
using System.Text.Json;

namespace FCloud3.Repos.Sys
{
    public class DailyNewsRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<DailyNews>(context, userIdProvider)
    {
        public DailyNews? GetFirst()
            => Existing.OrderByDescending(x => x.Id).FirstOrDefault();

        public void SaveConfig(string? mainTitle, string? mainLink, int? mainImageFileItemId,
            List<SmallNewsDto> smallNews, int operatorUserId)
        {
            var row = GetFirst();
            var json = SerializeSmallNews(smallNews);
            if (row is null)
            {
                Add(new DailyNews
                {
                    MainTitle = mainTitle,
                    MainLink = mainLink,
                    MainImageFileItemId = mainImageFileItemId,
                    SmallNewsJson = json,
                    CreatorUserId = operatorUserId
                });
            }
            else
            {
                row.MainTitle = mainTitle;
                row.MainLink = mainLink;
                row.MainImageFileItemId = mainImageFileItemId;
                row.SmallNewsJson = json;
                Update(row);
            }
        }

        public static List<SmallNewsDto> ParseSmallNews(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return [];
            try
            {
                return JsonSerializer.Deserialize<List<SmallNewsDto>>(json) ?? [];
            }
            catch
            {
                return [];
            }
        }

        public static string SerializeSmallNews(List<SmallNewsDto> list)
        {
            var clean = list
                .Where(x => !string.IsNullOrWhiteSpace(x.Title))
                .Select(x => new SmallNewsDto
                {
                    Title = x.Title?.Trim(),
                    Link = string.IsNullOrWhiteSpace(x.Link) ? null : x.Link.Trim()
                })
                .ToList();
            return JsonSerializer.Serialize(clean);
        }
    }

    public class SmallNewsDto
    {
        public string? Title { get; set; }
        public string? Link { get; set; }
    }
}
