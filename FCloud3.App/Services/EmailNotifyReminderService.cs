using FCloud3.Services.Identities;

namespace FCloud3.App.Services
{
    /// <summary>定时扫描未读消息，按用户设置发送邮箱提醒（默认每分钟检查一次）</summary>
    public class EmailNotifyReminderService(IServiceScopeFactory scopeFactory, ILogger<EmailNotifyReminderService> logger)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            //等站点完成启动后再开始扫描
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<EmailNotifySweepService>();
                    await service.SweepAsync();
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "邮箱未读提醒扫描失败");
                }
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
            }
        }
    }
}
