using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Sys
{
    [Index(nameof(CreatorUserId), nameof(On), nameof(Type))]
    public class UserConfig : IDbModel
    {
        public int Id { get; set; }
        public UserConfigOn On { get; set; }
        public UserConfigType Type { get; set; }
        public string? ValueStr0 { get; set; }
        public int ValueNum0 { get; set; }
        public int ValueNum1 { get; set; }
        public int ValueNum2 { get; set; }
        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
    public enum UserConfigOn:byte
    {
        User = 11
    }
    public enum UserConfigType:byte
    {
        WikiStyle = 11,
        WikiCCLicense = 12,
        PinnedChats = 13,
        PinnedGroupChats = 14,
        /// <summary>邮箱订阅未读消息提醒开关，ValueNum0: 1开 0关</summary>
        EmailNotifyEnabled = 15,
        /// <summary>邮箱提醒时效（新消息未读多少分钟后提醒），ValueNum0: 分钟</summary>
        EmailNotifyDelayMinutes = 16,
        /// <summary>上次发送未读提醒邮件的时间，ValueStr0: ISO 时间</summary>
        EmailNotifyLastSentAt = 17,
        /// <summary>设为免打扰的私聊对象，ValueStr0: int 列表</summary>
        MutedChats = 18,
        /// <summary>设为免打扰的用户组群聊，ValueStr0: int 列表</summary>
        MutedGroupChats = 19
    }
}