import { ChatQuote, ChatAttachmentType } from './chat'
export { ChatAttachmentType }

export interface GroupChatGroupItem {
    GroupId: number
    Name: string
    Avatar?: string | null
    MemberCount: number
    LastMessage: string
    LastTime: string
    UnreadCount: number
    MentionCount: number
    Pinned: boolean
    Muted: boolean
    LastSenderName: string
    LastFromMe: boolean
}

export interface GroupChatHistory {
    GroupId: number
    GroupName: string
    GroupAvatar?: string | null
    OwnerId: number
    Members: GroupChatMember[]
    Items: GroupChatMessage[]
    HasMore: boolean
    UnreadCount: number
    UnreadImageCount: number
    UnreadFileCount: number
    UnreadMentionCount: number
    FirstUnreadMessageId: number
}

export interface GroupChatMember {
    Id: number
    Name: string
    Avatar: string
    Type: number
    IsOwner: boolean
}

export interface GroupChatMessage {
    Id: number
    SenderId: number
    SenderName: string
    SenderAvatar: string
    SenderType: number
    Content: string
    Time: string
    Mentions: GroupChatMention[]
    FromMe: boolean
    Attachment?: GroupChatAttachment | null
    Quote?: ChatQuote | null
    ForwardFrom?: string | null
    Reactions?: GroupChatReaction[]
}

export interface GroupChatReaction {
    EmojiKey: string
    Count: number
    ReactedByMe: boolean
}

export interface GroupChatReactor {
    UserId: number
    Name: string
    Avatar: string
}

export interface GroupChatOnlineMember {
    UserId: number
    Name: string
    Avatar: string
}

export interface GroupChatOnlineResult {
    Count: number
    Members: GroupChatOnlineMember[]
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
