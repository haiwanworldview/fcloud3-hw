using FCloud3.Entities.Sys;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Sys;
using Microsoft.Extensions.Logging;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 邮箱订阅未读消息提醒的扫描：找出“已超过用户设置时效仍未读”的消息，
    /// 给绑定邮箱发一封汇总提醒邮件。由后台任务定时调用。
    /// </summary>
    public class EmailNotifySweepService(
        UserConfigRepo userConfigRepo,
        UserRepo userRepo,
        Messages.UnreadDigestService unreadDigestService,
        EmailSenderService emailSender,
        ILogger<EmailNotifySweepService> logger)
    {
        public const int MaxItemsInMail = 20;

        public async Task SweepAsync()
        {
            if (!emailSender.IsConfigured())
            {
                logger.LogDebug("未读提醒扫描跳过：邮件服务未启用");
                return;
            }
            var enabledUsers = userConfigRepo.GetForAllUsers(UserConfigType.EmailNotifyEnabled);
            if (enabledUsers.Count == 0)
                return;
            logger.LogDebug("未读提醒扫描：启用提醒的用户 {count} 人", enabledUsers.Count);
            var delays = userConfigRepo.GetForAllUsers(UserConfigType.EmailNotifyDelayMinutes);
            var lastSents = userConfigRepo.GetForAllUsers(UserConfigType.EmailNotifyLastSentAt);
            var now = DateTime.Now;

            foreach (var (userId, config) in enabledUsers)
            {
                if (config.Num != 1)
                    continue;
                var user = userRepo.GetById(userId);
                if (user is null || string.IsNullOrWhiteSpace(user.Email))
                    continue;

                int delay = delays.TryGetValue(userId, out var d) ? d.Num : 0;
                if (delay <= 0)
                    delay = EmailNotifySettingService.DefaultDelayMinutes;
                delay = Math.Clamp(delay, EmailNotifySettingService.MinDelayMinutes,
                    EmailNotifySettingService.MaxDelayMinutes);

                //未读区间：上次提醒之后 ~ 现在减去时效
                DateTime since = now;
                if (lastSents.TryGetValue(userId, out var last)
                    && !string.IsNullOrWhiteSpace(last.Str))
                {
                    if (DateTime.TryParse(last.Str, out var parsed))
                        since = parsed;
                    else
                        since = now.AddHours(-24);
                }
                var cutoff = now.AddMinutes(-delay);
                if (since >= cutoff)
                {
                    logger.LogDebug("未读提醒跳过：用户{userId} 距上次提醒不足 {delay} 分钟", userId, delay);
                    continue;
                }

                var digest = unreadDigestService.Collect(userId, since, cutoff, MaxItemsInMail);
                if (digest.Total <= 0)
                {
                    logger.LogDebug("未读提醒跳过：用户{userId} 没有超过时效的未读消息", userId);
                    continue;
                }

                var ok = await emailSender.SendUnreadReminderAsync(
                    user.Email!, user.Name ?? "成员", digest.Lines, digest.Total);
                if (ok)
                {
                    //发送成功才推进“上次提醒时间”，失败时下轮重试
                    userConfigRepo.SetForUser(userId, UserConfigType.EmailNotifyLastSentAt,
                        0, now.ToString("o"));
                    logger.LogInformation("未读提醒已发送：用户{userId} 共 {total} 条", userId, digest.Total);
                }
                else
                    logger.LogWarning("未读提醒发送失败：用户{userId}，将下轮重试", userId);
            }
        }
    }
}
