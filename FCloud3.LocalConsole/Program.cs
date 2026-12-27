using FCloud3.LocalConsole;
using FCloud3.LocalConsole.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ConsoleOptions>(builder.Configuration.GetSection("Console"));
builder.Services.Configure<MailOptions>(builder.Configuration.GetSection("Email"));

builder.Services.AddSingleton<CodeGate>();
builder.Services.AddSingleton<SessionService>();
builder.Services.AddSingleton<SecurityLogStore>();
builder.Services.AddSingleton<MailGateway>();
builder.Services.AddSingleton<DashboardReader>();
builder.Services.AddSingleton<MainSiteProxyService>();
builder.Services.AddSingleton<MaintenanceService>();
builder.Services.AddHttpClient();

var app = builder.Build();

var opts = builder.Configuration.GetSection("Console").Get<ConsoleOptions>() ?? new ConsoleOptions();
var pathBase = (opts.PathBase ?? "").TrimEnd('/');
// 经主站反向代理子路径（如 /console/）暴露时，把基址剥到 PathBase，静态文件与端点均按此前缀处理。
if (!string.IsNullOrEmpty(pathBase))
    app.UsePathBase(pathBase);
var cookiePath = string.IsNullOrEmpty(pathBase) ? "/" : pathBase;

var gate = app.Services.GetRequiredService<CodeGate>();
var sessions = app.Services.GetRequiredService<SessionService>();
var mail = app.Services.GetRequiredService<MailGateway>();
var logStore = app.Services.GetRequiredService<SecurityLogStore>();
var dashboard = app.Services.GetRequiredService<DashboardReader>();
var proxy = app.Services.GetRequiredService<MainSiteProxyService>();
var maintenance = app.Services.GetRequiredService<MaintenanceService>();

app.UseDefaultFiles();
app.UseStaticFiles();

static string? ReadToken(HttpContext ctx) =>
    ctx.Request.Cookies.TryGetValue(SessionService.CookieName, out var v) ? v : null;

static bool IsAuthenticated(HttpContext ctx, SessionService sessions, out string email)
{
    return sessions.Validate(ReadToken(ctx), out email!);
}

void RecordIntrusion(string email, string? correctCode, string? enteredCode, string stage)
{
    var detail = $"阶段：{stage}；邮箱：{email}；正确验证码：{correctCode ?? "—"}；错误验证码：{(enteredCode ?? "—").Trim()}";
    logStore.Record("consoleIntrusion", "7755控制台", "侵入7755端口", detail);
}

// 会话状态
app.MapGet("/api/me", (HttpContext ctx) =>
{
    if (IsAuthenticated(ctx, sessions, out var email))
        return Results.Ok(new { ok = true, email });
    return Results.Ok(new { ok = false });
});

// 发送验证码（仅白名单邮箱发出）
app.MapPost("/api/send-code", async (HttpContext ctx, SendCodeReq? req) =>
{
    var email = (req?.Email ?? "").Trim().ToLowerInvariant();
    if (!string.Equals(email, opts.AllowedEmail, StringComparison.OrdinalIgnoreCase))
    {
        RecordIntrusion(email, null, null, "发送验证码（邮箱不符）");
        return Results.Json(new { ok = false, message = "验证失败" });
    }

    var code = gate.Issue(email, out var errmsg);
    if (code is null)
        return Results.Json(new { ok = false, message = errmsg ?? "验证码发送失败" });

    var sent = await mail.SendCodeAsync(email, code);
    if (!sent)
        return Results.Json(new { ok = false, message = "验证码邮件发送失败，请稍后重试" });

    return Results.Json(new { ok = true, message = "验证码已发送至登记邮箱" });
});

