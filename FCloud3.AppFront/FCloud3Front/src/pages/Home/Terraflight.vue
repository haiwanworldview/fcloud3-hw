<script setup lang="ts">
import { computed, onMounted, onUnmounted } from 'vue';
import { useRoute } from 'vue-router';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import MemberOnlyGate from '@/components/Identities/MemberOnlyGate.vue';

const route = useRoute()

function defaultView(){
    const coarse = window.matchMedia?.('(pointer: coarse)').matches ?? false
    const touch = 'ontouchstart' in window || (navigator.maxTouchPoints || 0) > 0
    const narrow = window.innerWidth < 760
    return (coarse || (touch && narrow)) ? 'mobile' : 'desktop'
}

// 支持 /Terraflight?view=desktop|mobile|test 手动指定版本
const view = computed(()=>{
    const query = route.query.view
    if(query === 'desktop' || query === 'mobile' || query === 'test')
        return query
    return defaultView()
})
const pageUrl = computed(()=>{
    const folder = view.value === 'test' ? 'test' : view.value
    return `${import.meta.env.BASE_URL}terraflight/${folder}/index.html`
})
const pageTitle = computed(()=>{
    if(view.value === 'test') return 'TERRAFLIGHT 测试沙盒'
    return view.value === 'mobile' ? 'TERRAFLIGHT 触屏飞行' : 'TERRAFLIGHT 地形飞行'
})

onMounted(()=>{
    setTitleTo('地形飞行')
})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
<MemberOnlyGate title="地形飞行" description="地形飞行模拟器仅对会员及以上用户开放。">
    <div class="terraflight-frame">
        <iframe :src="pageUrl" :title="pageTitle"></iframe>
    </div>
</MemberOnlyGate>
</template>

<style scoped lang="scss">
@use '../../styles/globalValues';

.terraflight-frame{
    position: fixed;
    top: globalValues.$topbar-height;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 31;
    background: #08131d;
}
iframe{
    display: block;
    width: 100%;
    height: 100%;
    border: 0;
}
</style>
