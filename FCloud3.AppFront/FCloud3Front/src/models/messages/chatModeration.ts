export interface ChatModerationStatus {
    CanChat: boolean
    Muted: boolean
    MuteUntil: string
    ViolationCount: number
}

export const ChatReportMessageKind = {
    Private: 1,
    Group: 2
} as const

export const ChatReportStatus = {
    Pending: 0,
    Valid: 1,
    Invalid: 2,
    Duplicate: 3
} as const

export interface ChatReportItem {
    Id: number
    ReporterUserId: number
    ReporterName: string
    TargetUserId: number
    TargetName: string
    TargetType: number
    MessageKind: number
    MessageId: number
    GroupId: number
    GroupName: string
    Content: string
    Reason: string
    Status: number
    Created: string
    HandledAt: string
    PunishmentText: string
    ViolationCount: number
    TargetViolationCount: number
}

export interface ChatReportListResult {
    Items: ChatReportItem[]
    TotalCount: number
    PendingCount: number
}


export interface ChatDirectMuteResult {
    UserId: number
    Name: string
    MuteUntil: string
    Minutes: number
}
