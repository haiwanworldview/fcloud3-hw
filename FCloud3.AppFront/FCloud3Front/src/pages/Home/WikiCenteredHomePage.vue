<script setup lang="ts">
import Loading from '@/components/Loading.vue';
import { WikiCenteredHomePage } from '@/models/etc/wikiCenteredHomePage';
import { injectApi, injectPop } from '@/provides';
import { onMounted, ref } from 'vue';
import { useWikiParsingRoutesJump } from '@/pages/WikiParsing/routes/routesJump';
import { useFilesRoutesJump } from '../Files/routes/routesJump';
import { useFeVersionChecker } from '@/utils/feVersionCheck/feVersionCheck';
import externalLinkIcon from '@/assets/externalLink.svg'
import WikiSelectedSwiperContainer from '../../components/Swiper/WikiSelectedSwiperContainer.vue';
import { sleep } from '@/utils/sleep';
import { readLocalConfig, saveLocalConfig } from '@/utils/localConfig/localConfig';
import { WikiCenteredHomePageLocalConfig, wikiCenteredHomePageLocalConfigDefault } from '@/utils/localConfig/models/wikiCenteredHomePage';

const api = injectApi();
const model = ref<WikiCenteredHomePage>();
const { jumpToViewWikiRoute } = useWikiParsingRoutesJump();
const { jumpToRootDirRoute } = useFilesRoutesJump();
const { checkAndPop } = useFeVersionChecker();
const pop = injectPop()

async function init(){
    const loadCount = getLoadCount()
    const resp = await api.etc.wikiCenteredHomePage.get(loadCount);
    if(resp){
        model.value = resp;
    }
}

function getLoadCount(): number{
    let loadCount = 10
    const cfg = readLocalConfig('wikiCenteredHomePage')
    if(cfg && 'latestWikiCount' in cfg && typeof cfg.latestWikiCount == 'number'){
        loadCount = cfg.latestWikiCount
    }
    return loadCount
}
function setLoadCount(){
    const res = window.prompt('请设置当前浏览器的"最近更新"条数') ?? ''
    const num = parseInt(res)
    if(!isNaN(num)){
        const cfg = readLocalConfig('wikiCenteredHomePage') ?? wikiCenteredHomePageLocalConfigDefault()
        const newCfg: WikiCenteredHomePageLocalConfig = {...cfg, latestWikiCount: num}
        saveLocalConfig(newCfg)
        handleRefresh()
        pop.value.show('设置成功', 'success')
    }
    else {
        pop.value.show('请输入数字', 'failed')
    }
}

const isRefreshing = ref(false)
async function handleRefresh(){
    if(isRefreshing.value)
        return
    isRefreshing.value = true
    const sleepProm = sleep(800)
    const initProm = init()
    await Promise.all([sleepProm, initProm])
    isRefreshing.value = false
}

function isExternal(path:string){
    return path.startsWith('http://') || path.startsWith('https://')
}
onMounted(async()=>{
    checkAndPop();
    await init();
})
</script>

<template>
<div class="wchp" v-if="model">
    <div class="cardRow">
        <div class="contentCard">
            <div class="cardHeader">
                <span class="cardTitle">最近更新</span>
                <span class="cardBadge" @click="setLoadCount">设置</span>
            </div>
            <div v-for="w in model.LatestWikis" :key="w.Path" class="cardItem">
                <img :src="w.Avt" class="avt">
                <div class="cardItemText">
                    <a v-if="isExternal(w.Path)" :href="w.Path" target="_blank" rel="noopener noreferrer" class="cardItemLink">
                        {{ w.Title }}
                        <img class="externalLinkIcon" :src="externalLinkIcon"/>
                    </a>
                    <RouterLink v-else :to="jumpToViewWikiRoute(w.Path)" class="cardItemLink">{{ w.Title }}</RouterLink>
                    <span class="tInfo" v-if="w.TimeInfo">{{ w.TimeInfo }}</span>
                </div>
            </div>
        </div>
        <div class="contentCard">
            <div class="cardHeader">
                <span class="cardTitle">随机看看</span>
                <span class="cardBadge refreshBadge" :class="{isRefreshing}" @click="handleRefresh">换一批</span>
            </div>
            <div v-for="w in model.RandomWikis" :key="w.Path" class="cardItem">
                <img :src="w.Avt" class="avt">
                <div class="cardItemText">
                    <RouterLink :to="jumpToViewWikiRoute(w.Path)" class="cardItemLink">{{ w.Title }}</RouterLink>
                </div>
            </div>
        </div>
    </div>

    <div class="swiperCard">
        <div class="cardHeader">
            <span class="cardTitle">精选推荐</span>
        </div>
        <!-- 注意：这里不能再用 swiperInner 之类与 Swiper 组件内部类重名的 class，
             否则 Swiper 的 .swiperInner{position:absolute} 会作用到外层框架，导致轮播脱离卡片 -->
        <WikiSelectedSwiperContainer class="selectedSwiper"></WikiSelectedSwiperContainer>
    </div>

    <div class="contentCard">
        <div class="cardHeader">
            <span class="cardTitle">词条目录</span>
        </div>
        <div class="dirHeader">
            <span class="dirHeaderCol">根文件夹(单最小单位)</span>
            <span class="dirHeaderCol dirHeaderRight">该文件夹最新更新</span>
        </div>
        <div v-for="p in model.TopDirs" class="cardItem dirItem">
            <div class="cardItemText dirLeft">
                <RouterLink :to="jumpToRootDirRoute(p.DPath)" class="cardItemLink">{{ p.DName }}</RouterLink>
            </div>
            <div class="cardItemText">
                <RouterLink :to="jumpToViewWikiRoute(p.WPath)" class="cardItemLink">{{ p.WTitle }}</RouterLink>
            </div>
        </div>
    </div>
