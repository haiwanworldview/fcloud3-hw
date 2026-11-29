import { ChatQuote } from './chat'

export interface GroupChatGroupItem {
    GroupId: number
    Name: string
    MemberCount: number
    LastMessage: string
    LastTime: string
}

export interface GroupChatHistory {
    GroupId: number
    GroupName: string
    OwnerId: number
    Members: GroupChatMember[]
    Items: GroupChatMessage[]
    HasMore: boolean
}

export interface GroupChatMember {
    Id: number
    Name: string
    Avatar: string
    IsOwner: boolean
}

export interface GroupChatMessage {
    Id: number
    SenderId: number
    SenderName: string
    SenderAvatar: string
    Content: string
    Time: string
    Mentions: GroupChatMention[]
    FromMe: boolean
    Attachment?: GroupChatAttachment | null
    Quote?: ChatQuote | null
}

export interface GroupChatAttachment {
    Type: number
    DisplayName: string
    ByteCount: number
    MimeType: string
}

export interface GroupChatMention {
    UserId: number
    Name: string
}
