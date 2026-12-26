<script setup lang="ts">
import Loading from '@/components/Loading.vue';
import { WikiCenteredHomePage } from '@/models/etc/wikiCenteredHomePage';
import { DailyNews } from '@/models/etc/dailyNews';
import { injectApi, injectPop } from '@/provides';
import { computed, onMounted, ref } from 'vue';
import { useWikiParsingRoutesJump } from '@/pages/WikiParsing/routes/routesJump';
import { useFilesRoutesJump } from '../Files/routes/routesJump';
import { useFeVersionChecker } from '@/utils/feVersionCheck/feVersionCheck';
import externalLinkIcon from '@/assets/externalLink.svg'
import WikiSelectedSwiperContainer from '../../components/Swiper/WikiSelectedSwiperContainer.vue';
import { sleep } from '@/utils/sleep';
import { readLocalConfig, saveLocalConfig } from '@/utils/localConfig/localConfig';
import { WikiCenteredHomePageLocalConfig, wikiCenteredHomePageLocalConfigDefault } from '@/utils/localConfig/models/wikiCenteredHomePage';
import DailyNewsEdit from './DailyNewsEdit.vue';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';

const api = injectApi();
const model = ref<WikiCenteredHomePage>();
const { jumpToViewWikiRoute } = useWikiParsingRoutesJump();
const { jumpToRootDirRoute } = useFilesRoutesJump();
const { checkAndPop } = useFeVersionChecker();
const pop = injectPop()

const identityStore = useIdentityInfoStore();
// 每日新闻仅管理及以上可以修改
const isAdmin = computed(() => identityStore.iden.Type >= UserType.Admin);
const dailyNewsCfg = ref<DailyNews|null>(null);
const editOpen = ref(false);

async function loadDailyNews(){
    const cfg = await api.etc.dailyNews.get();
    dailyNewsCfg.value = cfg as DailyNews | null;
}

const mainLinkIsExternal = computed(()=> isExternal(dailyNewsCfg.value?.MainLink));
function linkBind(path:string|null|undefined, isExt:boolean){
    return isExt ? {href:path,target:'_blank',rel:'noopener'} : {to:jumpToViewWikiRoute(path ?? '')}
}

async function init(){
    const loadCount = getLoadCount()
    const [resp] = await Promise.all([
        api.etc.wikiCenteredHomePage.get(loadCount),
        loadDailyNews()
    ]);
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

function isExternal(path?:string|null){
    return !!path && (path.startsWith('http://') || path.startsWith('https://'))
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

    <div class="contentCard dailyNews" v-if="dailyNewsCfg || isAdmin">
        <div class="cardHeader">
            <span class="cardTitle">每日新闻</span>
            <span v-if="isAdmin" class="cardBadge" @click="editOpen=true">编辑</span>
        </div>
        <template v-if="dailyNewsCfg">
            <div class="dnMain">
                <div class="dnMainTitleWrap">
                    <component :is="mainLinkIsExternal?'a':'RouterLink'" v-if="dailyNewsCfg.MainTitle"
                        v-bind="linkBind(dailyNewsCfg.MainLink, mainLinkIsExternal)" class="dnMainTitle">
                        {{ dailyNewsCfg.MainTitle }}
                        <img v-if="mainLinkIsExternal" class="externalLinkIcon" :src="externalLinkIcon"/>
                    </component>
                    <span v-else class="dnMainTitle empty">（未设置大事件）</span>
                </div>
                <div class="dnMainImgWrap" v-if="dailyNewsCfg.MainImageUrl">
                    <component :is="mainLinkIsExternal?'a':'RouterLink'"
                        v-bind="linkBind(dailyNewsCfg.MainLink, mainLinkIsExternal)" class="dnMainImg">
                        <img :src="dailyNewsCfg.MainImageUrl" loading="lazy">
                    </component>
                </div>
            </div>
            <div class="dnSmall" v-if="dailyNewsCfg.SmallNews.length">
                <component :is="isExternal(s.Link)?'a':'RouterLink'" v-for="(s,i) in dailyNewsCfg.SmallNews" :key="i"
                    v-bind="linkBind(s.Link, isExternal(s.Link))" class="dnSmallItem">
                    <span class="dot"></span>
                    <span class="text">{{ s.Title }}</span>
                    <img v-if="isExternal(s.Link)" class="externalLinkIcon" :src="externalLinkIcon"/>
                </component>
            </div>
        </template>
        <div class="dnEmpty" v-else>{{ isAdmin ? '暂无内容，点击右上角“编辑”' : '暂无内容' }}</div>
        <DailyNewsEdit v-if="editOpen" @close="editOpen=false" @saved="loadDailyNews"></DailyNewsEdit>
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

.dailyNews{
    .dnMain{
        display: flex;
        flex-direction: column;
        gap: 10px;
        padding: 16px 20px 0;
        .dnMainTitleWrap{
            min-width: 0;
            .dnMainTitle{
                color: var(--text-primary);
                text-decoration: none;
                font-weight: bold;
                font-size: 16px;
                line-height: 1.5;
                display: -webkit-box;
                -webkit-line-clamp: 2;
                -webkit-box-orient: vertical;
                overflow: hidden;
                &:hover{
                    color: var(--primary-hover);
                }
                &.empty{
                    color: var(--text-secondary);
                    font-weight: normal;
                    font-size: 13px;
                }
            }
        }
        .dnMainImgWrap{
            width: 100%;
            max-width: 480px;
            aspect-ratio: 16/9;
            .dnMainImg{
                display: block;
                width: 100%;
                height: 100%;
                border-radius: 6px;
                overflow: hidden;
                img{
                    width: 100%;
                    height: 100%;
                    object-fit: cover;
                    display: block;
                    transition: transform .2s;
                }
                &:hover img{
                    transform: scale(1.03);
                }
            }
        }
    }
    .dnSmall{
        border-top: 1px dashed var(--border);
        margin: 12px 20px 0;
        padding: 10px 0 16px;
        display: flex;
        flex-direction: column;
        gap: 8px;
        .dnSmallItem{
            display: flex;
            align-items: center;
            gap: 8px;
            color: var(--text-primary);
            text-decoration: none;
            font-size: 14px;
            min-width: 0;
            .dot{
                flex-shrink: 0;
                width: 5px;
                height: 5px;
                border-radius: 50%;
                background: var(--primary);
            }
            .text{
                overflow: hidden;
                text-overflow: ellipsis;
                white-space: nowrap;
            }
            &:hover{
                color: var(--primary-hover);
                .dot{ background: var(--primary-hover); }
            }
        }
    }
    .dnEmpty{
        color: var(--text-secondary);
        font-size: 13px;
        padding: 16px 20px;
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
