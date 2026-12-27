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
builder.Services.AddHttpClient();

var app = builder.Build();

var opts = builder.Configuration.GetSection("Console").Get<ConsoleOptions>() ?? new ConsoleOptions();
var gate = app.Services.GetRequiredService<CodeGate>();
var sessions = app.Services.GetRequiredService<SessionService>();
var mail = app.Services.GetRequiredService<MailGateway>();
var logStore = app.Services.GetRequiredService<SecurityLogStore>();
var dashboard = app.Services.GetRequiredService<DashboardReader>();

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
        Path = "/"
    });
    return Results.Json(new { ok = true, email });
});

// 退出登录：立即作废服务端会话并清除 Cookie
app.MapPost("/api/logout", (HttpContext ctx) =>
{
    sessions.Revoke(ReadToken(ctx));
    ctx.Response.Cookies.Delete(SessionService.CookieName, new CookieOptions
    {
        Path = "/",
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

app.Run("http://0.0.0.0:7755");

record SendCodeReq(string? Email);
record VerifyReq(string? Email, string? Code);
