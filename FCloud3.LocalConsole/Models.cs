namespace FCloud3.LocalConsole;

/// <summary>控制台运行配置（绑定 appsettings 的 Console 节）。</summary>
public class ConsoleOptions
{
    public string AllowedEmail { get; set; } = "";
    public string MainSiteUrl { get; set; } = "";
    public string DataDir { get; set; } = "Data";
    public int SessionHours { get; set; } = 12;
    public int CodeExpireMinutes { get; set; } = 10;
    public int ResendSeconds { get; set; } = 60;
}

/// <summary>邮件发信配置（绑定 appsettings 的 Email 节）。</summary>
public class MailOptions
{
    public bool Enabled { get; set; }
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromDisplayName { get; set; } = "海岏团队";
}

/// <summary>
/// 整合日志条目，字段与主站 SecurityActionLogService.Entry 保持一致，
/// 以便控制台与主站读写同一份 Data/SecurityActionLog/actions.json。
/// </summary>
public class SecurityLogEntry
{
    public long Id { get; set; }
    public string Action { get; set; } = "";
    public int OperatorId { get; set; }
    public string OperatorName { get; set; } = "";
    public int TargetUserId { get; set; }
    public string TargetUserName { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Time { get; set; } = "";
}
