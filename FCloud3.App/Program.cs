using FCloud3.Repos;
using FCloud3.DbContexts;
using Microsoft.EntityFrameworkCore;
using FCloud3.Repos.Identities;
using FCloud3.App.Services;
using FCloud3.App.Services.Logging;
using FCloud3.Services;
using FCloud3.Services.Identities;
using Serilog;
using FCloud3.App.Services.Authentication;
using FCloud3.App.Services.Utils;
using FCloud3.Sso.Issuer;
using FCloud3.App.Services.FicKit;
using Aurouscia.FicKit.Currency;
using Aurouscia.FicKit.Article;
using Aurouscia.FicKit.TransportPaint;
using Aurouscia.FicKit.TransportPaint.Options;

try
{

    var builder = WebApplication.CreateBuilder(args);

    //读取配置
    var c = builder.Configuration;

    //注册服务容器
    //为服务容器和Log静态对象添加Serilog
    builder.Services.AddSerilog(c);
    //添加数据库读写功能
    builder.Services.AddRepos(c);
    //添加业务功能
    builder.Services.AddFCloudServices(c);
    //添加app本身的功能，例如Controller
    builder.Services.AddAppServices(c);
    builder.Services.AddHostedService<FCloud3.App.Services.WikiViolationAutoHideService>();
    builder.Services.AddHostedService<FCloud3.App.Services.EmailNotifyReminderService>();
    //周期校正默认用户组名单，兜底保证成员与等级/注销状态一致
    builder.Services.AddHostedService<FCloud3.App.Services.DefaultUserGroupSyncService>();
    //在线状态记录（进程内），私聊页用它判断对方是否在线
    builder.Services.AddSingleton<FCloud3.App.Services.OnlinePresenceTracker>();
    //正在输入状态记录（进程内），私聊页用它显示“对方正在输入”
    builder.Services.AddSingleton<FCloud3.App.Services.TypingTracker>();
    //群聊会话页面在线记录（进程内），按群统计当前打开了该群聊页面的成员，与私聊在线口径分开
    builder.Services.AddSingleton<FCloud3.Services.Messages.GroupPresenceTracker>();
    //添加jwt鉴权(authentication)
    builder.Services.AddJwtAuthentication(c);
    //添加跨域配置
    builder.Services.AddConfiguredCors(c);

    builder.AddFicKitServices();
    builder.SetupFicKitCurrency();
    builder.SetupFicKitArticle();
    builder.SetupFicKitTransportPaint();

    var app = builder.Build();

    // 启动时自动补齐数据库迁移，避免部署新版本后因缺列导致页面报错
    using (var scope = app.Services.CreateScope())
    {
        try
        {
            scope.ServiceProvider.GetRequiredService<FCloudContext>().Database.Migrate();
            Log.Information("主数据库迁移检查完成");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "主数据库迁移检查失败，请手动执行初始化接口");
        }
    }

    // 保证本站有且只有 admin 一个站长
    using (var scope = app.Services.CreateScope())
    {
        try
        {
            var count = scope.ServiceProvider.GetRequiredService<UserRepo>().EnforceUniqueAdminStationMaster();
            if (count > 0)
                Log.Information("已校正 {Count} 个账号，确保只有 admin 是站长", count);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "校正唯一站长失败（数据库可能尚未初始化）");
        }
    }

    // 维护默认用户组「海岏团队」：会员及以上自动加入，低于会员自动退出，组长固定为站长
    using (var scope = app.Services.CreateScope())
    {
        try
        {
            var changed = scope.ServiceProvider
                .GetRequiredService<DefaultUserGroupService>().EnsureAndSyncAll();
            if (changed > 0)
                Log.Information("已校正默认用户组成员，变更 {Count} 条", changed);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "校正默认用户组成员失败（数据库可能尚未初始化）");
        }
    }

    //词条访问设置文件所在的基础目录（与 Data 目录同级）
    FCloud3.Services.Etc.WikiAccessSettingService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.SiteAnnouncementService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.InviteCodeService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.GlobalLogoutService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.LoginRestrictionService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.PasswordRevokeService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.UserSessionRevokeService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.SecurityActionLogService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Identities.EmailSettingsService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.HumanVerificationSettingService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.HumanVerificationFailureLogService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Sys.DeploymentInfoService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Sys.AdminStatusAccessService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.ContentHiddenService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Wiki.WikiViolationService.BaseDir = app.Environment.ContentRootPath;

    //TransportPaint 素材/数据静态文件须在默认静态文件之前
    var tpOptions = app.Services.GetService<TransportPaintOptions>();
    if (tpOptions is not null)
        app.UseFicKitTransportPaintStaticFiles(tpOptions);

    //配置请求管道
    app.UseConfiguredCors();

    app.UseFileServer();

    app.UseRouting();

    app.UseMiddleware<FCloud3.App.Services.Middlewares.TrafficRecorderMiddleware>();

    app.UseAnomalyMonitoring();
    
    app.UseRequestLogging();

    app.UseAuthentication();
    app.UseMiddleware<GlobalLogoutMiddleware>();
    app.UseAuthorization();
    app.UseMiddleware<FCloud3.App.Services.OnlinePresenceMiddleware>();

    app.InitializeFicKitCurrencyDatabase();
    app.InitializeFicKitArticleDatabase();
    app.MapFicKitCurrency();
    app.MapFicKitArticle();
    if (tpOptions is not null)
    {
        app.InitializeFicKitTransportPaintDatabase();
        app.MapFicKitTransportPaint();
    }
    app.MapF3SsoIssuerEndpoints();

    app.MapControllerRoute(
        name: "api",
        pattern: "api/{controller}/{action}");

    Log.Information("FCloud3.App启用成功=============================================");
    app.Run();
}
catch(Exception ex)
{
    if(ex is not HostAbortedException)
        Log.Error(ex, "FCloud3.App启动失败=============================================");
}
finally
{
    Log.CloseAndFlush();
}