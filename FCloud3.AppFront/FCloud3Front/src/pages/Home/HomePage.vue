<script setup lang="ts">
import Search from '@/components/Search.vue';
import WikiCenteredHomePage from './WikiCenteredHomePage.vue';
import { injectApi } from '@/provides';
import { useWikiParsingRoutesJump } from '../WikiParsing/routes/routesJump';
import SideBar from '@/components/SideBar.vue';
import CreateWiki from '@/components/Wiki/CreateWiki.vue';
import { computed, onMounted, ref, useTemplateRef, watch } from 'vue';
import { guideInfo } from '@/utils/guideInfo';
import { storeToRefs } from 'pinia';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';
import { useIdentityRoutesJump } from '../Identities/routes/routesJump';
import { injectPop } from '@/provides';
import { SiteStatistics } from '@/models/etc/siteStatistics';
import { toolCount } from './toolsCount';
import { useRouter } from 'vue-router';
import { SiteAnnouncementData } from '@/models/etc/adminPanel';

const api = injectApi();
const { jumpToViewWiki } = useWikiParsingRoutesJump();
const { jumpToLogin } = useIdentityRoutesJump();
const { iden } = storeToRefs(useIdentityInfoStore());
const pop = injectPop();
const router = useRouter();
const isAdmin = computed(()=> (iden.value.Type ?? 0) >= UserType.Admin);
function jumpToAdminPanel(){
    router.push('/AdminPanel');
}

// 首页全屏通知
const announcement = ref<SiteAnnouncementData|null>(null);
const showAnnouncement = ref(false);
const dontShowAgain = ref(false);
function announcementKey(id:number){
    return `siteAnnouncementDismissed_${id}`;
}
async function loadAnnouncement(){
    const data = await api.etc.siteAnnouncement.get();
    if(!data || !data.Content || !data.Id)
        return;
    announcement.value = data;
    if(localStorage.getItem(announcementKey(data.Id)))
        return;
    showAnnouncement.value = true;
}
function acknowledgeAnnouncement(){
    if(!announcement.value)
        return;
    if(dontShowAgain.value)
        localStorage.setItem(announcementKey(announcement.value.Id), '1');
    showAnnouncement.value = false;
}

//创建按钮随身份变化：未登录 / 游客 / 正式成员及以上
const createBtnMode = computed<'notLoggedIn'|'tourist'|'member'>(()=>{
    if(!iden.value.Id || !iden.value.LeftSeconds)
        return 'notLoggedIn';
    if(iden.value.Type === UserType.Tourist)
        return 'tourist';
    return 'member';
});
const createBtnText = computed(()=>{
    if(createBtnMode.value === 'notLoggedIn')
        return '创建新词条(请先登录)';
    if(createBtnMode.value === 'tourist')
        return '创建新词条(需正式成员)';
    return '创建新词条';
});
function onCreateWikiClick(){
    if(createBtnMode.value === 'notLoggedIn'){
        jumpToLogin();
        return;
    }
    if(createBtnMode.value === 'tourist'){
        pop.value?.show('游客请先申请“会员”身份后创建词条', 'warning');
        return;
    }
    toggleSidebar();
}
const creatingWiki = ref(false);
const createWikiSidebar = useTemplateRef('createWikiSidebar')
function toggleSidebar(){
    if(creatingWiki.value){
        createWikiSidebar.value?.fold();
    }else{
        createWikiSidebar.value?.extend();
    }
}

const siteStats = ref<SiteStatistics|null>(null);
// 今日访问量：仅会员及以上可见
const canSeeVisit = computed(()=> iden.value.Id > 0 && iden.value.Type >= UserType.Member);
const visitCount = ref<number|null>(null);
async function loadVisitCount(){
    if(visitCount.value !== null)
        return;
    const visit = await api.etc.siteStatistics.today();
    visitCount.value = visit?.Count ?? null;
}
// 身份是异步获取的，等确定能看到时再拉一次访问量
watch(canSeeVisit, (v)=>{ if(v) loadVisitCount(); })
const fmtCount = (n:number|null|undefined)=>{
    if(n === undefined || n === null)
        return '—';
    return n.toLocaleString('zh-CN');
}

const introPathName = ref<string|null|undefined>();
const mainRepoOnly = ref<boolean>(false)
onMounted(async()=>{
    introPathName.value = guideInfo.siteIntro
    mainRepoOnly.value = guideInfo.mainRepoOnly
    siteStats.value = (await api.etc.siteStatistics.get()) ?? null
    if(canSeeVisit.value)
        await loadVisitCount();
    await loadAnnouncement();
})

