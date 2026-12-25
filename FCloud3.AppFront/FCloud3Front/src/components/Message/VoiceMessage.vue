<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'

const props = defineProps<{
    /** 拉取语音附件 Blob 的方法（私聊/群聊分别注入） */
    fetchBlob: () => Promise<Blob | null>
    fromMe?: boolean
}>()

const audioEl = ref<HTMLAudioElement>()
const audioUrl = ref('')
const duration = ref(0)
const playing = ref(false)
const loading = ref(true)
const failed = ref(false)
const blobReady = ref(false)

let objectUrl = ''

function formatDuration(sec: number): string {
    if (!Number.isFinite(sec) || sec <= 0) return '0"'
    const s = Math.round(sec)
    if (s < 60) return `${s}"`
    return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`
}

function onLoadedMetadata() {
    duration.value = audioEl.value?.duration ?? 0
    loading.value = false
}

function onAudioError() {
    if (!blobReady.value) return
    failed.value = true
    loading.value = false
}

function onPlay() {
    playing.value = true
}

function onPause() {
    playing.value = false
}

async function toggle() {
    if (!audioEl.value || failed.value) return
    if (playing.value) {
        audioEl.value.pause()
    } else {
        try {
            await audioEl.value.play()
        } catch {
            failed.value = true
        }
    }
}

onMounted(async () => {
    const blob = await props.fetchBlob()
    if (!blob) {
        failed.value = true
        loading.value = false
        return
    }
    objectUrl = URL.createObjectURL(blob)
    audioUrl.value = objectUrl
    blobReady.value = true
})

onUnmounted(() => {
    if (objectUrl) URL.revokeObjectURL(objectUrl)
})
</script>

<template>
    <div class="voiceBubble" :class="{ fromMe }">
        <audio
            ref="audioEl"
            :src="audioUrl"
            preload="metadata"
            @loadedmetadata="onLoadedMetadata"
            @error="onAudioError"
            @play="onPlay"
            @pause="onPause"
            @ended="onPause"></audio>
        <button class="voicePlay" :class="{ active: playing }" title="播放语音" @click.stop="toggle">
            {{ playing ? '⏸' : '▶' }}
        </button>
        <div class="voiceMeta">
            <span v-if="failed" class="voiceErr">语音无法播放</span>
            <span v-else-if="loading">加载中...</span>
            <span v-else class="voiceDur">{{ formatDuration(duration) }}</span>
        </div>
    </div>
</template>

<style scoped lang="scss">
.voiceBubble {
    display: flex;
    align-items: center;
    gap: 8px;
    min-width: 120px;
    max-width: 200px;
    padding: 8px 10px;
}
.voicePlay {
    width: 30px;
    height: 30px;
    border: none;
    border-radius: 50%;
    background: #2563eb;
    color: white;
    cursor: pointer;
    font-size: 12px;
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    &:hover {
        background: #1d4fc4;
    }
    &.active {
        background: #1d4fc4;
    }
}
.voiceMeta {
    flex: 1;
    font-size: 13px;
    color: #334155;
    .voiceDur {
        font-variant-numeric: tabular-nums;
    }
    .voiceErr {
        color: #b91c1c;
    }
}
</style>
