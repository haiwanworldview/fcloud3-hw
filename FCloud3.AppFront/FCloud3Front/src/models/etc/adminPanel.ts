export interface SiteAnnouncementData{
    Id:number
    StartDate:string
    EndDate:string
    Content:string
    Link:string
    CreatedBy:number
    Created:string
}

export interface AdminQueryLinkTarget{
    /** user / group / wiki / material / file */
    Kind:string
    Id:number
}

export interface AdminQuerySearchItem{
    /** user / group / wiki / material / file */
    Kind:string
    Id:number
    Name:string
    Extra:string
}

export interface AdminUserDetail{
    Id:number
    Name:string
    RawName:string
    Type:number
    Level:string
    Email:string
    LastOperation:string
    LastOperationTime:string
    LastWork:string
    LastWorkTime:string
    LastComment:string
    LastCommentTime:string
    Groups:string
    Deleted:boolean
}

export interface AdminGroupDetail{
    Id:number
    Name:string
    Owner:string
    MemberCount:number
    Created:string
    LastOperation:string
    LastOperationTime:string
    Deleted:boolean
}

export interface AdminWikiDetail{
    Id:number
    Title:string
    UrlPathName:string
    Creator:string
    Created:string
    Owner:string
    Updater:string
    LastActive:string
    ReportCount:number
    Status:string
    Hidden:boolean
    Sealed:boolean
    Deleted:boolean
}

export interface AdminMaterialDetail{
    Id:number
    Name:string
    Desc:string
    Src:string
    StorePathName:string
    Creator:string
    Created:string
    Updated:string
    Status:string
    Hidden:boolean
    Deleted:boolean
}

export interface AdminFileDetail{
    Id:number
    Name:string
    Src:string
    StorePathName:string
    Creator:string
    Created:string
    Updated:string
    Status:string
    Hidden:boolean
    Deleted:boolean
}

export enum AdminQueryType{
    User = 'user',
    Group = 'group',
    Wiki = 'wiki',
    Material = 'material',
    File = 'file'
}

export interface IssueItem{
    Category:string
    CategoryText:string
    Id:number
    WikiId:number
    RecordId:number
    Title:string
    Content:string
    Detail:string
    User:string
    HiddenBy:string
    HiddenById:number
    Status:string
    LastOperationTime:string
    UrlPathName:string
}

export interface LoginRestrictionItem{
    UserId:number
    UserName:string
    RestrictedBy:number
    RestrictedByName:string
    RestrictedAt:string
    Active:boolean
}


export interface DailyLogItem{
    Time:string
    UserId:number
    UserName:string
    Category:string
    CategoryText:string
    Action:string
    Target:string
    Detail:string
}


export interface HumanVerificationFailureItem {
    Id: number
    Ip: string
    Location: string
    Operation: string
    UserState: string
    Time: string
    Method: string
}

export interface HumanVerificationIdentityFlags {
    SuperAdmin: boolean
    Admin: boolean
    Member: boolean
    Guest: boolean
    Anonymous: boolean
}

export interface HumanVerificationTypeFlags {
    Slider: boolean
    Icons: boolean
    Char: boolean
}

export interface HumanVerificationOperationFlags {
    Login: boolean
    Register: boolean
    ResetPassword: boolean
    SendCode: boolean
    HighRisk: boolean
    ViewWiki: boolean
    EditWiki: boolean
    ApplyJoinGroup: boolean
    ApplyPromote: boolean
}

export interface HumanVerificationPreset {
    Name: string
    Identities: HumanVerificationIdentityFlags
    Types: HumanVerificationTypeFlags
    Operations: HumanVerificationOperationFlags
}

export interface HumanVerificationOverride {
    TargetKind: 'user' | 'level'
    TargetId: number
    Types: HumanVerificationTypeFlags
    IntervalMinutes: number
}

export interface HumanVerificationSettingData {
    Enabled: boolean
    Identities: HumanVerificationIdentityFlags
    Types: HumanVerificationTypeFlags
    Operations: HumanVerificationOperationFlags
    Presets: HumanVerificationPreset[]
    Overrides: HumanVerificationOverride[]
    Updated: string
    UpdatedBy: number
    UpdatedByName: string
}

export interface InviteCodeItem {
    Id: number
    Code: string
    ExpireDate: string | null
    Created: string
    Active: boolean
}

export interface EmailSettingsData {
    Enabled: boolean
    SmtpHost: string
    SmtpPort: number
    EnableSsl: boolean
    UserName: string
    FromAddress: string
    FromDisplayName: string
    PasswordSet: boolean
    Source: string
    Updated: string
    UpdatedBy: number
    UpdatedByName: string
}

export interface AdminChatAttachment{
    Type:number
    TypeText:string
    Name:string
    ByteCount:number
    MimeType:string
}

export interface AdminChatQuote{
    Type:number
    TypeText:string
    TargetId:number
}

export interface AdminChatLogItem{
    Id:number
    SenderId:number
    SenderName:string
    TargetId:number
    TargetName:string
    Content:string
    Time:string
    Read:boolean|null
    Attachment:AdminChatAttachment|null
    Quote:AdminChatQuote|null
    Mentions:string[]
}

export interface AdminChatLogResult{
    Mode:string
    Title:string
    TotalCount:number
    HasMore:boolean
    Items:AdminChatLogItem[]
}

export interface AdminStatusDeploy{
    Branch:string
    Commit:string
    CommitTime:string
    ServerStartTime:string
}

export interface AdminStatusTotals{
    RequestCount:number
    ReqBytes:number
    RespBytes:number
    TotalBytes:number
    PathCount:number
}

export interface AdminStatusTrendPoint{
    Time:string
    Count:number
    Bytes:number
}

export interface AdminStatusPathRank{
    Path:string
    Count:number
    Bytes:number
    AvgMs:number
}

export interface AdminStatusCode{
    Code:number
    Count:number
    Bytes:number
}

export interface AdminStatusData{
    Deploy:AdminStatusDeploy
    Totals:AdminStatusTotals
    Trend:AdminStatusTrendPoint[]
    TopPaths:AdminStatusPathRank[]
    StatusCodes:AdminStatusCode[]
}

export interface AdminStatusMomentTotals{
    RequestCount:number
    ReqBytes:number
    RespBytes:number
    TotalBytes:number
    PathCount:number
    AvgMs:number
}

export interface AdminStatusMomentItem{
    Time:string
    Method:string
    Path:string
    StatusCode:number
    ElapsedMs:number
    RespBytes:number
}

export interface AdminStatusMomentData{
    Moment:string
    WindowStart:string
    WindowEnd:string
    WindowSeconds:number
    Totals:AdminStatusMomentTotals
    StatusCodes:AdminStatusCode[]
    TopPaths:AdminStatusPathRank[]
    Items:AdminStatusMomentItem[]
}
