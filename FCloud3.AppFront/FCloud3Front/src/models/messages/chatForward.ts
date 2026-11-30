export const ChatForwardSourceKind = {
    Private: 1,
    Group: 2
} as const

export const ChatForwardTargetKind = {
    Private: 1,
    Group: 2
} as const

export interface ChatForwardResult {
    TargetKind: number
    TargetId: number
    TargetName: string
    ForwardFrom: string
}
