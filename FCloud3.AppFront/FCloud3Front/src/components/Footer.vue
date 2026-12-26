<script setup lang="ts">
import { FooterLinks, parseFooterLinks } from '@/models/etc/footerLinks';
import { guideInfo } from '@/utils/guideInfo';
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';

const props = defineProps<{ fixed?: boolean }>()
const model = ref<FooterLinks>();
const display = ref<boolean>(true);
const router = useRouter();
function goBack(){
    const back = router.options.history.state.back
    if(typeof back === 'string' && back.length > 0)
        router.back()
    else
        router.push('/')
}
onMounted(async()=>{
    model.value = parseFooterLinks(guideInfo.footerLinks)
})
defineExpose({display})
</script>

<template>
<div class="footer" :class="{fixedStory: props.fixed}" v-show="display">
    <div class="footerInner">
        <div class="left">
            <div class="vital" v-if="model && model.linksLeft.length>=1">
                <div v-for="item in model?.linksLeft">
                    <a :href="item.url||'/'" target="_blank" rel="noopener noreferrer">{{ item.text }}</a>
                </div>
            </div>
        </div>
        <div class="others">
            <div v-for="item in model?.linksRight">
                <a :href="item.url||'/'" target="_blank" rel="noopener noreferrer">{{ item.text }}</a>
            </div>
            <button class="backBtn" title="返回上一页" @click="goBack">← 返回</button>
        </div>
    </div>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.footer{
    border-top: 1px solid var(--border);
    background-color: var(--bg-surface);
}
// 常驻底部整条：贴底、通栏白底、盖在其他内容之上
.fixedStory{
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 30;
    background-color: var(--bg-surface);
    box-shadow: 0 -2px 10px rgba(0,0,0,0.08);
}
.footerInner{
    max-width: 1100px;
    margin: 0 auto;
    padding: 8px 20px;
    display: flex;
    justify-content: space-between;
    align-items: center;
}
.left{
    display: flex;
    align-items: center;
    gap: 16px;
    flex-shrink: 0;
}
.backBtn{
    padding: 2px 10px;
    border: 1px solid gv.$white;
    border-radius: 6px;
    background-color: gv.$blue-500;
    font-size: 12px;
    line-height: 1.4;
    color: gv.$white;
    cursor: pointer;
    white-space: nowrap;
    flex-shrink: 0;
    &:hover{
        background-color: gv.$blue-600;
        color: gv.$white;
    }
}
.footer div{
    line-height: 1.5;
}
.vital, .others{
    display: flex;
    justify-content: right;
    flex-wrap: wrap;
    overflow-y: hidden;
    gap: 16px;
    div{
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }
}
.vital{
    flex-shrink: 0;
    flex-wrap: nowrap;
    &>div{
        flex-shrink: 0;
    }
}
a{
    font-size: 12px;
    color: var(--text-secondary);
    &:hover{
        color: var(--primary);
    }
}
</style>
