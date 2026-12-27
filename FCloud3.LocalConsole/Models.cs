namespace FCloud3.LocalConsole;

/// <summary>控制台运行配置（绑定 appsettings 的 Console 节）。</summary>
public class ConsoleOptions
{
    public string AllowedEmail { get; set; } = "";
    public string MainSiteUrl { get; set; } = "";
    public string DataDir { get; set; } = "Data";
    /// <summary>控制台挂载的子路径基址（如 /console）；经主站反向代理子路径暴露时使用，留空表示根路径（域名:端口直连）。</summary>
    public string PathBase { get; set; } = "";
    public int SessionHours { get; set; } = 12;
    public int CodeExpireMinutes { get; set; } = 10;
    public int ResendSeconds { get; set; } = 60;

    /// <summary>被管理主站的后端 API 地址（不含尾部斜杠），本地如 http://localhost:8099。</summary>
    public string MainSiteApiBase { get; set; } = "";
    /// <summary>代理主站接口时所扮演的站长用户 Id。</summary>
    public int AdminUserId { get; set; } = 9;
    /// <summary>主站 MasterAdminCode，用于初始化等大批量敏感操作。</summary>
    public string MasterAdminCode { get; set; } = "";
    /// <summary>与主站一致的 JWT 签发主体/受众。</summary>
    public string JwtDomain { get; set; } = "fcloud";
    /// <summary>与主站一致的 JWT 签名密钥。</summary>
    public string JwtSecretKey { get; set; } = "";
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
