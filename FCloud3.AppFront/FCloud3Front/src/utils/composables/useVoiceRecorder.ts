import { onUnmounted, ref } from 'vue'

/** 单条语音最长秒数，超出自动停止 */
export const VoiceMaxSeconds = 60

const preferredMimeTypes = [
    'audio/webm;codecs=opus',
    'audio/webm',
    'audio/mp4',
    'audio/ogg;codecs=opus'
]

function pickSupportedMimeType(): string {
    if (typeof MediaRecorder === 'undefined') return ''
    for (const candidate of preferredMimeTypes) {
        try {
            if (MediaRecorder.isTypeSupported(candidate)) return candidate
        } catch {
            // 忽略不支持的类型
        }
    }
    return ''
}

function extensionOf(mimeType: string): string {
    if (mimeType.includes('webm')) return '.webm'
    if (mimeType.includes('ogg')) return '.ogg'
    if (mimeType.includes('mp4') || mimeType.includes('aac')) return '.m4a'
    return '.webm'
}

export function useVoiceRecorder() {
    const recording = ref(false)
    const seconds = ref(0)
    const error = ref('')
    const notSupported =
        typeof navigator === 'undefined'
        || !navigator.mediaDevices?.getUserMedia
        || typeof MediaRecorder === 'undefined'

    let recorder: MediaRecorder | null = null
    let stream: MediaStream | null = null
    let chunks: Blob[] = []
    let timer: number | undefined
    let stopResolve: ((blob: Blob | null) => void) | null = null
    let finalBlob: Blob | null = null
    const mimeType = pickSupportedMimeType()

    function clearTimer() {
        if (timer !== undefined) {
            window.clearInterval(timer)
            timer = undefined
        }
    }

    /** 录音时长展示文本：不足一分钟显示 `N"`，超过则 `mm:ss` */
    function secondsText(): string {
        const s = seconds.value
        if (s < 60) return `${s}"`
        return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`
    }

    function releaseStream() {
        stream?.getTracks().forEach(t => t.stop())
        stream = null
    }

    function start() {
        if (recording.value) return
        error.value = ''
        if (notSupported) {
            error.value = '当前浏览器不支持语音录制'
            return
        }
        navigator.mediaDevices.getUserMedia({ audio: true }).then(s => {
            stream = s
            const options: MediaRecorderOptions = mimeType ? { mimeType } : {}
            try {
                recorder = new MediaRecorder(stream, options)
            } catch (e) {
                error.value = '麦克风初始化失败'
                releaseStream()
                return
            }
            chunks = []
            finalBlob = null
            recorder.ondataavailable = (ev: BlobEvent) => {
                if (ev.data && ev.data.size > 0) chunks.push(ev.data)
            }
            recorder.onstop = () => {
                finalBlob = chunks.length > 0
                    ? new Blob(chunks, { type: mimeType || 'audio/webm' })
                    : null
                recording.value = false
                clearTimer()
                releaseStream()
                stopResolve?.(finalBlob)
                stopResolve = null
            }
            try {
                recorder.start(200)
            } catch {
                error.value = '麦克风启动失败，请检查浏览器权限后重试'
                releaseStream()
                return
            }
            recording.value = true
            seconds.value = 0
            timer = window.setInterval(() => {
                seconds.value += 1
                if (seconds.value >= VoiceMaxSeconds) void stop()
            }, 1000)
        }).catch(() => {
            error.value = '无法访问麦克风，请检查浏览器权限后重试'
        })
    }

    /** 停止录制并返回录音 Blob（可能为空） */
    function stop(): Promise<Blob | null> {
        return new Promise(resolve => {
            if (!recorder || recorder.state === 'inactive') {
                resolve(finalBlob)
                return
            }
            stopResolve = resolve
            try {
                recorder.stop()
            } catch {
                resolve(null)
            }
        })
    }

    /** 丢弃当前录音，不生成文件 */
    function cancel() {
        if (!recorder || recorder.state === 'inactive') {
            releaseStream()
        } else {
            chunks = []
            recorder.onstop = () => {
                releaseStream()
            }
            try {
                recorder.stop()
            } catch {
                releaseStream()
            }
        }
        recording.value = false
        clearTimer()
        error.value = ''
    }

    /** 把录音 Blob 包装成可上传的 File */
    function buildFile(blob: Blob): File {
        const ext = extensionOf(mimeType)
        const name = `voice-${Date.now()}${ext}`
        return new File([blob], name, { type: mimeType || 'audio/webm' })
    }

    onUnmounted(() => {
        cancel()
        clearTimer()
    })

    return {
        recording,
        seconds,
        error,
        notSupported,
        start,
        stop,
        cancel,
        buildFile,
        secondsText
    }
}
