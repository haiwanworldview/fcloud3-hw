<script setup lang="ts">
import { injectHttp } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useMainDivDisplayStore } from '@/utils/globalStores/mainDivDisplay';
import { HomeView, useArticleApiStore } from '@fickit/article';
import { storeToRefs } from 'pinia';
import { onMounted, onUnmounted, useTemplateRef } from 'vue';
import MemberOnlyGate from '@/components/Identities/MemberOnlyGate.vue';

const { iden } = storeToRefs(useIdentityInfoStore())
const http = injectHttp()
useArticleApiStore().setRequestInitProvider(()=>{
    return {
        headers: {Authorization: `Bearer ${http.jwtToken}`}
    }
})

const articleOuter = useTemplateRef('articleOuter')

const { restrictContentMaxWidth } = storeToRefs(useMainDivDisplayStore())
onMounted(()=>{
    restrictContentMaxWidth.value = false
})
onUnmounted(()=>{
    restrictContentMaxWidth.value = true
})

// 文库首页头部文案。插件 @fickit/article 的 HeroSection 只在 title 上开放了 prop，
// 副标题与描述是编译进包里的固定字符串（含上游示例站名「平浪风云」），
// 所以这里自渲染头部，并用下方的 CSS 隐藏插件自带的那一个。
const heroTitle = '海岏・文库'
const heroSubtitle = '碎语落纸，人间闲事皆可栖'
const heroDesc = '这是海岏文库，同时也欢迎爱好文学的朋友们在此上传作品'
</script>

<template>
<MemberOnlyGate title="海岏文库" description="海岏文库仅对会员及以上用户开放。">
    <div class="fickit-article" ref="articleOuter">
        <header class="fickitHero">
            <h1>{{ heroTitle }}</h1>
            <div class="heroDivider"></div>
            <p class="heroSubtitle">{{ heroSubtitle }}</p>
            <p class="heroDesc">{{ heroDesc }}</p>
        </header>
        <HomeView :user-id="iden.Id" :user-level="iden.Type" :scroll-container="articleOuter || undefined"></HomeView>
    </div>
</MemberOnlyGate>
</template>

<style scoped lang="scss">
@use '../../styles/globalValues';

.fickit-article{
    box-sizing: border-box;
    max-width: 100vw;
    padding: 30px 30px;
    margin: 0px auto;
    height: globalValues.$body-height;
    overflow-y: auto;
}
@media screen and (min-width: 1300px) {
    .fickit-article{
        padding: 30px 200px;
    }
}
:deep(h1){
    border: none;
    padding: unset;
}

.fickitHero{
    text-align: center;
    padding: 40px 0 30px;
    animation: heroFadeIn 0.6s ease;

    h1{
        font-size: 56px;
        font-weight: 700;
        color: #1f2937;
        margin: 0;
        letter-spacing: 2px;
    }
    .heroDivider{
        width: 60px;
        height: 2px;
        background: #d1c4b0;
        margin: 22px auto;
    }
    .heroSubtitle{
        font-size: 18px;
        color: #374151;
        margin: 0 0 14px;
        letter-spacing: 1px;
    }
    .heroDesc{
        font-size: 14px;
        color: #8a8f98;
        margin: 0;
    }
}
@keyframes heroFadeIn{
    from{opacity: 0; transform: translateY(8px);}
    to{opacity: 1; transform: none;}
}

/* 隐藏插件自带的 HeroSection（只有它使用 header 标签），保留我们自己的 .fickitHero */
:deep(header:not(.fickitHero)){
    display: none;
}
</style>
