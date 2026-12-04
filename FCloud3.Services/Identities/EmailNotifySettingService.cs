using FCloud3.Entities.Sys;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Sys;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 个人设置里的“邮箱订阅消息提醒”：开关与提醒时效（分钟）。
    /// </summary>
    public class EmailNotifySettingService(UserConfigRepo userConfigRepo, UserRepo userRepo,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public const int DefaultDelayMinutes = 30;
        public const int MinDelayMinutes = 1;
        public const int MaxDelayMinutes = 60;

        public class View
        {
            public bool Enabled { get; set; }
            public int DelayMinutes { get; set; }
            public string? Email { get; set; }
        }

        public View Get(int userId)
        {
            var user = userRepo.GetById(userId);
            int delay = userConfigRepo.GetNum(UserConfigType.EmailNotifyDelayMinutes, DefaultDelayMinutes);
            if (delay < MinDelayMinutes || delay > MaxDelayMinutes)
                delay = DefaultDelayMinutes;
            return new View
            {
                Enabled = userConfigRepo.GetNum(UserConfigType.EmailNotifyEnabled) == 1,
                DelayMinutes = delay,
                Email = string.IsNullOrWhiteSpace(user?.Email) ? null : user.Email
            };
        }

        public bool TrySet(bool enabled, int delayMinutes, out string? errmsg)
        {
            errmsg = null;
            if (delayMinutes < MinDelayMinutes || delayMinutes > MaxDelayMinutes)
            {
                errmsg = $"提醒时效需要在{MinDelayMinutes}到{MaxDelayMinutes}分钟之间";
                return false;
            }
            var user = userRepo.GetById(operatingUserIdProvider.Get());
            if (enabled && string.IsNullOrWhiteSpace(user?.Email))
            {
                errmsg = "请先绑定邮箱后再开启邮件提醒";
                return false;
            }
            bool wasEnabled = userConfigRepo.GetNum(UserConfigType.EmailNotifyEnabled) == 1;

            userConfigRepo.Set(UserConfigType.EmailNotifyEnabled, enabled ? 1 : 0);
            userConfigRepo.Set(UserConfigType.EmailNotifyDelayMinutes, delayMinutes);
            if (enabled && !wasEnabled)
            {
                //从关闭切到开启时，把“上次提醒时间”置为现在，
                //只对开启之后的新消息做提醒，不会把历史未读一次性发出去
                userConfigRepo.Set(UserConfigType.EmailNotifyLastSentAt, 0, DateTime.Now.ToString("o"));
            }
            return true;
        }
    }
}
