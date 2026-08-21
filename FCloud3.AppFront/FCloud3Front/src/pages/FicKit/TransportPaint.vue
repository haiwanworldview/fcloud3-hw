<script setup lang="ts">
import { computed, onMounted, onUnmounted } from 'vue';
import { useRouter } from 'vue-router';

// 页面来自 @fickit/transportpaint 包，由 copy:transportpaint 脚本复制到 public/transportpaint
const props = withDefaults(defineProps<{
    page?: 'designer' | 'my-designs' | 'admin' | 'roof-calibrator' | 'template-generator'
}>(), {
    page: 'designer'
})

const titles: Record<string, string> = {
    'designer': '涂装设计器',
    'my-designs': '我的设计',
    'admin': '管理后台',
    'roof-calibrator': '车顶校准器',
    'template-generator': '模板生成器'
}

const router = useRouter()
const pageUrl = computed(() => import.meta.env.BASE_URL + `transportpaint/${props.page}.html`)
const pageTitle = computed(() => `Transport Paint ${titles[props.page] ?? props.page}`)

function onMessage(event: MessageEvent) {
    // iframe 内页面请求宿主弹出登录
    if (event.data?.type === 'fickit:login') {
        router.push({ name: 'login', params: { backAfterSuccess: 'back' } })
    }
}
onMounted(() => window.addEventListener('message', onMessage))
onUnmounted(() => window.removeEventListener('message', onMessage))
</script>

<template>
<div class="transport-paint-frame">
    <iframe :src="pageUrl" :title="pageTitle"></iframe>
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
