using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Logging;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 发送站内邮箱验证码。SMTP 参数优先使用管理面板保存的运行时配置，
    /// 没有运行时配置时回退到 appsettings 的 Email 节。
    /// </summary>
    public class EmailSenderService(EmailSettingsService emailSettings, ILogger<EmailSenderService> logger)
    {
        private readonly EmailSettingsService _emailSettings = emailSettings;
        private readonly ILogger<EmailSenderService> _logger = logger;

        public bool IsConfigured()
            => _emailSettings.GetEffective().IsConfigured;

        public async Task<bool> SendBindCodeAsync(string toEmail, string userName, string code)
        {
            string body = $"您好，{userName}，您正在申请绑定{toEmail}至海岏团队(hwr.whjmctshb.com)。" +
                          $"您的验证码是{code}。如有问题，欢迎联系3759403663@qq.com。" +
                          "如您未申请过此服务，请忽略本邮件。";
            return await SendAsync(toEmail, "海岏团队邮箱绑定验证码", body, "邮箱绑定");
        }

        public async Task<bool> SendHighRiskActionCodeAsync(string toEmail, string userName, string code)
        {
            string body = $"您好，{userName}。您正在验证海岏团队的高危操作身份。" +
                          $"验证码是{code}，验证码在10分钟内有效。" +
                          "如非本人操作，请忽略本邮件。";
            return await SendAsync(toEmail, "海岏团队高危操作验证码", body, "高危操作验证");
        }

        public async Task<bool> SendPasswordResetCodeAsync(string toEmail, string userName, string code)
        {
            string body = $"您好，{userName}。您正在使用本邮箱重置您在海岏团队的密码。" +
                          $"验证码是{code}，验证码在10分钟内有效。" +
                          "如果你没有进行本操作，请忽略本邮件。";
            return await SendAsync(toEmail, "海岏团队密码重置验证码", body, "密码重置");
        }

        private async Task<bool> SendAsync(string toEmail, string subject, string body, string logKind)
        {
            var settings = _emailSettings.GetEffective();
            if (!settings.IsConfigured)
            {
                _logger.LogWarning("{kind}验证码发送失败：邮件服务未配置或未启用", logKind);
                return false;
            }

            string host = settings.SmtpHost;
            int port = settings.SmtpPort;
            bool enableSsl = settings.EnableSsl;
            string smtpUser = settings.UserName;
            string smtpPwd = settings.Password;
            string fromAddress = settings.FromAddress;
            string fromName = settings.FromDisplayName;

            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(fromAddress, fromName, Encoding.UTF8),
                    Subject = subject,
                    SubjectEncoding = Encoding.UTF8,
                    Body = body,
                    BodyEncoding = Encoding.UTF8,
                    IsBodyHtml = false
                };
                message.To.Add(toEmail);

                using var client = new SmtpClient(host, port)
                {
                    EnableSsl = enableSsl,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false,
                    Credentials = new NetworkCredential(smtpUser, smtpPwd),
                    Timeout = 15000
                };
                await client.SendMailAsync(message);
                _logger.LogInformation("{kind}验证码已发送至 {email}", logKind, toEmail);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{kind}验证码发送失败，目标 {email}", logKind, toEmail);
                return false;
            }
        }
    }
}
