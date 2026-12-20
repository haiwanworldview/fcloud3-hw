using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    [Index(nameof(Receiver), nameof(Read))]
    [Index(nameof(Sender))]
    public class Notification : IDbModel
    {
        public int Id { get; set; }
        public int Sender { get; set; }
        public int Receiver { get; set; }
        public NotifType Type { get; set; }
        public int Param1 { get; set; }
        public int Param2 { get; set; }
        public bool Read { get; set; }
        /// <summary>
        /// 静默通知：用于给免打扰的群聊累计未读数，但不进入通知中心、不参与各处的红点提示
        /// </summary>
        public bool Silent { get; set; }
        
        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }

    public enum NotifType
    {
        None = 0,
        CommentWiki = 10,
        CommentWikiReply = 11,
        CommentMention = 12,
        UserGroupInvite = 20,
        GroupJoinRequest = 21,
        MemberApply = 22,
        GroupJoinResult = 23,
        MemberApplyResult = 24,
        WikiReport = 30,
        WikiReminder = 31,
        ViolationReview = 32,
        ViolationResult = 33,
        CommentReport = 34,
        HighRiskAction = 40,
        PasswordReset = 41,
        GroupMention = 50,
        PrivateChat = 51,
        GroupChat = 52,
        ChatReport = 53,
        ChatReportResult = 54,
        ChatPunishment = 55,
        ChatUnmute = 56,
        RecentActivityRequest = 60,
        RecentActivityResult = 61
    }
}
