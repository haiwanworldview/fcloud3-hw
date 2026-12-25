export interface ChatConversation {
    UserId: number
    UserName: string
    LastContent: string
    LastTime: string
    UnreadCount: number
    Pinned: boolean
    Muted: boolean
    Avatar: string
}

export interface ChatHistory {
    UserId: number
    UserName: string
    Avatar: string
    PeerType: number
    Items: ChatMessage[]
    HasMore: boolean
}

export interface ChatMessage {
    Id: number
    FromMe: boolean
    Content: string
    Time: string
    Read: boolean
    Attachment?: ChatAttachment | null
    Quote?: ChatQuote | null
    ForwardFrom?: string | null
}

export interface ChatAttachment {
    Type: number
    DisplayName: string
    ByteCount: number
    MimeType: string
}

export interface ChatQuote {
    Type: number
    TypeText: string
    TargetId: number
    Title: string
    Subtitle?: string
    Url?: string
    Src?: string
    Preview?: string
    Available: boolean
}

export const ChatAttachmentType = {
    None: 0,
    File: 1,
    Image: 2,
    Voice: 3
} as const

export const ChatQuoteType = {
    None: 0,
    File: 1,
    Material: 2,
    Wiki: 3,
    ChatMessage: 4,
    GroupMessage: 5
} as const
