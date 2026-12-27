using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>控制台登录会话：内存令牌 + HttpOnly Cookie 校验。</summary>
public class SessionService
{
    private readonly ConsoleOptions _opts;
    private readonly Dictionary<string, SessionRecord> _sessions = new();
    private readonly object _lock = new();

    public const string CookieName = "fcloudConsoleToken";

    public SessionService(IOptions<ConsoleOptions> opts) => _opts = opts.Value;

    private class SessionRecord
    {
        public string Email { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
    }

    public string Issue(string email)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        lock (_lock)
        {
            _sessions[token] = new SessionRecord
            {
                Email = email,
                ExpiresAt = DateTime.Now.AddHours(_opts.SessionHours)
            };
        }
        return token;
    }

    public bool Validate(string? token, out string email)
    {
        email = "";
        if (string.IsNullOrWhiteSpace(token)) return false;
        lock (_lock)
        {
            if (!_sessions.TryGetValue(token, out var record)) return false;
            if (DateTime.Now > record.ExpiresAt)
            {
                _sessions.Remove(token);
                return false;
            }
            email = record.Email;
            return true;
        }
    }

    public void Revoke(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        lock (_lock) _sessions.Remove(token);
    }
}
