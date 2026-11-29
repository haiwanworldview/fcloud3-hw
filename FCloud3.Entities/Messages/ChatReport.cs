using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    [Index(nameof(Status), nameof(Created))]
    [Index(nameof(TargetUserId), nameof(Status))]
    [Index(nameof(ReporterUserId), nameof(MessageKind), nameof(MessageId), IsUnique = true)]
    public class ChatReport : IDbModel
    {
        public int Id { get; set; }
        public int ReporterUserId { get; set; }
        public int TargetUserId { get; set; }
        public ChatReportMessageKind MessageKind { get; set; }
        public int MessageId { get; set; }
        /// <summary>私聊为0，组内群发为对应用户组Id</summary>
        public int GroupId { get; set; }
        [MaxLength(contentMaxLength)]
        public string? ContentSnapshot { get; set; }
        [MaxLength(reasonMaxLength)]
        public string? Reason { get; set; }
        public ChatReportStatus Status { get; set; }
        public int HandlerUserId { get; set; }
        public DateTime? HandledAt { get; set; }
        public int ViolationCount { get; set; }
        [MaxLength(punishmentMaxLength)]
        public string? PunishmentText { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        public const int contentMaxLength = 512;
        public const int reasonMaxLength = 500;
        public const int punishmentMaxLength = 80;
    }

    public enum ChatReportMessageKind : byte
    {
        Private = 1,
        Group = 2
    }

    public enum ChatReportStatus : byte
    {
        Pending = 0,
        Valid = 1,
        Invalid = 2,
        Duplicate = 3
    }

    [Index(nameof(UserId), IsUnique = true)]
    public class ChatRestriction : IDbModel
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        /// <summary>已核实的聊天违规次数</summary>
        public int ViolationCount { get; set; }
        /// <summary>禁言结束时间；转为游客后为null</summary>
        public DateTime? MuteUntil { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
}
