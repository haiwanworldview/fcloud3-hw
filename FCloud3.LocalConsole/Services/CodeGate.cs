using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>
/// 控制台邮箱验证码门禁：内存中发放/校验一次性 6 位验证码。
/// 仅当邮箱等于配置的白名单地址且验证码正确时才放行。
/// </summary>
public class CodeGate
{
    private readonly ConsoleOptions _opts;
    private readonly Dictionary<string, CodeRecord> _records = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public CodeGate(IOptions<ConsoleOptions> opts) => _opts = opts.Value;

    private class CodeRecord
    {
        public string Email { get; set; } = "";
        public string Code { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
        public DateTime LastSentAt { get; set; }
    }

    /// <summary>为白名单邮箱生成并记录验证码；返回验证码，失败返回 null。</summary>
    public string? Issue(string email, out string? errmsg)
    {
        errmsg = null;
        lock (_lock)
        {
            var now = DateTime.Now;
            if (_records.TryGetValue(email, out var existing))
            {
                var wait = _opts.ResendSeconds - (int)(now - existing.LastSentAt).TotalSeconds;
                if (wait > 0)
                {
                    errmsg = $"请等待{wait}秒后再重新发送验证码";
                    return null;
                }
            }

            var code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
            _records[email] = new CodeRecord
            {
                Email = email,
                Code = code,
                ExpiresAt = now.AddMinutes(_opts.CodeExpireMinutes),
                LastSentAt = now
            };
            return code;
        }
    }

    /// <summary>
    /// 校验邮箱与验证码。校验通过后立即作废该验证码。
    /// </summary>
    /// <param name="correctCode">命中未过期记录时的正确验证码（用于入侵日志留痕），否则为 null。</param>
    public bool Verify(string email, string? code, out string? correctCode)
    {
        lock (_lock)
        {
            correctCode = null;
            var now = DateTime.Now;
            CodeRecord? record = null;
            _records.TryGetValue(email, out record);
            if (record is not null && now > record.ExpiresAt)
            {
                _records.Remove(email);
                record = null;
            }
            if (record is not null) correctCode = record.Code;

            var emailOk = string.Equals(email, _opts.AllowedEmail, StringComparison.OrdinalIgnoreCase);
            var codeOk = record is not null
                         && string.Equals((code ?? "").Trim(), record.Code, StringComparison.OrdinalIgnoreCase);

            if (emailOk && codeOk)
            {
                _records.Remove(email);
                return true;
            }
            return false;
        }
    }
}
