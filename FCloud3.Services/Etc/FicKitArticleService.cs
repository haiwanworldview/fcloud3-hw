using FCloud3.Repos.Identities;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace FCloud3.Services.Etc
{
    public class FicKitArticleService(IConfiguration config, IHostEnvironment environment, UserRepo userRepo)
    {
        private readonly IConfiguration _config = config;
        private readonly IHostEnvironment _environment = environment;
        private readonly UserRepo _userRepo = userRepo;

        private string DbPath
        {
            get
            {
                var dataPath = _config["FicKit:Article:DataPath"];
                if (string.IsNullOrWhiteSpace(dataPath))
                    return string.Empty;

                if (!Path.IsPathRooted(dataPath))
                    dataPath = Path.Combine(_environment.ContentRootPath, dataPath);

                return Path.Combine(dataPath, "article.db");
            }
        }

        private static string? BuildCoverImageUrl(string? coverImage)
        {
            if (string.IsNullOrWhiteSpace(coverImage))
                return null;
            if (coverImage.StartsWith('/') || coverImage.StartsWith("http://") || coverImage.StartsWith("https://"))
                return coverImage;
            return $"/fickit/article/uploads/covers/{coverImage}";
        }

        public List<FicKitRecentWorkItem> GetRecentWorks(int count)
        {
            count = Math.Clamp(count, 1, 20);
            var dbPath = DbPath;
            if (string.IsNullOrEmpty(dbPath) || !File.Exists(dbPath))
                return [];

            var items = new List<FicKitRecentWorkItem>();
            using var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();

            const string sql = """
                SELECT 'article' AS Type, a.Id, a.Title, a.AuthorName, a.AuthorAvatar, a.Date, NULL AS CoverImage, LENGTH(a.Content) AS WordCount, a.OwnerUserId
                FROM Articles a
                LEFT JOIN Interactions i ON i.ContentType = 1 AND i.ContentId = a.Id
                WHERE i.Hidden IS NULL OR i.Hidden = 0

                UNION ALL

                SELECT 'novel' AS Type, n.Id, n.Title, n.AuthorName, n.AuthorAvatar, n.Date, n.CoverImage, n.TotalWords AS WordCount, n.OwnerUserId
                FROM Novels n
                LEFT JOIN Interactions i ON i.ContentType = 2 AND i.ContentId = n.Id
                WHERE i.Hidden IS NULL OR i.Hidden = 0

                ORDER BY Date DESC
                LIMIT @count
                """;

            var ownerUserIds = new List<int>();
            using var command = new SqliteCommand(sql, connection);
            command.Parameters.AddWithValue("@count", count);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new FicKitRecentWorkItem
                {
                    Id = reader.GetInt32(1),
                    Title = reader.IsDBNull(2) ? "无标题" : reader.GetString(2),
                    AuthorName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    AuthorAvatar = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Date = reader.GetString(5),
                    Type = reader.GetString(0),
                    CoverImage = BuildCoverImageUrl(reader.IsDBNull(6) ? null : reader.GetString(6)),
                    WordCount = reader.GetInt32(7)
                });
                ownerUserIds.Add(reader.GetInt32(8));
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(items[i].AuthorName) && ownerUserIds[i] > 0)
                    items[i].AuthorName = _userRepo.GetNameById(ownerUserIds[i]);
            }

            return items;
        }
    }

    public class FicKitRecentWorkItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string? AuthorName { get; set; }
        public string? AuthorAvatar { get; set; }
        public string Date { get; set; } = "";
        public string Type { get; set; } = "";
        public string? CoverImage { get; set; }
        public int WordCount { get; set; }
    }
}