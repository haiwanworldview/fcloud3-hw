using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>控制台概览数据读取：构建信息、主站健康、邮件配置状态、整合日志与入侵记录。</summary>
public class DashboardReader
{
    private readonly ConsoleOptions _opts;
    private readonly MailOptions _mail;
    private readonly SecurityLogStore _logStore;
    private readonly IHttpClientFactory _httpFactory;
    private readonly DateTime _consoleStartTime = DateTime.Now;

    public DashboardReader(IOptions<ConsoleOptions> opts, IOptions<MailOptions> mail,
        SecurityLogStore logStore, IHttpClientFactory httpFactory)
    {
        _opts = opts.Value;
        _mail = mail.Value;
        _logStore = logStore;
        _httpFactory = httpFactory;
    }

    public record DeployInfo(string Branch, string Commit, string CommitTime, string ServerStartTime);

    public async Task<object> GetOverview()
    {
        var deploy = ReadDeployInfo();

        bool reachable = false;
        int? statusCode = null;
        string? healthError = null;
        try
        {
            var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            var resp = await client.GetAsync(_opts.MainSiteUrl);
            statusCode = (int)resp.StatusCode;
            reachable = resp.IsSuccessStatusCode || (int)resp.StatusCode is >= 200 and < 500;
        }
        catch (Exception ex)
        {
            healthError = ex.Message;
        }

        return new
        {
            mainSiteUrl = _opts.MainSiteUrl,
            reachable,
            statusCode,
            healthError,
            deploy,
            consoleStartTime = _consoleStartTime.ToString("yyyy-MM-dd HH:mm:ss"),
            mail = new
            {
                enabled = _mail.Enabled,
                smtpHost = _mail.SmtpHost,
                fromAddress = _mail.FromAddress,
                userName = _mail.UserName
            }
        };
    }

    public List<SecurityLogEntry> ListSecurityLogs() => _logStore.List();

    public List<SecurityLogEntry> ListIntrusions() =>
        _logStore.List().Where(x => x.Action == "consoleIntrusion").ToList();

    private DeployInfo ReadDeployInfo()
    {
        try
        {
            var dataDir = _opts.DataDir;
            var file = Path.Combine(dataDir, "build-info.json");
            if (!File.Exists(file)) return new DeployInfo("—", "—", "—", "—");
            var text = File.ReadAllText(file);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            string Get(string key) =>
                root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString() ?? "—" : "—";
            return new DeployInfo(Get("Branch"), Get("Commit"), Get("CommitTime"), "—");
        }
        catch
        {
            return new DeployInfo("—", "—", "—", "—");
        }
    }
}
