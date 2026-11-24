using FCloud3.Services.Wiki;

namespace FCloud3.App.Services
{
    /// <summary>定时检查词条违规是否超时，超时自动隐藏词条</summary>
    public class WikiViolationAutoHideService(IServiceScopeFactory scopeFactory) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<WikiViolationService>();
                    service.ScanForEdits();
                    service.AutoHideOverdue();
                }
                catch
                {
                    //后台检查失败不阻塞服务
                }
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}
