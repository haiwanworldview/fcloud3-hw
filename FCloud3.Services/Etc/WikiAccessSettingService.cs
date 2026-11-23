using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 词条访问设置：目前只有「禁止游客观看」。
    /// 保存在 Data/WikiAccess/denyTourist.json（结构为 { "词条Id": true }），不依赖数据库。
    /// </summary>
    public static class WikiAccessSettingService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();

        private static string FilePath => Path.Combine(BaseDir, "Data", "WikiAccess", "denyTourist.json");

        private static Dictionary<int, bool> ReadAll()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return [];
                var text = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<Dictionary<int, bool>>(text) ?? [];
            }
            catch
            {
                return [];
            }
        }

        private static void WriteAll(Dictionary<int, bool> dict)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(dict));
        }

        public static bool DenyTourist(int wikiId)
        {
            if (wikiId <= 0)
                return false;
            lock (FileLock)
            {
                var dict = ReadAll();
                return dict.TryGetValue(wikiId, out var denied) && denied;
            }
        }

        public static void SetDenyTourist(int wikiId, bool deny)
        {
            lock (FileLock)
            {
                var dict = ReadAll();
                if (deny)
                    dict[wikiId] = true;
                else
                    dict.Remove(wikiId);
                WriteAll(dict);
            }
        }
    }
}
