export interface AiConversation {
    Id: number
    UserId: number
    AiInstanceConfigId: number
    Title: string | null
    CurrentWikiItemId: number
    ModelName: string | null
    MessageCount: number
    IsPinned: boolean
    IsArchived: boolean
    Created: string
    Updated: string
}

export interface AiMessage {
    Id: number
    ConversationId: number
    Role: AiMessageRole
    Content: string | null
    ToolCalls: string | null
    Order: number
    InputTokenCount: number
    OutputTokenCount: number
    ModelName: string | null
    Status: AiMessageStatus
    ErrorMessage: string | null
    Created: string
}

export enum AiMessageStatus {
    Pending = 0,
    Sent = 1,
    Received = 2,
    Failed = 3
}

export enum AiMessageRole {
    System = 0,
    User = 1,
    Assistant = 2,
    Tool = 3
}

export interface AiToolCallInfo {
    Name: string
    Arguments: string
    /** 工具调用发生时已生成文本的长度，用于按穿插顺序展示；旧数据无此字段 */
    TextOffset?: number | null
    /** 工具调用的 CallId，用于关联调用与执行结果 */
    CallId?: string | null
    /** 工具执行结果（字符串原样或复杂对象的 JSON）；调用未完成或旧数据时为 null */
    Result?: string | null
}

export interface AiChatChunk {
    Text: string
    ToolCalls: AiToolCallInfo[] | null
    Error: string | null
}