</script>

<template>
    <div class="homePage">
        <div class="heroSection">
            <div class="heroBg">
                <div class="heroGradient"></div>
                <div class="heroPattern"></div>
            </div>
            <div class="heroStack">
            <div class="heroContent">
                <div class="sloganBlock">
                    <div class="sloganMain">海岏团队</div>
                    <div class="sloganSub">Wiki</div>
                    <div class="sloganDesc">以铿锵的步伐，迈向全新征程，探索光辉海岏</div>
                    <div class="sloganDesc"><a class="noticeLink" href="/#/w/notice-20261025" target="_blank" rel="noopener noreferrer">点我查看重要通知（所有人必须知悉）</a></div>
                </div>

                <div class="heroCard">
                    <div class="heroCardContent">
                        <div class="heroWelcome">
                            {{ guideInfo.welcome }}
                        </div>
                        <div class="searchBlock">
                            <Search :source="api.etc.quickSearch.wikiItem" @done="(_v,_i,u)=>jumpToViewWiki(u)" :placeholder="'搜索站内词条'"></Search>
                        </div>
                        <div class="heroActions">
                            <button @click="onCreateWikiClick" class="createBtn">{{ createBtnText }}</button>
                            <button v-if="isAdmin" @click="jumpToAdminPanel" class="adminBtn">管理员操作</button>
                        </div>
                    </div>
                </div>
            </div>

            <div class="overviewSection">
                <div class="overviewGrid">
                    <div class="overviewCard">
                        <div class="overviewCardIcon overviewIconWiki"></div>
                        <div class="overviewCardNum">{{ fmtCount(siteStats?.wikiCount) }}</div>
                        <div class="overviewCardLabel">收录词条</div>
                    </div>
                    <div class="overviewCard">
                        <div class="overviewCardIcon overviewIconUser"></div>
                        <div class="overviewCardNum">{{ fmtCount(siteStats?.userCount) }}</div>
                        <div class="overviewCardLabel">注册用户</div>
                    </div>
                    <div class="overviewCard">
                        <div class="overviewCardIcon overviewIconEdit"></div>
                        <div class="overviewCardNum">{{ fmtCount(toolCount) }}</div>
                        <div class="overviewCardLabel">入驻友站</div>
                    </div>
                    <div class="overviewCard">
                        <div class="overviewCardIcon overviewIconFile"></div>
                        <div class="overviewCardNum">{{ fmtCount(siteStats?.groupCount) }}</div>
                        <div class="overviewCardLabel">下辖组别</div>
                    </div>
                    <div class="overviewCard" v-if="canSeeVisit">
                        <div class="overviewCardIcon overviewIconVisit"></div>
                        <div class="overviewCardNum">{{ fmtCount(visitCount) }}</div>
                        <div class="overviewCardLabel">本网站今日访问量</div>
                    </div>
                </div>
            </div>
            </div>
        </div>

        <SideBar ref="createWikiSidebar" :width="380">
            <CreateWiki></CreateWiki>
        </SideBar>

        <div class="contentSection">
            <WikiCenteredHomePage></WikiCenteredHomePage>
        </div>

        <div v-if="showAnnouncement && announcement" class="announcementMask">
            <div class="announcementCard">
                <div class="annTitle">通知</div>
                <div class="annContent">{{ announcement.Content }}</div>
                <a v-if="announcement.Link" class="annLink" :href="announcement.Link" target="_blank" rel="noopener noreferrer">点我查看更多</a>
                <label class="annCheck">
                    <input type="checkbox" v-model="dontShowAgain"/>
                    不再显示本条通知
                </label>
                <button class="annOk" @click="acknowledgeAnnouncement">我已知悉</button>
            </div>
        </div>

    </div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;
@use '@/styles/globalValues';

.homePage{
    min-height: 100vh;
    /* 透明：让 fixed 的 heroBg 渐变（z-index:-1）能透出来，同时所有内容都在它之上绘制 */
    background-color: transparent;
}

