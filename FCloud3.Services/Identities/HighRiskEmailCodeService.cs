using System.Security.Cryptography;
using System.Text;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 高危操作邮箱验证：6位验证码换一次性验证令牌，避免把密码语义扩散到各处
    /// </summary>
    public class HighRiskEmailCodeService
    {
        public const string TokenPrefix = "hr-email:";

        private const int ExpireMinutes = 10;
        private const int ResendSeconds = 60;
        private const int MaxAttempts = 5;
        private const int MaxSendsPerHour = 5;

        private static readonly Dictionary<int, CodeRecord> Records = new();
        private static readonly Dictionary<string, TokenRecord> Tokens = new();
        private static readonly object Lock = new();

        private class CodeRecord
        {
            public string Email { get; set; } = "";
            public string CodeHash { get; set; } = "";
            public DateTime ExpiresAt { get; set; }
            public DateTime LastSentAt { get; set; }
            public DateTime SendWindowStartedAt { get; set; }
            public int SendCountInWindow { get; set; }
            public int FailedAttempts { get; set; }
        }

        private class TokenRecord
        {
            public int UserId { get; set; }
            public DateTime ExpiresAt { get; set; }
        }

        public string? Create(int uid, string email, out string? errmsg)
        {
            errmsg = null;
            lock (Lock)
            {
                DateTime now = DateTime.Now;
                if (Records.TryGetValue(uid, out var existing))
                {
                    if ((now - existing.LastSentAt).TotalSeconds < ResendSeconds)
                    {
                        int wait = ResendSeconds - (int)(now - existing.LastSentAt).TotalSeconds;
                        errmsg = $"请等待{wait}秒后再重新发送验证码";
                        return null;
                    }
                    if ((now - existing.SendWindowStartedAt).TotalHours >= 1)
                    {
                        existing.SendWindowStartedAt = now;
                        existing.SendCountInWindow = 0;
                    }
                }
                else
                {
                    existing = new CodeRecord { SendWindowStartedAt = now };
                    Records[uid] = existing;
                }
                if (existing.SendCountInWindow >= MaxSendsPerHour)
                {
                    errmsg = "验证码发送过于频繁，请稍后再试";
                    return null;
                }

                string code = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
                existing.Email = email;
                existing.CodeHash = Hash(uid, email, code);
                existing.ExpiresAt = now.AddMinutes(ExpireMinutes);
                existing.LastSentAt = now;
                existing.SendCountInWindow++;
                existing.FailedAttempts = 0;
                return code;
            }
        }

        public void Discard(int uid, string email)
        {
            lock (Lock)
            {
                if (Records.TryGetValue(uid, out var record)
                    && string.Equals(record.Email, email, StringComparison.OrdinalIgnoreCase))
                {
                    Records.Remove(uid);
                }
            }
        }

        public bool ValidateAndConsume(int uid, string email, string? code, out string? token, out string? errmsg)
        {
            token = null;
            errmsg = null;
            code = (code ?? "").Trim();
            lock (Lock)
            {
                if (!Records.TryGetValue(uid, out var record))
                {
                    errmsg = "请先发送验证码";
                    return false;
                }
                if (DateTime.Now > record.ExpiresAt)
                {
                    Records.Remove(uid);
                    errmsg = "验证码已过期，请重新发送";
                    return false;
                }
                if (!string.Equals(record.Email, email, StringComparison.OrdinalIgnoreCase))
                {
                    errmsg = "验证码与当前邮箱不匹配，请重新发送";
                    return false;
                }
                if (record.FailedAttempts >= MaxAttempts)
                {
                    Records.Remove(uid);
                    errmsg = "验证码错误次数过多，请重新发送";
                    return false;
                }
                if (code.Length != 6 || record.CodeHash != Hash(uid, email, code))
                {
                    record.FailedAttempts++;
                    if (record.FailedAttempts >= MaxAttempts)
                    {
                        Records.Remove(uid);
                        errmsg = "验证码错误次数过多，请重新发送";
                    }
                    else
                    {
                        errmsg = "验证码错误";
                    }
                    return false;
                }

                Records.Remove(uid);
                CleanupTokens();
                token = TokenPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
                Tokens[token] = new TokenRecord
                {
                    UserId = uid,
                    ExpiresAt = DateTime.Now.AddMinutes(ExpireMinutes)
                };
                return true;
            }
        }

        /// <summary>
        /// 一次性验证令牌只能使用一次，成功即失效
        /// </summary>
        public bool ValidateToken(int uid, string? token, out string? errmsg)
        {
            errmsg = null;
            token = token ?? "";
            lock (Lock)
            {
                CleanupTokens();
                if (!Tokens.TryGetValue(token, out var record) || record.UserId != uid)
                {
                    errmsg = "邮箱验证已失效，请重新验证";
                    return false;
                }
                Tokens.Remove(token);
                if (DateTime.Now > record.ExpiresAt)
                {
                    errmsg = "邮箱验证已过期，请重新验证";
                    return false;
                }
                return true;
            }
        }

        private static void CleanupTokens()
        {
            DateTime now = DateTime.Now;
            foreach (string key in Tokens.Where(x => now > x.Value.ExpiresAt).Select(x => x.Key).ToList())
                Tokens.Remove(key);
        }

        private static string Hash(int uid, string email, string code)
        {
            string raw = $"{uid}:{email.ToLowerInvariant()}:{code}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        }
    }
}
