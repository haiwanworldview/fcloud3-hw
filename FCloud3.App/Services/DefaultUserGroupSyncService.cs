using FCloud3.Services.Identities;

namespace FCloud3.App.Services
{
    /// <summary>
    /// 周期性校正默认用户组「海岏团队」(id=0) 的成员名单，
    /// 使其与各用户的等级/注销状态保持一致：达标且未注销自动入组，其余自动离组。
    /// 单条事件（注册、升降级、申请通过、注销）已即时同步，本后台任务用于兜底全量核对。
    /// </summary>
    public class DefaultUserGroupSyncService(IServiceScopeFactory scopeFactory) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            //启动后先等待一个周期，避免与启动阶段 EnsureAndSyncAll 重复
            await Task.Delay(Interval, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<DefaultUserGroupService>();
                    service.SyncAll();
                }
                catch
                {
                    //后台校正失败不阻塞服务
                }
                await Task.Delay(Interval, stoppingToken);
            }
        }
    }
}
