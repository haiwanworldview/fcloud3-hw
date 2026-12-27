using System.Text.Json;

namespace FCloud3.LocalConsole.Services;

/// <summary>
/// 读写与主站共享的整合日志（Data/SecurityActionLog/actions.json）。
/// 字段格式与主站 SecurityActionLogService 保持一致，可被主站后台整合日志查询读到。
/// </summary>
public class SecurityLogStore
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = null };

    public SecurityLogStore(IConfiguration config)
    {
        var dataDir = config["Console:DataDir"]
                      ?? Environment.GetEnvironmentVariable("DATA_DIR")
                      ?? "Data";
        _filePath = Path.Combine(dataDir, "SecurityActionLog", "actions.json");
    }

    public void Record(string action, string operatorName, string targetUserName, string detail)
    {
        lock (_lock)
        {
            var list = ReadAll();
            long nextId = list.Count == 0 ? 1 : list.Max(x => x.Id) + 1;
            list.Add(new SecurityLogEntry
            {
                Id = nextId,
                Action = action,
                OperatorId = 0,
                OperatorName = (operatorName ?? "").Trim(),
                TargetUserId = 0,
                TargetUserName = (targetUserName ?? "").Trim(),
                Detail = (detail ?? "").Trim(),
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            Save(list);
        }
    }

    public List<SecurityLogEntry> List()
    {
        lock (_lock)
        {
            return ReadAll().OrderByDescending(x => x.Time).ToList();
        }
    }

    private List<SecurityLogEntry> ReadAll()
    {
        try
        {
            if (!File.Exists(_filePath)) return new();
            var text = File.ReadAllText(_filePath);
            if (string.IsNullOrWhiteSpace(text)) return new();
            return JsonSerializer.Deserialize<List<SecurityLogEntry>>(text, JsonOpts) ?? new();
        }
        catch
        {
            return new();
        }
    }

    private void Save(List<SecurityLogEntry> list)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (dir is not null) Directory.CreateDirectory(dir);
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(list, JsonOpts));
        File.Move(tmp, _filePath, true);
    }
}
