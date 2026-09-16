import { defineStore } from "pinia"

const storageKey = "aiChatDrafts"
const ttlMs = 48 * 60 * 60 * 1000

interface DraftEntry {
    content: string
    updatedAt: number
}

type DraftMap = Record<string, DraftEntry>

function isDraftEntry(value: unknown): value is DraftEntry {
    return typeof value === "object" && value !== null
        && "content" in value && typeof value.content === "string"
        && "updatedAt" in value && typeof value.updatedAt === "number"
}

// 读取全部草稿，并顺带剔除已过期的条目
function readAll(): DraftMap {
    const raw = localStorage.getItem(storageKey)
    if (!raw) return {}
    let parsed: unknown
    try {
        parsed = JSON.parse(raw)
    } catch {
        return {}
    }
    if (typeof parsed !== "object" || parsed === null) return {}
    const result: DraftMap = {}
    const now = Date.now()
    for (const [key, value] of Object.entries(parsed)) {
        if (isDraftEntry(value) && now - value.updatedAt < ttlMs) {
            result[key] = value
        }
    }
    return result
}

function writeAll(map: DraftMap) {
    if (Object.keys(map).length === 0) {
        localStorage.removeItem(storageKey)
    } else {
        localStorage.setItem(storageKey, JSON.stringify(map))
    }
}

export const useAiChatDraftStore = defineStore('aiChatDraft', () => {
    function getDraft(conversationId: number): string {
        const all = readAll()
        return all[conversationId.toString()]?.content ?? ""
    }

    // content 为空时移除该对话的草稿
    function setDraft(conversationId: number, content: string) {
        const all = readAll()
        const key = conversationId.toString()
        if (content) {
            all[key] = { content, updatedAt: Date.now() }
        } else {
            delete all[key]
        }
        writeAll(all)
    }

    return { getDraft, setDraft }
})
