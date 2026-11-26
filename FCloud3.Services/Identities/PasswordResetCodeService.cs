using System.Security.Cryptography;
using System.Text;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 自助重置密码验证码：6位数字、10分钟有效、最多验证5次、60秒内不可重复发送
    /// </summary>
    public class PasswordResetCodeService
    {
        private const int ExpireMinutes = 10;
        private const int ResendSeconds = 60;
        private const int MaxAttempts = 5;
        private const int MaxSendsPerHour = 5;

        private static readonly Dictionary<int, CodeRecord> Records = new();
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

        /// <summary>
        /// 生成并保存验证码，调用方负责发送邮件；返回 null 表示触发了发送限制
        /// </summary>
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

        public bool ValidateAndConsume(int uid, string email, string? code, out string? errmsg)
        {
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
                return true;
            }
        }

        private static string Hash(int uid, string email, string code)
        {
            string raw = $"{uid}:{email.ToLowerInvariant()}:{code}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        }
    }
}