</div>
<Loading v-else></Loading>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.wchp{
    display: flex;
    flex-direction: column;
    gap: 20px;
}

.cardRow{
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 20px;
}

.contentCard{
    background: var(--bg-surface);
    border-radius: gv.$radius-md;
    box-shadow: var(--shadow-card);
    border: 1px solid var(--border);
    overflow: hidden;
    transition: 0.25s ease;
    &:hover{
        box-shadow: gv.$shadow-md;
    }
}

.cardHeader{
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 16px 20px;
    border-bottom: 1px solid var(--border);
    .cardTitle{
        font-size: 16px;
        font-weight: 600;
        color: var(--text-primary);
    }
    .cardBadge{
        font-size: 12px;
        color: var(--primary);
        cursor: pointer;
        padding: 4px 12px;
        border-radius: gv.$radius-sm;
        background: var(--primary-soft);
        transition: 0.2s;
        user-select: none;
        &:hover{
            background: var(--bg-hover);
            color: var(--primary-hover);
        }
    }
    .refreshBadge{
        transition: 0.2s;
        &.isRefreshing{
            animation: spin-once 800ms linear forwards;
        }
        @keyframes spin-once {
            to { transform: rotate(360deg); }
        }
    }
}

.cardItem{
    display: flex;
    align-items: center;
    padding: 12px 20px;
    border-bottom: 1px solid var(--border);
    transition: 0.15s;
    &:last-child{
        border-bottom: none;
    }
    &:hover{
        background-color: var(--bg-hover);
    }
    img.avt{
        flex-shrink: 0;
        height: 24px;
        width: 24px;
        margin-right: 10px;
        border-radius: 1000px;
        object-fit: contain;
    }
    .cardItemText{
        min-width: 0;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        display: flex;
        align-items: center;
        gap: 8px;
        .cardItemLink{
            font-size: 14px;
            color: var(--text-primary);
            text-decoration: none;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
            &:hover{
                color: var(--primary-hover);
                text-decoration: none;
            }
        }
        .tInfo{
            color: var(--text-secondary);
            font-size: 12px;
            white-space: nowrap;
            flex-shrink: 0;
        }
        .externalLinkIcon{
            width: 12px;
            height: 12px;
            vertical-align: middle;
        }
    }
}

.dirItem{
    .dirLeft{
        flex: 1;
        .cardItemLink{
            color: var(--text-secondary);
        }
    }
    .cardItemText:last-child{
        flex: 1;
        text-align: right;
    }
}

.dirHeader{
    display: flex;
    align-items: center;
    padding: 10px 20px;
    border-bottom: 1px solid var(--border);
    color: var(--text-secondary);
    font-size: 13px;
    .dirHeaderCol{
        flex: 1;
        min-width: 0;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .dirHeaderRight{
        text-align: right;
    }
}

.swiperCard{
    background: var(--bg-surface);
    border-radius: gv.$radius-md;
    box-shadow: var(--shadow-card);
    border: 1px solid var(--border);
    overflow: hidden;
    .selectedSwiper{
        padding: 0;
    }
}

@media screen and (max-width: 640px){
    .cardRow{
        grid-template-columns: 1fr;
    }
}
</style>
