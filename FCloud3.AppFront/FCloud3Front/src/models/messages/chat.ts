export interface ChatConversation {
    UserId: number
    UserName: string
    LastContent: string
    LastTime: string
    UnreadCount: number
}

export interface ChatHistory {
    UserId: number
    UserName: string
    Items: ChatMessage[]
    HasMore: boolean
}

export interface ChatMessage {
    Id: number
    FromMe: boolean
    Content: string
    Time: string
    Read: boolean
}
