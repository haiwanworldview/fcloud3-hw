using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 首页全屏通知：保存在 Data/SiteAnnouncement/announcement.json，只保留最新一条
    /// </summary>
    public static class SiteAnnouncementService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();

        private static string FilePath => Path.Combine(BaseDir, "Data", "SiteAnnouncement", "announcement.json");

        public class Announcement
        {
            public int Id { get; set; }
            public string StartDate { get; set; } = "";
            public string EndDate { get; set; } = "";
            public string Content { get; set; } = "";
            public string Link { get; set; } = "";
            public int CreatedBy { get; set; }
            public string Created { get; set; } = "";
        }

        public static Announcement? ReadAll()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return null;
                var text = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<Announcement>(text);
            }
            catch
            {
                return null;
            }
        }

        private static void Write(Announcement data)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(data));
        }

        private static bool DateInRange(string date, string start, string end)
        {
            if (string.IsNullOrWhiteSpace(date))
                return false;
            return string.CompareOrdinal(date, start) >= 0 && string.CompareOrdinal(date, end) <= 0;
        }

        /// <summary>
        /// 当前生效的通知（按日期区间，含首尾两天）
        /// </summary>
        public static Announcement? Active()
        {
            lock (FileLock)
            {
                var data = ReadAll();
                if (data is null || string.IsNullOrWhiteSpace(data.Content))
                    return null;
                var today = DateTime.Now.ToString("yyyy-MM-dd");
                if (!DateInRange(today, data.StartDate, data.EndDate))
                    return null;
                return data;
            }
        }

        /// <summary>
        /// 管理端保存通知，返回是否成功
        /// </summary>
        public static bool Set(string? startDate, string? endDate, string? content, string? link, int uid, out string? errmsg)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                errmsg = "请填写通知内容";
                return false;
            }
            DateTime start;
            DateTime end;
            try
            {
                start = DateTime.ParseExact(startDate ?? "", "yyyy-MM-dd", null);
                end = DateTime.ParseExact(endDate ?? "", "yyyy-MM-dd", null);
            }
            catch
            {
                errmsg = "通知时间格式不正确，请填写日期";
                return false;
            }
            if (start > end)
            {
                errmsg = "通知开始日期不能晚于结束日期";
                return false;
            }
            lock (FileLock)
            {
                var old = ReadAll();
                var data = new Announcement()
                {
                    Id = old is null ? 1 : old.Id + 1,
                    StartDate = start.ToString("yyyy-MM-dd"),
                    EndDate = end.ToString("yyyy-MM-dd"),
                    Content = content,
                    Link = link ?? "",
                    CreatedBy = uid,
                    Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                };
                Write(data);
            }
            errmsg = null;
            return true;
        }

        public static bool Clear(out string? errmsg)
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(FilePath))
                        File.Delete(FilePath);
                }
                catch
                {
                    errmsg = "清除失败";
                    return false;
                }
            }
            errmsg = null;
            return true;
        }
    }
}