.heroSection{
    position: relative;
    min-height: 500px;
    display: flex;
    align-items: flex-start;
    justify-content: center;
    padding: 40px 20px 24px;
}
/* hero 内容与统计卡片上下排列，共用一个层叠上下文 */
.heroStack{
    position: relative;
    z-index: 1;
    width: 100%;
    max-width: 1000px;
    margin: 0 auto;
    display: flex;
    flex-direction: column;
}
.heroBg{
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: -1;
    pointer-events: none;
}
.heroGradient{
    position: absolute;
    inset: 0;
    background: linear-gradient(160deg, #1e3a8a 0%, #2563eb 30%, #3b82f6 55%, #60a5fa 80%, #93c5fd 100%);
}
.heroPattern{
    position: absolute;
    inset: 0;
    opacity: 0.06;
    background-image:
        radial-gradient(circle at 20% 50%, rgba(255,255,255,0.3) 0%, transparent 50%),
        radial-gradient(circle at 80% 20%, rgba(255,255,255,0.2) 0%, transparent 40%),
        radial-gradient(circle at 50% 80%, rgba(255,255,255,0.15) 0%, transparent 50%);
}
.heroContent{
    position: relative;
    z-index: 1;
    display: flex;
    align-items: center;
    gap: 60px;
    max-width: 1000px;
    width: 100%;
    margin: 0 auto;
}

.sloganBlock{
    flex-shrink: 0;
    writing-mode: horizontal-tb;
    .sloganMain{
        font-size: 48px;
        font-weight: 300;
        color: rgba(255,255,255,0.9);
        letter-spacing: 0.15em;
        line-height: 1.3;
    }
    .sloganSub{
        font-size: 56px;
        font-weight: 200;
        color: rgba(255,255,255,0.5);
        letter-spacing: 0.3em;
        line-height: 1.2;
    }
    .sloganDesc{
        margin-top: 20px;
        font-size: 15px;
        color: rgba(255,255,255,0.55);
        letter-spacing: 0.08em;
        line-height: 1.8;
    }
    /* 首屏重要通知链接：红色加粗，在蓝色渐变上提高对比 */
    .noticeLink{
        display: inline-block;
        padding: 2px 10px;
        border-radius: 4px;
        background: rgba(255,255,255,0.92);
        color: #e02424;
        font-size: 16px;
        font-weight: 800;
        text-decoration: underline;
        box-shadow: 0 2px 6px rgba(0,0,0,0.18);
        &:hover{
            background: #ffffff;
            color: #b91c1c;
        }
    }
    .sloganLinks{
        margin-top: 24px;
        display: flex;
        gap: 16px;
    }
    .sloganLinkItem{
        font-size: 14px;
        color: rgba(255,255,255,0.75);
        padding: 8px 20px;
        border-radius: gv.$radius-xl;
        border: 1px solid rgba(255,255,255,0.25);
        transition: 0.25s ease;
        text-decoration: none;
        &:hover{
            background: rgba(255,255,255,0.12);
            border-color: rgba(255,255,255,0.5);
            color: rgba(255,255,255,0.95);
            text-decoration: none;
        }
    }
    .sloganLinkHighlight{
        background: linear-gradient(135deg, rgba(255,255,255,0.15), rgba(255,255,255,0.05));
        border-color: rgba(255,255,255,0.35);
        font-weight: 500;
    }
}

.heroCard{
    flex: 1;
    min-width: 0;
    background: var(--bg-surface);
    backdrop-filter: blur(16px);
    border-radius: gv.$radius-lg;
    padding: 36px 32px;
    box-shadow: 0 8px 32px rgba(30, 64, 175, 0.15);
    border: 1px solid var(--border);
}
.heroCardContent{
    display: flex;
    flex-direction: column;
    gap: 20px;
}
.heroWelcome{
    font-size: 14px;
    color: var(--text-secondary);
    text-align: center;
    white-space: pre-wrap;
    line-height: 1.6;
}
.searchBlock{
    display: flex;
    justify-content: center;
}
.heroActions{
    display: flex;
    justify-content: center;
    gap: 12px;
}
.adminBtn{
    background: linear-gradient(135deg, #22c55e, #16a34a);
    color: gv.$white;
    font-size: 15px;
    padding: 10px 24px;
    border-radius: gv.$radius-xl;
    font-weight: 500;
    transition: 0.25s ease;
    &:hover{
        background: linear-gradient(135deg, #16a34a, #15803d);
        box-shadow: 0 4px 16px rgba(34,197,94,0.35);
    }
}
.announcementMask{
    position: fixed;
    inset: 0;
    background-color: rgba(15,23,42,0.6);
    z-index: 3000;
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 20px;
}
.announcementCard{
    background-color: var(--bg-surface);
    border-radius: 10px;
    max-width: 600px;
    width: 100%;
    padding: 22px 26px;
    box-shadow: 0 20px 50px rgba(0,0,0,0.35);
    text-align: center;
}
.annTitle{
    font-size: 20px;
    font-weight: 700;
    color: var(--text-primary);
    margin-bottom: 14px;
}
.annContent{
    font-size: 15px;
    line-height: 1.8;
    color: var(--text-primary);
    white-space: pre-wrap;
    text-align: left;
    max-height: 45vh;
    overflow: auto;
}
.annLink{
    display: inline-block;
    margin-top: 14px;
    color: #15803d;
    font-weight: 600;
    text-decoration: underline;
}
.annCheck{
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 6px;
    margin-top: 18px;
    color: #6b7280;
    font-size: 13px;
    cursor: pointer;
}
.annOk{
    margin-top: 16px;
    background-color: gv.$blue-500;
    color: white;
    border: none;
    border-radius: 8px;
    padding: 9px 44px;
    font-size: 15px;
    cursor: pointer;
    &:hover{
        background-color: gv.$blue-600;
    }
}
.createBtn{
    background: linear-gradient(135deg, gv.$blue-500, gv.$blue-600);
    color: gv.$white;
    font-size: 15px;
    padding: 10px 32px;
    border-radius: gv.$radius-xl;
    font-weight: 500;
    transition: 0.25s ease;
    &:hover{
        background: linear-gradient(135deg, gv.$blue-600, gv.$blue-700);
        box-shadow: 0 4px 16px rgba(59,130,246,0.35);
    }
}

.contentSection{
    max-width: 1100px;
    margin: -30px auto 0;
    padding: 0 20px;
    position: relative;
    z-index: 10;
}

.overviewSection{
    /* 位于 hero 区内、创建新词条卡片下方 */
    margin-top: 28px;
}
.overviewGrid{
    display: grid;
    /* 会员多看到一张「今日访问量」卡片，用 auto-fit 自适应列数 */
    grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
    gap: 16px;
}
.overviewCard{
    background: var(--bg-surface);
    border-radius: gv.$radius-md;
    padding: 24px 16px;
    text-align: center;
    box-shadow: var(--shadow-card);
    border: 1px solid var(--border);
    transition: 0.25s ease;
    &:hover{
        transform: translateY(-2px);
        box-shadow: gv.$shadow-md;
        border-color: var(--primary-soft);
    }
    .overviewCardIcon{
        width: 40px;
        height: 40px;
        margin: 0 auto 12px;
        border-radius: gv.$radius-md;
    }
    .overviewIconWiki{
        background: linear-gradient(135deg, gv.$blue-400, gv.$blue-500);
    }
    .overviewIconUser{
        background: linear-gradient(135deg, #60a5fa, #818cf8);
    }
    .overviewIconEdit{
        background: linear-gradient(135deg, #6366f1, #8b5cf6);
    }
    .overviewIconFile{
        background: linear-gradient(135deg, #3b82f6, #06b6d4);
    }
    .overviewIconVisit{
        background: linear-gradient(135deg, #22c55e, #14b8a6);
    }
    .overviewCardNum{
        font-size: 26px;
        font-weight: 600;
        color: var(--text-primary);
        margin-bottom: 4px;
    }
    .overviewCardLabel{
        font-size: 13px;
        color: var(--text-secondary);
    }
}

/* 深色模式：首屏渐变压暗为深蓝墨色，避免亮色横幅突兀 */
[data-theme="dark"] .heroGradient{
    background: linear-gradient(160deg, #0f172a 0%, #1e293b 35%, #1e3a5f 60%, #16324f 100%);
}
[data-theme="dark"] .annCheck{
    color: var(--text-secondary);
}
[data-theme="dark"] .annLink{
    color: #4ade80;
}

@media screen and (max-width: 768px){
    .heroContent{
        flex-direction: column;
        gap: 30px;
        text-align: center;
    }
    .sloganBlock{
        text-align: center;
        .sloganLinks{
            justify-content: center;
        }
    }
    .heroCard{
        width: 100%;
    }
    .overviewGrid{
        grid-template-columns: repeat(2, 1fr);
    }
    .heroSection{
        padding: 20px 16px 40px;
    }
}
</style>
