using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;

namespace FCloud3.LocalConsole.Services;

/// <summary>由既有 SMTP 配置发出控制台登录验证码邮件。</summary>
public class MailGateway
{
    private readonly MailOptions _mail;
    private readonly ILogger<MailGateway> _logger;

    public MailGateway(IOptions<MailOptions> mail, ILogger<MailGateway> logger)
    {
        _mail = mail.Value;
        _logger = logger;
    }

    public bool IsConfigured =>
        _mail.Enabled
        && !string.IsNullOrWhiteSpace(_mail.SmtpHost)
        && !string.IsNullOrWhiteSpace(_mail.UserName)
        && !string.IsNullOrWhiteSpace(_mail.Password)
        && !string.IsNullOrWhiteSpace(_mail.FromAddress);

    public async Task<bool> SendCodeAsync(string toEmail, string code)
    {
        if (!IsConfigured)
        {
            _logger.LogWarning("控制台验证码发送失败：邮件服务未配置");
            return false;
        }

        var subject = "海岏团队控制台登录验证码";
        var body = $"您好，您正在登录海岏团队 7755 本地管理控制台。\r\n" +
                   $"您的验证码是 {code}，请尽快填写，超时需重新获取。\r\n" +
                   "如非本人操作，请忽略本邮件。";

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(_mail.FromAddress, _mail.FromDisplayName, Encoding.UTF8),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                Body = body,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = false
            };
            message.To.Add(toEmail);

            using var client = new SmtpClient(_mail.SmtpHost, _mail.SmtpPort)
            {
                EnableSsl = _mail.EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(_mail.UserName, _mail.Password),
                Timeout = 15000
            };
            await client.SendMailAsync(message);
            _logger.LogInformation("控制台验证码已发送至 {email}", toEmail);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "控制台验证码发送失败，目标 {email}", toEmail);
            return false;
        }
    }
}
