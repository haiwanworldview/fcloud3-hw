using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>本地维护信息：数据库文件、Docker 可用性、部署信息与主站后端可达性。</summary>
public class MaintenanceService
{
    private readonly ConsoleOptions _opts;
    private readonly IHttpClientFactory _httpFactory;
    private readonly DateTime _consoleStartTime = DateTime.Now;

    public MaintenanceService(IOptions<ConsoleOptions> opts, IHttpClientFactory httpFactory)
    {
        _opts = opts.Value;
        _httpFactory = httpFactory;
    }

    public record DbFileInfo(bool Exists, string Path, long SizeBytes, string ModifiedTime);
    public record DockerInfo(bool SocketPresent, string SocketPath, bool Usable);

    public async Task<object> GetOverview()
    {
        var db = ReadDbFile();
        var docker = ReadDocker();
        var backend = await ProbeBackend();

        object build;
        try { build = ReadBuildInfo(); }
        catch { build = new { branch = "—", commit = "—", commitTime = "—" }; }

        return new
        {
            dataDir = Path.GetFullPath(_opts.DataDir),
            consoleStartTime = _consoleStartTime.ToString("yyyy-MM-dd HH:mm:ss"),
            backend,
            db,
            docker,
            build,
            masterAdminCode = _opts.MasterAdminCode,
            dotnetVersion = Environment.Version.ToString(),
            machineName = Environment.MachineName,
        };
    }

    /// <summary>调用主站 Init 接口（MasterAdminCode 走路由），返回主站响应。</summary>
    /// <param name="action">InitController 上的动作名，如 InitDb、EnforceParseAll、GroupDelete。</param>
    /// <param name="query">附加查询串（如 GroupDelete 的 name）。</param>
    /// <param name="masterAdminCode">手动输入的 MasterAdminCode；为空时使用后台配置值。</param>
    public async Task<(int status, string body)> RunInit(string action, IReadOnlyDictionary<string, string>? query = null, string? masterAdminCode = null)
    {
        var baseAddr = _opts.MainSiteApiBase.TrimEnd('/');
        var effectiveCode = !string.IsNullOrWhiteSpace(masterAdminCode) ? masterAdminCode.Trim() : _opts.MasterAdminCode;
        var code = Uri.EscapeDataString(effectiveCode);
        var safeAction = Uri.EscapeDataString(action ?? "InitDb");
        // InitController 路由为 Init/{code}/[action]，不走全局 /api 前缀。
        var url = $"{baseAddr}/Init/{code}/{safeAction}";
        if (query is { Count: > 0 })
        {
            var q = new List<string>();
            foreach (var kv in query) q.Add($"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}");
            url += "?" + string.Join("&", q);
        }
        var client = _httpFactory.CreateClient();
        // 解析全量词条、标题回填等动作可能耗时较长，给足超时。
        client.Timeout = TimeSpan.FromSeconds(120);
        try
        {
            var resp = await client.GetAsync(url);
            var text = await resp.Content.ReadAsStringAsync();
            return ((int)resp.StatusCode, text);
        }
        catch (Exception ex)
        {
            return (502, JsonSerializer.Serialize(new { ok = false, message = $"无法连接主站后端：{ex.Message}" }));
        }
    }

    private DbFileInfo ReadDbFile()
    {
        var dbPath = Path.Combine(_opts.DataDir, "SqliteFiles", "fcloud3.db");
        if (!File.Exists(dbPath)) return new DbFileInfo(false, Path.GetFullPath(dbPath), 0, "—");
        var fi = new FileInfo(dbPath);
        return new DbFileInfo(true, Path.GetFullPath(dbPath), fi.Length,
            fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
    }

    private DockerInfo ReadDocker()
    {
        var socket = "/var/run/docker.sock";
        var present = File.Exists(socket);
        return new DockerInfo(present, socket, present);
    }

    private async Task<object> ProbeBackend()
    {
        if (string.IsNullOrWhiteSpace(_opts.MainSiteApiBase))
            return new { reachable = false, note = "未配置主站后端地址" };
        var client = _httpFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        try
        {
            var resp = await client.GetAsync(_opts.MainSiteApiBase.TrimEnd('/') + "/api/Auth/IdentityTest");
            return new { reachable = resp.IsSuccessStatusCode || (int)resp.StatusCode < 500, statusCode = (int)resp.StatusCode };
        }
        catch (Exception ex)
        {
            return new { reachable = false, note = ex.Message };
        }
    }

    private object ReadBuildInfo()
    {
        var file = Path.Combine(_opts.DataDir, "build-info.json");
        if (!File.Exists(file)) return new { branch = "—", commit = "—", commitTime = "—" };
        var text = File.ReadAllText(file);
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        string Get(string k) => root.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "—" : "—";
        return new { branch = Get("Branch"), commit = Get("Commit"), commitTime = Get("CommitTime") };
    }
}
