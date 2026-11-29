using System.Net.Mail;
using System.Text.Json;
using FCloud3.Services.Ai;
using Microsoft.Extensions.Configuration;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 邮件服务配置：优先读取管理面板保存的运行时配置，
    /// 没有运行时配置时回退到 appsettings 的 Email 节。
    /// SMTP 密码使用与 AI Key 相同的 AES 服务加密后落盘，不提交到 Git。
    /// </summary>
    public class EmailSettingsService(IConfiguration config, IAiApiKeyEncryption encryption)
    {
        public static string BaseDir { get; set; } = "";
        private readonly object _lock = new();

        private string FilePath => Path.Combine(BaseDir, "Data", "EmailSettings", "settings.json");

        public class View
        {
            public bool Enabled { get; set; }
            public string SmtpHost { get; set; } = "";
            public int SmtpPort { get; set; } = 587;
            public bool EnableSsl { get; set; } = true;
            public string UserName { get; set; } = "";
            public string FromAddress { get; set; } = "";
            public string FromDisplayName { get; set; } = "海岏团队";
            public bool PasswordSet { get; set; }
            public string Source { get; set; } = "config";
            public string Updated { get; set; } = "";
            public int UpdatedBy { get; set; }
            public string UpdatedByName { get; set; } = "";
        }

        public class Effective
        {
            public bool Enabled { get; set; }
            public string SmtpHost { get; set; } = "";
            public int SmtpPort { get; set; } = 587;
            public bool EnableSsl { get; set; } = true;
            public string UserName { get; set; } = "";
            public string Password { get; set; } = "";
            public string FromAddress { get; set; } = "";
            public string FromDisplayName { get; set; } = "海岏团队";
            public string Source { get; set; } = "config";

            public bool IsConfigured =>
                Enabled
                && !string.IsNullOrWhiteSpace(SmtpHost)
                && !string.IsNullOrWhiteSpace(UserName)
                && !string.IsNullOrWhiteSpace(Password)
                && !string.IsNullOrWhiteSpace(FromAddress);
        }

        public class SaveInput
        {
            public bool Enabled { get; set; }
            public string? SmtpHost { get; set; }
            public int SmtpPort { get; set; } = 587;
            public bool EnableSsl { get; set; } = true;
            public string? UserName { get; set; }
            public string? FromAddress { get; set; }
            public string? FromDisplayName { get; set; }
        }

        private class Stored
        {
            public bool Enabled { get; set; }
            public string SmtpHost { get; set; } = "";
            public int SmtpPort { get; set; } = 587;
            public bool EnableSsl { get; set; } = true;
            public string UserName { get; set; } = "";
            public string PasswordEncrypted { get; set; } = "";
            public string FromAddress { get; set; } = "";
            public string FromDisplayName { get; set; } = "海岏团队";
            public string Updated { get; set; } = "";
            public int UpdatedBy { get; set; }
            public string UpdatedByName { get; set; } = "";
        }

        private Stored? ReadStored()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return null;
                var text = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<Stored>(text);
            }
            catch
            {
                return null;
            }
        }

        private string TryDecrypt(string? cipherText)
        {
            try
            {
                return encryption.Decrypt(cipherText);
            }
            catch
            {
                return "";
            }
        }

        public Effective GetEffective()
        {
            lock (_lock)
            {
                var stored = ReadStored();
                if (stored is not null)
                {
                    return new Effective
                    {
                        Enabled = stored.Enabled,
                        SmtpHost = stored.SmtpHost.Trim(),
                        SmtpPort = stored.SmtpPort is > 0 and <= 65535 ? stored.SmtpPort : 587,
                        EnableSsl = stored.EnableSsl,
                        UserName = stored.UserName.Trim(),
                        Password = TryDecrypt(stored.PasswordEncrypted),
                        FromAddress = stored.FromAddress.Trim(),
                        FromDisplayName = string.IsNullOrWhiteSpace(stored.FromDisplayName) ? "海岏团队" : stored.FromDisplayName.Trim(),
                        Source = "admin"
                    };
                }

                return new Effective
                {
                    Enabled = config.GetValue<bool>("Email:Enabled"),
                    SmtpHost = (config["Email:SmtpHost"] ?? "").Trim(),
                    SmtpPort = config.GetValue("Email:SmtpPort", 587),
                    EnableSsl = config.GetValue("Email:EnableSsl", true),
                    UserName = (config["Email:UserName"] ?? "").Trim(),
                    Password = TryDecrypt(config["Email:Password"]),
                    FromAddress = (config["Email:FromAddress"] ?? "").Trim(),
                    FromDisplayName = string.IsNullOrWhiteSpace(config["Email:FromDisplayName"])
                        ? "海岏团队"
                        : config["Email:FromDisplayName"]!.Trim(),
                    Source = "config"
                };
            }
        }

        public View GetView()
        {
            var effective = GetEffective();
            var stored = ReadStored();
            return new View
            {
                Enabled = effective.Enabled,
                SmtpHost = effective.SmtpHost,
                SmtpPort = effective.SmtpPort,
                EnableSsl = effective.EnableSsl,
                UserName = effective.UserName,
                FromAddress = effective.FromAddress,
                FromDisplayName = effective.FromDisplayName,
                PasswordSet = !string.IsNullOrWhiteSpace(effective.Password),
                Source = effective.Source,
                Updated = stored?.Updated ?? "",
                UpdatedBy = stored?.UpdatedBy ?? 0,
                UpdatedByName = stored?.UpdatedByName ?? ""
            };
        }

        public bool Save(SaveInput input, string? newPassword, int operatorId, string? operatorName, out string? errmsg)
        {
            errmsg = null;
            var host = (input.SmtpHost ?? "").Trim();
            var userName = (input.UserName ?? "").Trim();
            var fromAddress = (input.FromAddress ?? "").Trim();
            var fromName = (input.FromDisplayName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(fromName))
                fromName = "海岏团队";

            if (input.SmtpPort <= 0 || input.SmtpPort > 65535)
            {
                errmsg = "SMTP 端口应在 1~65535 之间";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(fromAddress))
            {
                try
                {
                    _ = new MailAddress(fromAddress);
                }
                catch
                {
                    errmsg = "发件地址格式不正确";
                    return false;
                }
            }

            lock (_lock)
            {
                var current = GetEffective();
                var password = string.IsNullOrWhiteSpace(newPassword) ? current.Password : newPassword;
                if (input.Enabled && (string.IsNullOrWhiteSpace(host)
                    || string.IsNullOrWhiteSpace(userName)
                    || string.IsNullOrWhiteSpace(password)
                    || string.IsNullOrWhiteSpace(fromAddress)))
                {
                    errmsg = "启用邮件服务前，请填写 SMTP 服务器、发信账号、授权码和发件地址";
                    return false;
                }

                var stored = new Stored
                {
                    Enabled = input.Enabled,
                    SmtpHost = host,
                    SmtpPort = input.SmtpPort,
                    EnableSsl = input.EnableSsl,
                    UserName = userName,
                    PasswordEncrypted = encryption.Encrypt(password),
                    FromAddress = fromAddress,
                    FromDisplayName = fromName,
                    Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    UpdatedBy = operatorId,
                    UpdatedByName = (operatorName ?? "").Trim()
                };

                try
                {
                    var dir = Path.GetDirectoryName(FilePath);
                    if (dir is not null)
                        Directory.CreateDirectory(dir);
                    var tmp = FilePath + ".tmp";
                    File.WriteAllText(tmp, JsonSerializer.Serialize(stored));
                    File.Move(tmp, FilePath, true);
                    return true;
                }
                catch (Exception ex)
                {
                    errmsg = $"邮件服务配置保存失败：{ex.Message}";
                    return false;
                }
            }
        }
    }
}
