export interface NotifViewResult{
    Items:NotifViewItem[],
    TotalCount:number
}

export interface NotifViewItem{
    Id: number
    Read: boolean
    Time: string
    Type: NotifType
    SId: number
    SName: string
    P1: number
    P1T: string
    P2: number
    P2T: string
    CanAnswer: boolean
}

export enum NotifType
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

export interface NotificationGetRequest
{
    Skip: number
}