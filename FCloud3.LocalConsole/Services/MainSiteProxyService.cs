using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>
/// 向主站后端反向代理：用控制台配置的站长身份签发长效 JWT 注入鉴权头，
/// 透传方法、查询串与请求体，把主站响应原样返回给控制台前端。
/// </summary>
public class MainSiteProxyService
{
    private readonly ConsoleOptions _opts;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<MainSiteProxyService> _logger;
    private readonly TimeSpan _tokenLifetime = TimeSpan.FromHours(12);

    public MainSiteProxyService(IOptions<ConsoleOptions> opts, IHttpClientFactory httpFactory,
        ILogger<MainSiteProxyService> logger)
    {
        _opts = opts.Value;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_opts.MainSiteApiBase)
        && !string.IsNullOrWhiteSpace(_opts.JwtSecretKey);

    /// <summary>代理结果：状态码、响应正文、内容类型。</summary>
    public record ProxyResult(int Status, string Body, string? ContentType);

    /// <summary>
    /// 转发到主站后端。
    /// </summary>
    /// <param name="seg">主站控制器下相对路径，如 AdminQuery/QueryUser</param>
    /// <param name="method">HTTP 方法</param>
    /// <param name="query">查询键值对</param>
    /// <param name="body">请求体原文（GET 为 null）</param>
    /// <param name="contentType">请求体内容类型</param>
    public async Task<ProxyResult> Forward(string seg, string method,
        IReadOnlyDictionary<string, string>? query, string? body, string? contentType)
    {
        if (!IsConfigured)
            return new ProxyResult(502, JsonSerializer.Serialize(new { ok = false, message = "未配置主站后端地址或 JWT 密钥" }), "application/json");

        var baseAddr = _opts.MainSiteApiBase.TrimEnd('/');
        var url = $"{baseAddr}/api/{seg.TrimStart('/')}";
        if (query is { Count: > 0 })
        {
            var q = new QueryBuilder();
            foreach (var kv in query) q.Add(kv.Key, kv.Value);
            url += "?" + q.ToString();
        }

        var client = _httpFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        using var req = new HttpRequestMessage(new HttpMethod(method), url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", IssueAdminToken());

        if (!string.IsNullOrEmpty(body))
        {
            req.Content = new StringContent(body, Encoding.UTF8, contentType ?? "application/json");
        }

        try
        {
            var resp = await client.SendAsync(req);
            var text = await resp.Content.ReadAsStringAsync();
            var ct = resp.Content.Headers.ContentType?.MediaType;
            return new ProxyResult((int)resp.StatusCode, text, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "代理主站请求失败 {method} {seg}", method, seg);
            return new ProxyResult(502, JsonSerializer.Serialize(new { ok = false, message = $"无法连接主站后端：{ex.Message}" }), "application/json");
        }
    }

    /// <summary>用与主站一致的密钥签发站长长效 JWT（载荷对齐主站 AuthController）。</summary>
    private string IssueAdminToken()
    {
        var secret = Encoding.UTF8.GetBytes(_opts.JwtSecretKey);
        var now = DateTimeOffset.Now;
        var nowSec = now.ToUnixTimeSeconds();
        var exp = now.Add(_tokenLifetime).ToUnixTimeSeconds();

        var header = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payload = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [JwtRegistered.Issuer] = _opts.JwtDomain,
            [JwtRegistered.Audience] = _opts.JwtDomain,
            [JwtRegistered.NameId] = _opts.AdminUserId.ToString(),
            ["loginAtMs"] = now.ToUnixTimeMilliseconds().ToString(),
            [JwtRegistered.Nbf] = nowSec,
            [JwtRegistered.Exp] = exp,
        });

        var h = Base64UrlNoPad(Encoding.UTF8.GetBytes(header));
        var p = Base64UrlNoPad(Encoding.UTF8.GetBytes(payload));
        var sig = Base64UrlNoPad(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes($"{h}.{p}")));
        return $"{h}.{p}.{sig}";
    }

    private static string Base64UrlNoPad(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static class JwtRegistered
    {
        public const string Issuer = "iss";
        public const string Audience = "aud";
        public const string NameId = "nameid";
        public const string Nbf = "nbf";
        public const string Exp = "exp";
    }

    /// <summary>极简查询串拼接（避免引入额外包）。</summary>
    private class QueryBuilder
    {
        private readonly List<string> _parts = new();
        public void Add(string key, string value) =>
            _parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
        public override string ToString() => string.Join("&", _parts);
    }
}