// 校验邮箱 + 验证码，通过后下发会话 Cookie
app.MapPost("/api/verify", (HttpContext ctx, VerifyReq? req) =>
{
    var email = (req?.Email ?? "").Trim().ToLowerInvariant();
    var code = req?.Code ?? "";

    var ok = gate.Verify(email, code, out var correctCode);
    if (!ok)
    {
        RecordIntrusion(email, correctCode, code, "校验验证码");
        return Results.Json(new { ok = false, message = "邮箱或验证码不正确" }, statusCode: 401);
    }

    var token = sessions.Issue(email);
    // 浏览器会话级 Cookie：不写持久化过期时间，关闭浏览器即清除；服务端仍按 SessionHours 校验有效期。
    ctx.Response.Cookies.Append(SessionService.CookieName, token, new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Path = cookiePath
    });
    return Results.Json(new { ok = true, email });
});

// 退出登录：立即作废服务端会话并清除 Cookie
app.MapPost("/api/logout", (HttpContext ctx) =>
{
    sessions.Revoke(ReadToken(ctx));
    ctx.Response.Cookies.Delete(SessionService.CookieName, new CookieOptions
    {
        Path = cookiePath,
        SameSite = SameSiteMode.Lax
    });
    return Results.Json(new { ok = true });
});

// 以下接口需要已通过控制台门禁
app.MapGet("/api/overview", async (HttpContext ctx) =>
    IsAuthenticated(ctx, sessions, out _)
        ? Results.Ok(await dashboard.GetOverview())
        : Results.Json(new { ok = false }, statusCode: 401));

app.MapGet("/api/security-logs", (HttpContext ctx) =>
    IsAuthenticated(ctx, sessions, out _)
        ? Results.Ok(dashboard.ListSecurityLogs())
        : Results.Json(new { ok = false }, statusCode: 401));

app.MapGet("/api/intrusions", (HttpContext ctx) =>
    IsAuthenticated(ctx, sessions, out _)
        ? Results.Ok(dashboard.ListIntrusions())
        : Results.Json(new { ok = false }, statusCode: 401));

// 维护概览：数据库文件、Docker 可用性、部署信息、主站后端可达性
app.MapGet("/api/maintenance/overview", async (HttpContext ctx) =>
    IsAuthenticated(ctx, sessions, out _)
        ? Results.Ok(await maintenance.GetOverview())
        : Results.Json(new { ok = false }, statusCode: 401));

// 初始化 / 维护动作：调用主站 Init/{code}/{action}（MasterAdminCode 在后端注入，前端可手动覆盖）
app.MapPost("/api/maintenance/init", async (HttpContext ctx, InitReq? req) =>
{
    if (!IsAuthenticated(ctx, sessions, out _))
        return Results.Json(new { ok = false }, statusCode: 401);
    var query = req?.Query ?? new Dictionary<string, string>();
    var (status, body) = await maintenance.RunInit(req?.Action ?? "InitDb", query, req?.MasterAdminCode);
    return Results.Content(body, "application/json", System.Text.Encoding.UTF8, status);
});

// 主站后端反向代理：控制台前端经此访问主站后台接口，由后端注入站长 JWT。
// 路径形如 /api/proxy/AdminQuery/QueryUser?ID=9
app.Map("/api/proxy/{**seg}", async (HttpContext ctx, string seg) =>
{
    if (!IsAuthenticated(ctx, sessions, out _))
        return Results.Json(new { ok = false }, statusCode: 401);

    string? body = null;
    var contentType = ctx.Request.ContentType;
    if (!HttpMethods.IsGet(ctx.Request.Method) && ctx.Request.ContentLength is > 0)
    {
        using var reader = new System.IO.StreamReader(ctx.Request.Body, System.Text.Encoding.UTF8);
        body = await reader.ReadToEndAsync();
    }

    var query = new Dictionary<string, string>();
    foreach (var q in ctx.Request.Query)
        query[q.Key] = q.Value.ToString();

    var res = await proxy.Forward(seg, ctx.Request.Method, query, body, contentType);
    return Results.Content(res.Body, res.ContentType ?? "application/json",
        System.Text.Encoding.UTF8, res.Status);
});

app.Run("http://0.0.0.0:7755");

record SendCodeReq(string? Email);
record VerifyReq(string? Email, string? Code);
record InitReq(string? Action, Dictionary<string, string>? Query, string? MasterAdminCode);
