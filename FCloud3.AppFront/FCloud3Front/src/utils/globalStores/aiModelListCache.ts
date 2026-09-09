import { defineStore } from "pinia"
import { ref, watch } from "vue"

const storageKey = "aiModelListCache"
const oneDayMs = 24 * 3600 * 1000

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
        for (const item of Object.values(parsed)) {
            if (!Array.isArray(item.models) || typeof item.updatedAt !== 'number') {
                return {}
            }
        }
        return parsed
    } catch {
        return {}
    }
}

export const useAiModelListCacheStore = defineStore('aiModelListCache', () => {
    const cache = ref<CacheMap>(readStored())

    watch(cache, (v) => {
        localStorage.setItem(storageKey, JSON.stringify(v))
    }, { deep: true })

    function get(instanceId: number): CachedModelList | undefined {
        return cache.value[instanceId]
    }

    function set(instanceId: number, models: string[]) {
        cache.value[instanceId] = { models, updatedAt: Date.now() }
    }

    function isStale(instanceId: number, maxAgeMs: number = oneDayMs): boolean {
        const c = cache.value[instanceId]
        return !c || Date.now() - c.updatedAt > maxAgeMs
    }

    return { get, set, isStale }
})
