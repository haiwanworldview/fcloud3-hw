export interface FicKitRecentWorkItem {
Id: number
Title: string
AuthorName: string | null
AuthorAvatar: string | null
Date: string
Type: 'article' | 'novel'
CoverImage: string | null
WordCount: number
}