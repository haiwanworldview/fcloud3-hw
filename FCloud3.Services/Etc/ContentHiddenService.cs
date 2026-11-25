using System.Text.Json;

namespace FCloud3.Services.Etc
{
    public enum ContentHiddenKind
    {
        Material = 1,
        FileItem = 2
    }

    /// <summary>
    /// 素材/文件的隐藏状态。隐藏后不再出现在素材列表和文件目录列表中，但记录保留。
    /// </summary>
    public static class ContentHiddenService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static State? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "HiddenContent", "state.json");

        private class State
        {
            public List<int> Materials { get; set; } = new();
            public List<int> Files { get; set; } = new();
        }

        private static State All()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<State>(text) ?? new();
                }
                else
                {
                    _cache = new();
                }
            }
            catch
            {
                _cache = new();
            }
            return _cache;
        }

        private static void Save()
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_cache ?? new()));
        }

        private static List<int> Target(ContentHiddenKind kind)
            => kind == ContentHiddenKind.Material ? All().Materials : All().Files;

        public static List<int> GetHiddenIds(ContentHiddenKind kind)
        {
            lock (FileLock)
            {
                return Target(kind).ToList();
            }
        }

        public static bool IsHidden(ContentHiddenKind kind, int id)
        {
            lock (FileLock)
            {
                return Target(kind).Contains(id);
            }
        }

        public static bool SetHidden(ContentHiddenKind kind, int id, bool hidden)
        {
            lock (FileLock)
            {
                var list = Target(kind);
                if (hidden)
                {
                    if (!list.Contains(id))
                        list.Add(id);
                }
                else
                {
                    list.Remove(id);
                }
                Save();
                return true;
            }
        }
    }
}
