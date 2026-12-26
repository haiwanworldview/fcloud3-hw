<script setup lang="ts">
import { FooterLinks, parseFooterLinks } from '@/models/etc/footerLinks';
import { guideInfo } from '@/utils/guideInfo';
import { computed, onMounted, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { getTheme, toggleTheme, type ThemeName } from '@/utils/theme';

const props = defineProps<{ fixed?: boolean }>()
const model = ref<FooterLinks>();
const display = ref<boolean>(true);
const theme = ref<ThemeName>(getTheme());
const router = useRouter();
const route = useRoute();

// 仅词条正文页与词条/分节编辑页允许折叠 footer；切换页面后隐藏状态自动复位
const foldableRouteNames = ['viewWiki', 'viewWikiFromId', 'viewWikiCmt', 'wikiEdit', 'wikiContentEdit', 'textSectionEdit', 'tableEdit'];
const foldable = computed(() => foldableRouteNames.includes(route.name as string));
const hidden = ref(false);
watch(() => route.name, () => { hidden.value = false; });

function onToggleTheme(){
    theme.value = toggleTheme();
}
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
    <button v-if="foldable && hidden" class="footerExpandBtn" title="展开页脚" @click="hidden = false">
        <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M6 15l6-6 6 6"/>
        </svg>
    </button>
    <div class="footer" :class="{fixedStory: props.fixed}" v-show="display && !(foldable && hidden)">
        <div class="footerInner">
            <button v-if="foldable" class="footerFoldBtn" title="收起页脚" @click="hidden = true">
                <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                    <path d="M6 9l6 6 6-6"/>
                </svg>
            </button>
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
            <button class="themeBtn" :title="theme === 'dark' ? '切换到浅色模式' : '切换到深色模式'" @click="onToggleTheme">
                <svg v-if="theme === 'dark'" viewBox="0 0 24 24" width="16" height="16" fill="none"
                    stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                    <circle cx="12" cy="12" r="4"/>
                    <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M4.93 19.07l1.41-1.41M17.66 6.34l1.41-1.41"/>
                </svg>
                <svg v-else viewBox="0 0 24 24" width="16" height="16" fill="none"
                    stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                    <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>
                </svg>
            </button>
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
.footerFoldBtn{
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 24px;
    height: 24px;
    margin-right: 12px;
    border: 1px solid var(--border);
    border-radius: 6px;
    background-color: transparent;
    color: var(--text-secondary);
    cursor: pointer;
    flex-shrink: 0;
    svg{
        width: 16px;
        height: 16px;
        flex: none;
    }
    &:hover{
        background-color: var(--bg-hover);
        color: var(--text-primary);
    }
}
.footerExpandBtn{
    position: fixed;
    bottom: 15px;
    right: 15px;
    width: 40px;
    height: 40px;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    border: 1px solid var(--border);
    border-radius: 5px;
    background-color: var(--bg-surface);
    color: var(--text-secondary);
    cursor: pointer;
    z-index: 30;
    box-shadow: 0 0 3px 0 rgba(0,0,0,0.3);
    svg{
        width: 16px;
        height: 16px;
        flex: none;
    }
    &:hover{
        background-color: var(--bg-hover);
        color: var(--text-primary);
    }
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
.themeBtn{
    padding: 2px 8px;
    border: 1px solid var(--border-strong);
    border-radius: 6px;
    background-color: transparent;
    font-size: 12px;
    line-height: 1.4;
    color: var(--text-secondary);
    cursor: pointer;
    white-space: nowrap;
    flex-shrink: 0;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    transition: 0.2s;
    &:hover{
        background-color: var(--bg-hover);
        color: var(--text-primary);
        border-color: var(--primary);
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
