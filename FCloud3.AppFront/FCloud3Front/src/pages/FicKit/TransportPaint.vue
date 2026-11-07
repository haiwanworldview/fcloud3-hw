<script setup lang="ts">
import { computed, onMounted, onUnmounted, useTemplateRef } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { injectHttp } from '@/provides';

// 页面来自 @fickit/transportpaint 包，由 copy:transportpaint 脚本复制到 public/transportpaint
const props = withDefaults(defineProps<{
        page?: 'designer' | 'my-designs' | 'admin' | 'roof-calibrator' | 'template-generator'
}>(), {
        page: 'designer'
})
type TpPage = NonNullable<typeof props.page>

const titles: Record<string, string> = {
        'designer': '涂装设计器',
            'my-designs': '我的设计',
                'admin': '管理后台',
                    'roof-calibrator': '车顶校准器',
                        'template-generator': '模板生成器'
}

// tp 页面名 → 宿主路由名
const routeNames: Record<TpPage, string> = {
        'designer': 'fickit-transportpaint',
            'my-designs': 'fickit-transportpaint-mydesigns',
                'admin': 'fickit-transportpaint-admin',
                    'roof-calibrator': 'fickit-transportpaint-roofcalibrator',
                        'template-generator': 'fickit-transportpaint-templategenerator'
}

const router = useRouter()
const route = useRoute()
const http = injectHttp()
// iframe 地址带上宿主路由的 query（如 ?local=3 / ?design=5），供页面自身读取
const pageUrl = computed(() => {
        const q = new URLSearchParams()
            for (const [k, v] of Object.entries(route.query)) {
                        if (typeof v === 'string') q.set(k, v)
            }
                const qs = q.toString()
                    return import.meta.env.BASE_URL + `transportpaint/${props.page}.html` + (qs ? `?${qs}` : '')
})
const pageTitle = computed(() => `Transport Paint ${titles[props.page] ?? props.page}`)

const iframeEl = useTemplateRef('tpIframe')

// 下发给 iframe 的身份请求头（与 Currency/Article 的 setRequestInitProvider 一致）；未登录时为空对象
function authHeaders() {
        return http.jwtToken ? { Authorization: `Bearer ${http.jwtToken}` } : {}
}
function pushAuth(target: Window, origin: string) {
        target.postMessage({ type: 'fickit:auth', headers: authHeaders() }, origin)
}

// iframe 内页面请求跳转其他 tp 页面：用宿主路由拼出完整 URL 新开标签页，保证新页面仍在宿主内（鉴权链路完整）
function openTpPage(page: string, query: string) {
        const name = routeNames[page as TpPage]
            if (!name) return
                const q: Record<string, string> = {}
                    new URLSearchParams(query || '').forEach((v, k) => { q[k] = v })
                        const url = router.resolve({ name, query: q }).href
                            window.open(url, '_blank')
}

function onMessage(event: MessageEvent) {
        // 只接受本页面 iframe 发来的消息
            if (event.origin !== window.location.origin) return
                if (event.source !== iframeEl.value?.contentWindow) return
                    // iframe 内页面请求宿主弹出登录
                        if (event.data?.type === 'fickit:login') {
                                    router.push({ name: 'login', params: { backAfterSuccess: 'back' } })
                        }
                            // iframe 内页面索要身份请求头（其 fetch 包装器会挂起 API 请求等待回复）
                                if (event.data?.type === 'fickit:auth-request') {
                                            pushAuth(event.source as Window, event.origin)
                                }
                                    // iframe 内页面请求跳转到其他 tp 页面（新开标签页）
                                        if (event.data?.type === 'fickit:nav') {
                                                    openTpPage(event.data.page, event.data.query)
                                        }
}
onMounted(() => window.addEventListener('message', onMessage))
onUnmounted(() => window.removeEventListener('message', onMessage))

// iframe 加载完成后主动推一次身份，作为 auth-request 的保险
function onIframeLoad() {
        const w = iframeEl.value?.contentWindow
            if (w) pushAuth(w, window.location.origin)
}
</script>

<template>
<div class="transport-paint-frame">
    <iframe ref="tpIframe" :src="pageUrl" :title="pageTitle" @load="onIframeLoad"></iframe>
    </div>
    </template>

    <style scoped lang="scss">
    @use '../../styles/globalValues';

    .transport-paint-frame{
            position: fixed;
                top: globalValues.$topbar-height;
                    left: 0;
                        right: 0;
                            bottom: 0;
                                z-index: 1;
    }
    iframe{
            display: block;
                width: 100%;
                    height: 100%;
                        border: 0;
    }
    </style>