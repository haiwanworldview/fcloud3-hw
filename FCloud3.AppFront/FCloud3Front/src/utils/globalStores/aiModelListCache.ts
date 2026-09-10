import { defineStore } from "pinia"
import { ref, watch } from "vue"

const storageKey = "aiModelListCache"
const threeHrsMs = 3 * 3600 * 1000
const sevenDaysMs = 7 * 24 * 3600 * 1000

export interface CachedModelList {
    models: string[]
    updatedAt: number
}

type CacheMap = Record<number, CachedModelList>

function readStored(): CacheMap {
    try {
        const raw = localStorage.getItem(storageKey)
        if (!raw) return {}
        const parsed = JSON.parse(raw) as CacheMap
        if (typeof parsed !== 'object' || parsed === null) return {}
        const now = Date.now()
        for (const [key, item] of Object.entries(parsed)) {
            if (!Array.isArray(item.models) || typeof item.updatedAt !== 'number') {
                return {}
            }
            // 超过 7 天未访问（以 updatedAt 为准）的实例条目直接从缓存中移除
            if (now - item.updatedAt > sevenDaysMs) {
                delete parsed[Number(key)]
            }
        }
        return parsed
    } catch {
        return {}
    }
}

export const useAiModelListCacheStore = defineStore('aiModelListCache', () => {
    const cache = ref<CacheMap>(readStored())
    // 启动时清理出的结果立即回写，避免过期条目残留在 localStorage 中
    localStorage.setItem(storageKey, JSON.stringify(cache.value))

    watch(cache, (v) => {
        localStorage.setItem(storageKey, JSON.stringify(v))
    }, { deep: true })

    function get(instanceId: number): CachedModelList | undefined {
        return cache.value[instanceId]
    }

    function set(instanceId: number, models: string[]) {
        cache.value[instanceId] = { models, updatedAt: Date.now() }
    }

    function isStale(instanceId: number, maxAgeMs: number = threeHrsMs): boolean {
        const c = cache.value[instanceId]
        return !c || Date.now() - c.updatedAt > maxAgeMs
    }

    return { get, set, isStale }
})
