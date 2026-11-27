using FCloud3.Repos;
using FCloud3.Repos.Identities;
using FCloud3.App.Services;
using FCloud3.App.Services.Logging;
using FCloud3.Services;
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
    //添加jwt鉴权(authentication)
    builder.Services.AddJwtAuthentication(c);
    //添加跨域配置
    builder.Services.AddConfiguredCors(c);

    builder.AddFicKitServices();
    builder.SetupFicKitCurrency();
    builder.SetupFicKitArticle();
    builder.SetupFicKitTransportPaint();

    var app = builder.Build();

    // 历史数据校正：用户名为 admin 的账号固定为站长
    using (var scope = app.Services.CreateScope())
    {
        try
        {
            var count = scope.ServiceProvider.GetRequiredService<UserRepo>().EnforceAdminStationMaster();
            if (count > 0)
                Log.Information("已将 {Count} 个 admin 账号校正为站长等级", count);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "校正 admin 站长等级失败（数据库可能尚未初始化）");
        }
    }

    //词条访问设置文件所在的基础目录（与 Data 目录同级）
    FCloud3.Services.Etc.WikiAccessSettingService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.SiteAnnouncementService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.InviteCodeService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.GlobalLogoutService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.LoginRestrictionService.BaseDir = app.Environment.ContentRootPath;
    FCloud3.Services.Etc.SecurityActionLogService.BaseDir = app.Environment.ContentRootPath;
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

    app.UseAnomalyMonitoring();
    
    app.UseRequestLogging();

    app.UseAuthentication();
    app.UseMiddleware<GlobalLogoutMiddleware>();
    app.UseAuthorization();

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