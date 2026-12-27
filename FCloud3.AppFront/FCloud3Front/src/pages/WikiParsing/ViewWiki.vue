<script setup lang="ts">
import type { WikiViolationView } from '@/models/wiki/wikiViolation';
import { computed, nextTick, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue';
import { injectApi, injectIdentityInfoProvider, injectPop, injectWikiViewScrollMemory } from '@/provides';
import { Api, fileDownloadLink } from '@/utils/com/api';
import { ParserTitleTreeNode, WikiParsingResult, WikiParsingResultItem } from '@/models/wikiParsing/wikiParsingResult';
import { WikiDisplayInfo, wikiDisplayInfoDefault } from '@/models/wikiParsing/wikiDisplayInfo';
import { findNearestUnhiddenAnces, hiddenSubClassName, TitleClickFold } from '@/utils/wikiView/titleClickFold';
import { WikiLinkClick } from '@/utils/wikiView/wikiLinkClick';
import { SamePageTitleLinkClick } from '@/utils/wikiView/samePageTitleLinkClick';
import { useFootNoteJump } from '@/utils/wikiView/footNoteJump';
import { htmlToText } from '@/utils/wikiView/htmlToText'
import { customScrollTo } from '@/utils/wikiView/customScrollTo'
import { useLazyImgLoadWatcher } from '@/utils/wikiView/useLazyImgLoadWatcher'
import { sanitizeWikiHtml } from '@/utils/wikiView/sanitizeWikiHtml'
import Loading from '@/components/Loading.vue';
import NotFoundPage from '@/pages/NotFoundPage.vue';
import TitleTree from '@/components/Wiki/TitleTree.vue';
import Comment from '@/components/Messages/Comment.vue';
import { CommentTargetType, cmtTitleId } from '@/models/messages/comment';
import { updateScript } from '@/utils/wikiView/dynamicScriptUpdate';
import WikiCarousel from '@/components/Wiki/WikiCarousel.vue';
import { WikiParaType } from '@/models/wiki/wikiParaType';
import { useTextSectionRoutesJump } from '../TextSection/routes/routesJump';
import { useWikiRoutesJump } from '../Wiki/routes/routesJump';
import { useWikiParsingRoutesJump } from './routes/routesJump';
import { useDiffRoutesJump } from '../Diff/routes/routesJump';
import { useTableRoutesJump } from '../Table/routes/routesJump';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { diffContentTypeFromParaType } from '@/models/diff/diffContentTypes';
import { canDisplayAsImage, getFileType } from '@/utils/fileUtils';
import { useRoute, useRouter } from 'vue-router';
import { SwipeListener } from '@/utils/eventListeners/swipeListener';
import { sleep } from '@/utils/sleep';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import Recommends from './Recommends.vue';
import { IdentityInfo } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';
import LongPress from '@/components/LongPress.vue';
import { ImageClickJump, imgClickJumpExcludeClassName } from '@/utils/wikiView/imgClickJump';
import ImageFocusView from '@/components/ImageFocusView.vue';
import { userDefaultAvatar } from '@/models/files/material';
import { runPluginsByWiki } from '@/utils/plugins/runPluginsByWiki'
import { useMainDivDisplayStore } from '@/utils/globalStores/mainDivDisplay';
import { findLastIndex } from 'lodash-es';
import { stickyContainTableRestrict } from '@/utils/wikiView/stickyContainTableRestrict';
import { paraTitleHiddenClass } from '@/utils/wikiView/titleHidden';
import Functions from '@/components/Functions.vue';
import { useAllowCopy } from '@/utils/wikiView/allowCopy';
import { renderWikiSpecialElements } from '@/utils/wikiView/renderWikiContent';
import PolysemySelector from '@/components/Wiki/PolysemySelector.vue';
import SideBar from '@/components/SideBar.vue';
import AiChatPanel from '@/components/Ai/AiChatPanel.vue';
import WikiBodyFind from './WikiBodyFind.vue';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import copy from 'copy-to-clipboard'

const props = defineProps<{
    wikiPathName: string;
    viewCmt?: string|boolean;
}>()
watch(()=>props.wikiPathName,async(_newVal, oldVal)=>{
    wikiViewScrollMemory.save(oldVal, wikiViewArea.value)
    data.value = undefined;
    titleTreeReady.value = false;
    commentsLoaded.value = false;
    recommendsLoaded.value = false;
    clickFold?.dispose()
    //收起 AI 侧栏：其内的聊天面板随卸载丢弃旧词条绑定，重新展开时取到新词条
    aiChatSideBarRef.value?.fold();
    clearWikiSelection();
    await init(true);
})

const data = ref<WikiParsingResult>();
const titleTreeReady = ref(false);
const stylesContent = ref<string>("");
const preScripts = useTemplateRef('preScripts')
const postScripts = useTemplateRef('postScripts')
const styles = computed(()=>`<style>${stylesContent.value}</style>`)
const displayInfo = ref<WikiDisplayInfo>()
const wikiNotFound = ref<boolean>(false)
const currentUser = ref<IdentityInfo>();
async function load(){
    setTitleTo("正在跳转")
    data.value = await api.wikiParsing.wikiParsing.getParsedWiki(props.wikiPathName);
    stylesContent.value = data.value?.Styles || "";
    await sleep(10)
    if(preScripts.value){
        updateScript(preScripts.value, data.value?.PreScripts || "");
    }
    await sleep(10)
    if(postScripts.value){
        updateScript(postScripts.value, data.value?.PostScripts || "", "module");
    }
    displayInfo.value = wikiDisplayInfoDefault;
    const info = await api.wikiParsing.wikiParsing.getWikiDisplayInfo(props.wikiPathName);
    if(info){
        displayInfo.value = info;
    }
    wikiNotFound.value = !info && !data.value;
    if(data.value){
        setTitleTo(data.value.Title)
    }
    await loadViolation();
}

const titles = useTemplateRef('titles')
const subTitles = useTemplateRef('subTitles')
let isActiveMoving = false;
function titleElementId(id:number):string|undefined{
    if(id>0)
        return 't_'+id;
}
function getIdFromElementId(ele:HTMLElement):number{
    return parseInt(ele.id.substring(2));
}
function moveToTitleInternal(titleId:number){
    const title = document.getElementById(titleElementId(titleId)||"??");
    if(!title) return {
        needUnhiddenText: ''
    };
    let top = title.offsetTop
    let needUnhiddenText = ''
    if(title.classList.contains(hiddenSubClassName)){
        const ances = findNearestUnhiddenAnces(title)
        if(ances){
            top = (ances.ances as HTMLElement).offsetTop
            needUnhiddenText = ances.text;
        }
    }
    if(wikiViewArea.value){
        customScrollTo(wikiViewArea.value, top - 10);
    }
    return {
        needUnhiddenText
    }
}
let moveToTitleTimer = 0
function moveToTitle(titleId:number){
    window.clearInterval(moveToTitleTimer);
    isActiveMoving = true;
    let {
        needUnhiddenText
    } = moveToTitleInternal(titleId);
    if(needUnhiddenText){
        pop.value.show(`请展开"${needUnhiddenText}"以查看内容`, "info")
    }
    let waitCount = 0;
    const waitInterval = 20
    const waitCountMax = 1000 / waitInterval
    moveToTitleTimer = window.setInterval(()=>{
        waitCount++;
        if(anyImgLoaded.value){
            anyImgLoaded.value = false;
            moveToTitleInternal(titleId);
            waitCount = 0;
        }
        if(waitCount >= waitCountMax){
            window.clearInterval(moveToTitleTimer);
            isActiveMoving = false;
        }
    }, 20)
}
function sanitizeTitleForQuery(titleText:string):string{
    return titleText.replace(/\+/g, ' ');
}
function copyTitleUrl(para:WikiParsingResultItem){
    const titleText = sanitizeTitleForQuery(htmlToText(para.Title || ''));
    if(!titleText){
        pop.value.show('无法获取标题文字','failed');
        return;
    }
    const resolved = router.resolve({
        name: 'viewWiki',
        params: { wikiPathName: props.wikiPathName },
        query: { title: titleText }
    });
    const url = window.location.origin + resolved.href;
    copy(url);
    pop.value.show('链接已复制','success');
}
function moveToTitleByText(titleText:string):boolean{
    const sanitizedTitle = sanitizeTitleForQuery(titleText);
    const para = data.value?.Paras.find(p => sanitizeTitleForQuery(htmlToText(p.Title || '')) === sanitizedTitle);
    if(para){
        moveToTitle(para.TitleId);
        return true;
    }
    if(sanitizedTitle === '评论区'){
        moveToTitle(cmtTitleId);
        return true;
    }
    return false;
}

// 由正文搜索跳转：按段落 ParaId 定位到词条内对应段落并短暂高亮
function moveToParaByParaId(paraId:number):boolean{
    if(!data.value || !Number.isInteger(paraId) || paraId <= 0) return false;
    const idx = data.value.Paras.findIndex(p => p.ParaId === paraId);
    if(idx < 0) return false;
    const para = data.value.Paras[idx];
    const dom = document.querySelector(`.para[data-para-index="${idx + 1}"]`) as HTMLElement | null;
    if(dom){
        const h1 = dom.querySelector('h1') as HTMLElement | null;
        const top = h1 ? h1.offsetTop : dom.offsetTop;
        if(wikiViewArea.value){
            customScrollTo(wikiViewArea.value, top - 10);
        }
        dom.classList.add('para-jump-target');
        window.setTimeout(()=>dom.classList.remove('para-jump-target'), 2600);
        return true;
    }
    if(para.TitleId > 0){
        moveToTitle(para.TitleId);
        return true;
    }
    return false;
}


let lastScrollTime = 0;
const commentsLoaded = ref(false);
const recommendsLoaded = ref(false);
const recommendsAny = ref(false)
function viewAreaScrollHandler(enforce?:boolean){
    if(!enforce)
        if(Date.now() - lastScrollTime < 50){return;}
    const sh = wikiViewArea.value?.scrollHeight;
    const st = wikiViewArea.value?.scrollTop;
    const oh = wikiViewArea.value?.offsetHeight;
    if(typeof sh != "number" || typeof st != "number" || typeof oh != "number"){
        return;
    }
    if(sh - st < oh+1600){
        recommendsLoaded.value = true
    }
    if(sh - st < oh+1200){
        commentsLoaded.value = true
    }

    lastScrollTime = Date.now();
    let currentTitleIdx = findLastIndex(titlesInContent, t=>
        !t.classList.contains(hiddenSubClassName) &&
        t.offsetTop < st + 30); //30是玄学数字，未搞清楚作用机理
    if(currentTitleIdx == -1){
        return
    }
    let currentTitle = titlesInContent[currentTitleIdx];
    const titleInCatalogOffsetTop = titles.value?.highlight(getIdFromElementId(currentTitle));
    if(titleInCatalogOffsetTop && !isActiveMoving){
        subTitles.value?.scrollTo({top: titleInCatalogOffsetTop - 50, behavior: 'smooth'});
    }
}

function enterEdit(type:WikiParaType, underlyingId:number){
    if(type === WikiParaType.Carousel) jumpToWikiContentEdit(props.wikiPathName);
    else if(type == WikiParaType.Text && underlyingId){
        jumpToTextSectionEdit(underlyingId)
    }else if(type == WikiParaType.Table && underlyingId){
        jumpToFreeTableEdit(underlyingId)
    }
}

// 拥有者或管理员才能改「禁止游客观看」
const canManageWiki = computed(()=>{
    if(!currentUser.value || !displayInfo.value)
        return false
    if(currentUser.value.Type >= UserType.Admin)
        return true
    return displayInfo.value.UserName === currentUser.value.Name
})
// 游客/未登录且该词条已禁止游客观看
const touristDenied = computed(()=>{
    if(!displayInfo.value)
        return false
    const type = currentUser.value?.Type ?? UserType.Tourist
    return displayInfo.value.DenyTouristView && type < UserType.Member
})
async function toggleDenyTouristView(){
    if(!displayInfo.value)
        return
    const setTo = !displayInfo.value.DenyTouristView
    const ok = await api.wiki.wikiItem.setDenyTouristView(displayInfo.value.WikiId, setTo)
    if(ok){
        displayInfo.value.DenyTouristView = setTo
    }
}

async function toggleSealed(){
    if(!displayInfo.value){
        return;
    }
    const setTo = !displayInfo.value.Sealed;
    const s = await api.wiki.wikiItem.setSealed(displayInfo.value.WikiId, setTo);
    if(s){
        displayInfo.value.Sealed = setTo;
    }
}

const api:Api = injectApi();
const iden = injectIdentityInfoProvider();
let clickFold:TitleClickFold|undefined;
let wikiLinkClick:WikiLinkClick|undefined;
let samePageTitleLinkClick:SamePageTitleLinkClick|undefined;
let imgClickJump:ImageClickJump;
const {listenFootNoteJump,disposeFootNoteJump,footNoteJumpCallBack} = useFootNoteJump();
const wikiViewArea = useTemplateRef('wikiViewArea')
const { anyImgLoaded, startWatching: startLazyImgWatcher, stopWatching: stopLazyImgWatcher } = useLazyImgLoadWatcher(() => wikiViewArea.value);
let titlesInContent:HTMLElement[] 
const route = useRoute();
const router = useRouter();
let suppressScrollToTopOnTitleQueryClear = false;
watch(()=>route.query['title'],async(newVal, oldVal)=>{
    if(typeof newVal === 'string' && newVal && data.value){
        moveToTitleByText(newVal);
    }else if((typeof oldVal === 'string' && oldVal) && !newVal && wikiViewArea.value){
        if(suppressScrollToTopOnTitleQueryClear){
            suppressScrollToTopOnTitleQueryClear = false;
            return;
        }
        customScrollTo(wikiViewArea.value, 0);
    }
})
watch(()=>route.query['para'],(newVal)=>{
    if(typeof newVal === 'string' && newVal && data.value){
        moveToParaByParaId(parseInt(newVal, 10));
    }
})
const { jumpToDiffContentHistoryRoute, jumpToDiffContentHistoryForWikiRoute } = useDiffRoutesJump();
const { jumpToWikiEdit, jumpToWikiContentEdit, jumpToViewParaRawContentRoute, jumpToWikiOpRecordRoute } = useWikiRoutesJump();
const { jumpToViewWikiRoute } = useWikiParsingRoutesJump()
const { jumpToFreeTableEdit } = useTableRoutesJump();
const { jumpToTextSectionEdit } = useTextSectionRoutesJump();
const { jumpToUserCenter, jumpToUserGroup, jumpToLogin, jumpToRegister } = useIdentityRoutesJump();
const mainDivDisplayStore = useMainDivDisplayStore()
onMounted(async()=>{
    mainDivDisplayStore.restrictContentMaxWidth = false;
    document.addEventListener('selectionchange', onSelectionChange);
    await init();
})

const subtitlesFolded = ref<boolean>(true);
let swl:SwipeListener|undefined;
function toggleSubtitlesSidebarFolded(force:"fold"|"extend"|"toggle"= "toggle"){
    if(force=="toggle"){
        subtitlesFolded.value = !subtitlesFolded.value;
    }
    else if(force=="fold"){
        subtitlesFolded.value = true;
    }
    else if(force=="extend"){
        subtitlesFolded.value = false;
    }
    if(!subtitlesFolded.value){
        swl = new SwipeListener((n)=>{
            if(n=="right"){
                toggleSubtitlesSidebarFolded('fold');
            }
        },"hor",100)
        swl.startListen()
    }
    else{
        swl?.stopListen()
        swl = undefined;
    }
}
const aiChatSideBarRef = useTemplateRef('aiChatSideBar');
const bodyFindRef = useTemplateRef('bodyFind');
function toggleBodyFind(){
    bodyFindRef.value?.toggle();
}
const idenStore = useIdentityInfoStore();
// 词条内容区已在 init 中获取过身份信息（会同步进全局 store），这里复用其登录态判断；
// ready 翻转（未登录→登录）由面板内部等待处理
const aiChatReady = computed(() => idenStore.isLoginValid);
const aiChatSidebarShowing = ref(false);
function toggleAiChatSidebar() {
    if (aiChatSidebarShowing.value) {
        aiChatSideBarRef.value?.fold();
    } else {
        aiChatSideBarRef.value?.extend();
    }
}
function onAiChatSidebarExtend() {
    aiChatSidebarShowing.value = true;
}
function onAiChatSidebarFold() {
    aiChatSidebarShowing.value = false;
}

//词条正文选区（仅 .textOrTableContent 内）：仅存在于内存，发送时随当次请求附带给后端
const selectedWikiText = ref<string>();
//选区覆盖的段落序号（1 开始，与 AI 工具 get_wiki_para_list / get_wiki_paras 的段落序号一致）
const selectedParaIndexes = ref<number[]>();
const selectedTextMaxLength = 10000;
const parasArea = useTemplateRef('parasArea');
// 计算选区 Range 覆盖到的段落：段落 1-based 序号由 .para 元素上的 data-para-index 属性标记，
// 不依赖 DOM 结构（容器子元素位置）
function paraIndexesInSelection(sel: Selection): number[] {
    const range = sel.rangeCount > 0 ? sel.getRangeAt(0) : undefined;
    const container = parasArea.value;
    if (!range || !container) return [];
    const result: number[] = [];
    container.querySelectorAll('.textOrTableContent').forEach(content => {
        if (!range.intersectsNode(content)) return;
        const raw = content.closest('.para')?.getAttribute('data-para-index');
        const idx = raw ? parseInt(raw, 10) : NaN;
        if (Number.isInteger(idx) && idx > 0 && !result.includes(idx)) {
            result.push(idx);
        }
    });
    return result;
}
function clearWikiSelection() {
    selectedWikiText.value = undefined;
    selectedParaIndexes.value = undefined;
}
function onSelectionChange() {
    const sel = window.getSelection();
    if (!sel || sel.isCollapsed || !sel.toString()) {
        // 选区折叠（如点击页面任意处）不清除已存词条选区，
        // 仅在切换词条或离开页面时清除
        return;
    }
    const anchorEl = sel.anchorNode?.parentElement;
    const focusEl = sel.focusNode?.parentElement;
    if (!anchorEl?.closest('.textOrTableContent') || !focusEl?.closest('.textOrTableContent')) {
        return; //正文以外的选择不视为词条选区，忽略且不清除已存选区
    }
    selectedWikiText.value = sel.toString().trim().slice(0, selectedTextMaxLength);
    selectedParaIndexes.value = paraIndexesInSelection(sel);
}

function subtitlesClean(){
    //标题可能因为各种原因消失（解析器转换，插件操作）需要清理
    if(!data.value)
        return;
    //移除所有隐藏的标题(仅段落大标题，有“titleHiddenClass”的)
    data.value.SubTitles = data.value.SubTitles.filter(t=>!paraTitleHiddenClass(t.Text))
    //移除所有找不到对应id元素的目录项
    data.value.SubTitles = filterSubtitleByDomExistence(data.value.SubTitles)
    //移除所有找不到对应id目录项的“滚动目标”
    titlesInContent = titlesInContent.filter(t=>{
        if(!t)
            return;
        const id = getIdFromElementId(t)
        return subtitlesContainId(data.value?.SubTitles || [], id)
    })
}
function filterSubtitleByDomExistence(filterTarget:ParserTitleTreeNode[]){
    filterTarget = filterTarget.filter(x=>{
        const titleEleId = titleElementId(x.Id)
        if(!titleEleId)
            return false
        return !!document.getElementById(titleEleId)
    })
    filterTarget.forEach(t=>{
        if(t.Subs)
            t.Subs = filterSubtitleByDomExistence(t.Subs)
    })
    return filterTarget
}
function subtitlesContainId(searchIn:ParserTitleTreeNode[], id:number){
    if(searchIn.some(x=>x.Id==id))
        return true;
    for(const node of searchIn){
        if(!node.Subs)
            continue
        if(subtitlesContainId(node.Subs, id))
            return true;
    }
    return false;
}

const timeViewMode = ref<'update'|'create'>('update')
function toggleTimeViewMode(){
    timeViewMode.value = timeViewMode.value == 'create' ? 'update' : 'create'
}

const { allowCopyEachPara } = useAllowCopy(data)

const focusImg = ref<string>();
const focusImgDesc = ref<string>();
const wikiViewScrollMemory = injectWikiViewScrollMemory()
const pop = injectPop()

// 词条举报
const reportOpen = ref<boolean>(false)
const reportWikiId = ref<number>(0)
const reportContent = ref<string>("")
const reportSubmitting = ref<boolean>(false)
function openReport(){
    reportWikiId.value = displayInfo.value?.WikiId || 0
    reportContent.value = ""
    reportOpen.value = true
}
async function submitReport(){
    if(!reportWikiId.value){
        pop.value.show("词条ID无效", "failed")
        return
    }
    if(!reportContent.value.trim()){
        pop.value.show("请填写举报内容", "failed")
        return
    }
    reportSubmitting.value = true
    const ok = await api.messages.comment.report(reportWikiId.value, reportContent.value.trim())
    reportSubmitting.value = false
    if(ok){
        reportOpen.value = false
        reportContent.value = ""
    }
}

// 词条违规提醒（管理/超管）
const remindOpen = ref<boolean>(false)
const remindWikiId = ref<number>(0)
const remindClause = ref<string>("")
const remindDescription = ref<string>("")
const remindHours = ref<number>(24)
const remindSubmitting = ref<boolean>(false)
const violation = ref<WikiViolationView | null>(null)

function openReminder(){
    remindWikiId.value = displayInfo.value?.WikiId || 0
    remindClause.value = ""
    remindDescription.value = ""
    remindHours.value = 24
    remindOpen.value = true
}
async function loadViolation(){
    const id = displayInfo.value?.WikiId || 0
    if(id <= 0){
        violation.value = null
        return
    }
    violation.value = await api.etc.wikiViolation.get(id) || null
}
async function submitReminder(){
    if(!remindWikiId.value){
        pop.value.show("词条ID无效", "failed")
        return
    }
    const hours = Number(remindHours.value)
    if(!remindDescription.value.trim()){
        pop.value.show("请填写描述", "failed")
        return
    }
    if(!Number.isInteger(hours) || hours < 1 || hours > 24){
        pop.value.show("修改时限须为1到24小时", "failed")
        return
    }
    remindSubmitting.value = true
    const ok = await api.etc.wikiViolation.set(
        remindWikiId.value,
        remindClause.value.trim(),
        remindDescription.value.trim(),
        hours
    )
    remindSubmitting.value = false
    if(ok){
        remindOpen.value = false
        await loadViolation()
    }
}

async function init(changedPathName?:boolean){
    titleTreeReady.value = false;
    currentUser.value = await iden.getIdentityInfo();
    if(data.value){
        data.value.Paras = []
    }
    await load();

    listenFootNoteJump();
    footNoteJumpCallBack.value = (top)=>{
        wikiViewArea.value?.scrollTo({top: top-150, behavior: 'smooth'})
    };

    await nextTick();
    clickFold = new TitleClickFold();
    titlesInContent = clickFold.listen(wikiViewArea.value);
    imgClickJump = new ImageClickJump((src, alt)=>{
        focusImg.value = src;
        focusImgDesc.value = alt
    });
    imgClickJump.listen(wikiViewArea.value);

    const commentTitle = document.getElementById(titleElementId(cmtTitleId) || "??");
    if(commentTitle)
        titlesInContent.push(commentTitle)

    viewAreaScrollHandler();
    wikiViewArea.value?.addEventListener('scroll', _e=>viewAreaScrollHandler(false));

    wikiLinkClick = new WikiLinkClick(
        (wikiPathName) => router.resolve({name:'viewWiki', params:{wikiPathName}}).href,
        (pathName, _name) => {
            pop.value.show(`${pathName} 暂不存在`, 'failed')
        }
    );
    wikiLinkClick.listen(wikiViewArea.value);

    const currentPathWithoutQuery = window.location.href.split('?')[0];
    samePageTitleLinkClick = new SamePageTitleLinkClick(
        currentPathWithoutQuery,
        (titleText) => moveToTitleByText(titleText)
    );

    if(props.viewCmt){
        moveToTitle(cmtTitleId)
        router.replace(jumpToViewWikiRoute(props.wikiPathName)) // 去除路径中的viewCmt标记（确保其一次性）
    }else if(changedPathName){
        wikiViewScrollMemory.read(props.wikiPathName, wikiViewArea.value)
        viewAreaScrollHandler(true)
    }

    await runPluginsByWiki(()=>wikiViewArea.value?.innerHTML)
    stickyContainTableRestrict()
    subtitlesClean()
    titleTreeReady.value = true;
    wikiLinkClick.listen(wikiViewArea.value);//再次转化链接，因为插件可能添加了新的段落
    samePageTitleLinkClick.listen(wikiViewArea.value);//开始监听“同页面跳转”
    startLazyImgWatcher();
    await renderWikiSpecialElements(wikiViewArea.value);

    const titleQuery = route.query['title'];
    if(typeof titleQuery === 'string' && titleQuery){
        moveToTitleByText(titleQuery);
        suppressScrollToTopOnTitleQueryClear = true;
        router.replace(jumpToViewWikiRoute(props.wikiPathName));
    }

    const paraQuery = route.query['para'];
    if(typeof paraQuery === 'string' && paraQuery){
        moveToParaByParaId(parseInt(paraQuery, 10));
        router.replace(jumpToViewWikiRoute(props.wikiPathName));
    }
}
onUnmounted(()=>{
    mainDivDisplayStore.resetToDefault()
    clickFold?.dispose();
    imgClickJump?.dispose();
    disposeFootNoteJump();
    swl?.stopListen();
    stopLazyImgWatcher();
    recoverTitle();
    document.removeEventListener('selectionchange', onSelectionChange);
    clearWikiSelection();
    //收起以停止 SideBar 的滑动监听，避免路由切换后残留全局监听
    aiChatSideBarRef.value?.fold();
})
</script>

<template>
<NotFoundPage v-if="wikiNotFound" />
<div v-else class="wikiViewFrame">
    <div v-if="touristDenied && displayInfo" class="deniedBox">
        <h2>{{ displayInfo.Title }}</h2>
        <div class="deniedText">该词条已被拥有者设置为「禁止游客观看」。</div>
        <div class="deniedText small">登录并成为正式成员后即可查看。</div>
        <div class="deniedBtns">
            <button class="confirm" @click="jumpToLogin()">去登录</button>
            <button class="ok" @click="jumpToRegister()">去注册</button>
        </div>
    </div>
    <div v-if="data && currentUser && displayInfo" class="wikiView"
        :class="{noCopy:data.OwnerId !== currentUser.Id && displayInfo.AllowCopy !== 1}" ref="wikiViewArea">
        <div class="invisible" v-html="styles"></div>
        <div class="invisible" ref="preScripts"></div>
        <div v-if="violation && violation.HasViolation" class="violationBanner">
            <div class="violationMain">
                该词条已违规<span v-if="violation.Clause">，违反了“{{ violation.Clause }}”</span>，具体原因为“{{ violation.Description }}”，修改时限为{{ violation.Hours }}小时，请您尽快更改，超过时限未更改词条将被隐藏。
            </div>
            <div v-if="violation.Status==='review'" class="violationSub">词条已提交修改，等待管理员审核。</div>
            <div v-else-if="violation.Status==='hidden'" class="violationSub">已超过修改时限，词条已被隐藏。</div>
            <div class="violationDeadline">整改截止：{{ violation.Deadline }}<span v-if="violation.Status!=='hidden'">（剩余 {{ violation.RemainingHours }} 小时）</span></div>
        </div>
        <div class="titleRow">
            <div class="titleActions">
                <button v-if="currentUser.Type >= UserType.Member" class="reportBtn" @click="openReport">举报</button>
                <button v-if="currentUser.Type >= UserType.Admin" class="remindBtn" @click="openReminder">提醒</button>
            </div>
            <div class="masterTitle">
                {{data.Title}}
            </div>
        </div>

        <div v-if="reportOpen" class="reportMask" @click.self="reportOpen=false">
            <div class="reportBox">
                <h2>举报词条</h2>
                <div class="reportField">
                    <label>请输入词条ID</label>
                    <input v-model.number="reportWikiId" type="number" readonly />
                </div>
                <div class="reportField">
                    <label>请输入具体举报内容</label>
                    <textarea v-model="reportContent" maxlength="256" rows="5"
                        placeholder="请说明要举报的具体问题，如哪一段内容违规、错误在哪"></textarea>
                    <div class="counter">{{ reportContent.length }}/256</div>
                </div>
                <div class="reportBtns">
                    <button class="ok" :disabled="reportSubmitting" @click="submitReport">提交举报</button>
                    <button class="cancel" @click="reportOpen=false">取消</button>
                </div>
                <div class="reportTip">提交后会给本站所有管理员与超管发送通知。</div>
            </div>
        </div>
        <div v-if="remindOpen" class="reportMask" @click.self="remindOpen=false">
            <div class="reportBox">
                <h2>词条违规提醒</h2>
                <div class="reportField">
                    <label>词条ID</label>
                    <input v-model.number="remindWikiId" type="number" readonly />
                </div>
                <div class="reportField">
                    <label>违反规则条款（选填）</label>
                    <input v-model="remindClause" maxlength="100" placeholder="例如：第十条 禁止发布不实信息" />
                </div>
                <div class="reportField">
                    <label>描述</label>
                    <textarea v-model="remindDescription" maxlength="200" rows="4"
                        placeholder="请说明具体的违规问题"></textarea>
                    <div class="counter">{{ remindDescription.length }}/200</div>
                </div>
                <div class="reportField">
                    <label>修改时限（小时，最多24小时）</label>
                    <input v-model.number="remindHours" type="number" min="1" max="24" />
                </div>
                <div class="reportBtns">
                    <button class="remindOk" :disabled="remindSubmitting" @click="submitReminder">发送提醒</button>
                    <button class="cancel" @click="remindOpen=false">取消</button>
                </div>
                <div class="reportTip">发送后词条拥有者会收到站内通知。</div>
            </div>
        </div>
        <PolysemySelector :description="displayInfo.Description" :items="displayInfo.PolysemyItems"></PolysemySelector>
        <div class="info" v-if="displayInfo">
            <div class="owner">
                所有者<img :src="displayInfo.UserAvtSrc || userDefaultAvatar" :alt="displayInfo.UserName+' 头像'" class="smallAvatar"/>
                <span v-if="!displayInfo.OwnerDeactivated" class="ownerName" @click="jumpToUserCenter(displayInfo?.UserName||'??')">{{ displayInfo.UserName }}</span>
                <span v-else class="ownerName ownerDeactivated">该用户已注销</span>
                <div class="updateTime">
                    <span v-if="timeViewMode=='update'">更新于 {{ data.Update }}</span>
                    <span v-else>创建于 {{ displayInfo.Created }}</span>
                    <span class="timeSwitchMark" @click="toggleTimeViewMode">⇄</span>
                </div>
                <div class="groupLabels">
                    <div v-for="label in displayInfo.UserGroupLabels" @click="jumpToUserGroup(label.Id)">
                        {{ label.Name }}
                    </div>
                </div>
            </div>
            <div class="btns">
                <div class="btns-main">
                    <Functions :button="{text:'历史', class:'minor'}" :entry-size="46" :entry-size-y="36.5">
                        <RouterLink :to="jumpToDiffContentHistoryForWikiRoute(wikiPathName)" target="_blank">
                            <button class="minor">编辑历史</button>
                        </RouterLink>
                        <RouterLink :to="jumpToWikiOpRecordRoute(displayInfo.WikiId)" target="_blank">
                            <button class="minor">操作记录</button>
                        </RouterLink>
                    </Functions>
                    <button v-if="displayInfo.CurrentUserAccess" @click="jumpToWikiEdit(wikiPathName)">设置</button>
                    <button v-if="displayInfo.CurrentUserAccess" @click="jumpToWikiContentEdit(wikiPathName)">编辑</button>
                </div>
                <!-- 禁止游客观看：词条拥有者或管理员可设置 -->
                <button v-if="canManageWiki" class="denyTouristBtn" :class="{denying: displayInfo.DenyTouristView}" @click="toggleDenyTouristView">
                    {{ displayInfo.DenyTouristView ? '允许游客观看' : '禁止游客观看' }}
                </button>
                <!-- 词条编号：仅管理员/超管可见 -->
                <div class="wikiId" v-if="currentUser.Type >= UserType.Admin">词条ID：{{ displayInfo.WikiId }}</div>
                
                <LongPress v-if="currentUser.Type >= UserType.Admin" :reached="toggleSealed">
                    {{ displayInfo.Sealed ? '解除隐藏': '隐藏词条'}}
                </LongPress>
            </div>
        </div>
        <div v-if="displayInfo.Sealed" class="sealed">该词条已被隐藏</div>
        <div class="paras" ref="parasArea">
            <div v-for="p, idx in data.Paras" class="para" :class="{allowCopy: allowCopyEachPara.at(idx), textPara: p.ParaType==WikiParaType.Text}" :data-para-index="idx + 1">
                <div v-if="p.ParaType==WikiParaType.Carousel || p.ParaType==WikiParaType.Text || p.ParaType==WikiParaType.Table">
                    <h1 :id="titleElementId(p.TitleId)" :class="[paraTitleHiddenClass(p.Title)]">
                        <span v-html="sanitizeWikiHtml(p.Title)" class="paraTitleText"></span>
                        <div class="paraTitleSep"></div>
                        <div v-if="p.ParaType == WikiParaType.Table && p.IsFromFile" class="editBtn">
                            <a :href="fileDownloadLink(p.UnderlyingId)">下载</a>
                        </div>
                        <div v-if="p.Title" class="editBtn" @click.stop="copyTitleUrl(p)">
                            <img src="@/assets/link.svg" alt="复制链接" class="linkIcon" :class="imgClickJumpExcludeClassName"/>
                        </div>
                        <RouterLink v-if="p.HistoryViewable" class="editBtn" :to="jumpToViewParaRawContentRoute(p.ParaId)" target="_blank">源码</RouterLink>
                        <RouterLink v-if="p.HistoryViewable" class="editBtn" :to="jumpToDiffContentHistoryRoute(diffContentTypeFromParaType(p.ParaType),p.UnderlyingId)" target="_blank">历史</RouterLink>
                        <div v-if="p.Editable && displayInfo.CurrentUserAccess" class="editBtn" @click.stop="enterEdit(p.ParaType,p.UnderlyingId)">编辑</div>
                    </h1>
                    <div v-if="p.ParaType===WikiParaType.Carousel" class="indent">
                        <WikiCarousel :value="p.Content || ''"/>
                    </div>
                    <div v-else class="indent textOrTableContent" v-html="sanitizeWikiHtml(p.Content)">
                    </div>
                </div>
                <div v-if="p.ParaType==WikiParaType.File && p.Content">
                    <div v-if="canDisplayAsImage(p.Content, p.Bytes)" class="imgPara">
                        <img :src="p.Content" :alt="p.Title" loading="lazy"/>
                        <div>{{ p.Title }}</div>
                    </div>
                    <div v-else-if="getFileType(p.Content)=='audio'">
                        <audio :src="p.Content" controls loading="lazy" ></audio>
                    </div>
                    <div v-else-if="getFileType(p.Content)=='video'">
                        <video :src="p.Content" controls loading="lazy" ></video>
                    </div>
                    <div v-else class="filePara">
                        <span class="fileHint">点击查看：</span>
                        <a :href="p.Content" target="_blank" rel="noopener noreferrer">{{ p.Title }}</a>
                    </div>
                </div>
            </div>
        </div>
        <div class="refbodies" v-if="data.FootNotes.length>0">
            <div v-for="f in data.FootNotes" v-html="sanitizeWikiHtml(f)">
            </div>
        </div>
        <div class="invisible" ref="postScripts"></div>
        <div class="copyrightNotice">
            词条作者不另外说明的情况下保留所有权利，未经作者允许请勿转载、使用、改编
        </div>
        <div v-show="recommendsAny">
            <h1 class="smaller-h1"><div class="paraTitleSep"></div>相关内容<div class="paraTitleSep"></div></h1>
            <Recommends v-if="recommendsLoaded" :path-name="wikiPathName" @has-content="x=>recommendsAny=x"></Recommends>
        </div>
        <h1 class="smaller-h1" :id="titleElementId(cmtTitleId)"><div class="paraTitleSep"></div>评论区<div class="paraTitleSep"></div></h1>
        <div class="comments" :class="{commentsNotLoaded: !commentsLoaded}">
            <Comment v-if="commentsLoaded && data" :obj-id="data?.Id" :type="CommentTargetType.Wiki"></Comment>
            <div v-else style="text-align: center;color:gray">(请继续上滑加载评论区)</div>
        </div>
    </div>
    <div class="wikiView" v-else-if="!touristDenied">
        <Loading></Loading>
    </div>

    <div class="cover" :class="{folded:subtitlesFolded}" @click="toggleSubtitlesSidebarFolded('fold')">

    </div>
    <div class="subTitles" :class="{folded:subtitlesFolded}" ref="subTitles">
        <TitleTree v-if="data && titleTreeReady" :title-tree="data?.SubTitles" 
        :isMaster="true" @click-title="moveToTitle" ref="titles"></TitleTree>
        <Loading v-else-if="!touristDenied"></Loading>
    </div>
    <div class="subTitlesFoldBtn" @click="()=>toggleSubtitlesSidebarFolded()">
        <div></div>
    </div>
    <div class="bodyFindFoldBtn" @click="toggleBodyFind" title="正文内搜索">
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round">
            <circle cx="11" cy="11" r="7"></circle>
            <line x1="16.5" y1="16.5" x2="21" y2="21"></line>
        </svg>
    </div>
    <div class="aiChatFoldBtn" @click="toggleAiChatSidebar">
        <div></div>
    </div>
    <SideBar ref="aiChatSideBar" @extend="onAiChatSidebarExtend" @fold="onAiChatSidebarFold" :shrink-way="'v-show'">
        <AiChatPanel :ready="aiChatReady" :current-wiki-item-id="displayInfo?.WikiId"
            :selected-text="selectedWikiText" :selected-para-indexes="selectedParaIndexes"
            @clear-selection="clearWikiSelection" />
    </SideBar>
    <WikiBodyFind ref="bodyFind" :root-el="parasArea" :scroll-el="wikiViewArea" />

    <ImageFocusView v-if="focusImg" :img-src="focusImg" :desc="focusImgDesc" 
        :close="()=>{focusImg=undefined;focusImgDesc=undefined}">
    </ImageFocusView>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.groupLabels{
    display: flex;
    flex-wrap: wrap;
    gap: 3px;
    margin-top: 6px;
    div{
        white-space: nowrap;
        padding: 2px 4px 2px 4px;
        border-radius: 1000px;
        font-size: 14px;
        background-color: rgb(72, 180, 26);
        color: white;
        cursor: pointer;
        &:hover{
            background-color: green;
        }
    }
}
.pageNotFound{
    height: globalValues.$body-height;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    text-align: center;
    h1{
        font-size: 28px;
        margin: 0 0 12px;
        color: #475569;
    }
    .pageNotFoundHint{
        color: #94a3b8;
        font-size: 15px;
        margin-bottom: 14px;
    }
    .pageNotFoundLink{
        color: #409eff;
        font-size: 14px;
    }
}
.wikiViewFrame{
    height: globalValues.$body-height;
    display: flex;
    gap:20px;
}
.subTitles{
    width: 180px;
    height:100%;
    overflow-y: auto;
    overflow-x: hidden;
    flex-shrink: 0;
    position: relative;
    transition: 0.3s;
    box-sizing: border-box;
    padding: 20px 0px 20px 0px;
    margin-right: 20px;
}
.subTitlesFoldBtn{
    position: fixed;
    bottom: 15px;
    right: 15px;
    width: 30px;
    height: 30px;
    background-color: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 5px;
    cursor: pointer;
    text-align: center;
    display: none;
    box-shadow: 0px 0px 3px 0px rgba(0,0,0,0.3);
    div{
        width: 100%;
        height: 100%;
        mask-image: url('@/assets/menu.svg');
        mask-repeat: no-repeat;
        mask-size: contain;
        background-color: var(--text-primary);
    }
}
.bodyFindFoldBtn{
    position: fixed;
    bottom: 137px;
    right: 15px;
    width: 40px;
    height: 40px;
    background-color: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 5px;
    cursor: pointer;
    text-align: center;
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-primary);
    box-shadow: 0px 0px 3px 0px rgba(0,0,0,0.3);
    &:hover{
        background-color: var(--bg-hover);
    }
}
.aiChatFoldBtn{
    position: fixed;
    bottom: 89px;
    right: 15px;
    width: 40px;
    height: 40px;
    background-color: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 5px;
    cursor: pointer;
    text-align: center;
    box-shadow: 0px 0px 3px 0px rgba(0,0,0,0.3);
    div{
        width: 100%;
        height: 100%;
        background-image: url('@/assets/aiFunction.svg');
        background-size: contain;
        background-position: center center;
        filter: brightness(0);
    }
    &:hover{
        background-color: var(--bg-hover);
    }
}
[data-theme="dark"] .aiChatFoldBtn div{
    filter: brightness(1) invert(0.85);
}
.cover{
    z-index: 100;
    display: none;
}
.wikiView{
    // max-width: 900px;
    position: relative;
    height:100%;
    flex-grow: 1;
    overflow-y: auto;
    overflow-x: hidden;

    margin-right: -220px;
    padding-right: 220px;
    padding-left: 10px;
}
.wikiView.noCopy .para{
    user-select: none;
    &.allowCopy{
        user-select: auto
    }
}
.para-jump-target{
    background-color: #fff3bf;
    border-radius: 6px;
    transition: background-color 0.5s;
}
.wikiView>*{
    max-width: 1100px;
    margin-left: auto;
    margin-right: auto;
}

.info{
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-top: 20px;
    .owner{
        font-size: 16px;
        color: #666;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
        img{
            margin: 0px 5px 0px 5px;
            vertical-align: bottom;
        }
        .ownerName{
            cursor: pointer;
            &:hover{
                text-decoration: underline;
            }
        }
    }
    .updateTime{
        margin-top: 6px;
        .timeSwitchMark{
            cursor: pointer;
            user-select: none;
            color: #aaa;
            font-size: 14px;
            margin-left: 5px;
            &:hover{
                text-decoration: underline;
            }
        }
    }
}
.btns{
    display: flex;
    flex-direction: column;
    gap: 2px;
    flex-shrink: 0;
    .btns-main{
        display: flex;
    }
    .wikiId{
        font-size: 12px;
        line-height: 1.3;
        color: #94a3b8;
        text-align: right;
        user-select: text;
    }
}
.denyTouristBtn{
    font-size: 12px;
    padding: 2px 8px;
    border-radius: 6px;
    border: 1px solid #cbd5e1;
    background-color: #f8fafc;
    color: #475569;
    cursor: pointer;
    &:hover{
        background-color: #e2e8f0;
        color: #0f172a;
    }
    &.denying{
        border-color: #fca5a5;
        background-color: #fef2f2;
        color: #b91c1c;
    }
}
.deniedBox{
    flex: 1;
    height: 100%;
    display: flex;
    flex-direction: column;
    justify-content: center;
    align-items: center;
    text-align: center;
    padding: 0 24px;
    box-sizing: border-box;
    h2{
        margin: 0 0 16px;
        font-size: 26px;
    }
    .deniedText{
        color: #475569;
        margin-bottom: 6px;
        font-size: 15px;
    }
    .small{
        font-size: 13px;
        color: #94a3b8;
    }
    .deniedBtns{
        margin-top: 22px;
        display: flex;
        justify-content: center;
        gap: 12px;
    }
}
.ownerDeactivated{
    color: #94a3b8;
    cursor: default;
}
.titleRow{
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 12px;
}
.reportBtn{
    font-size: 13px;
    color: #b45309;
    background-color: #fef3c7;
    border: 1px solid #fcd34d;
    border-radius: 6px;
    padding: 3px 10px;
    cursor: pointer;
    &:hover{
        background-color: #fde68a;
        color: #92400e;
    }
}
.violationBanner{
    margin: 10px auto 18px;
    max-width: 860px;
    padding: 12px 16px;
    border: 1px solid #fca5a5;
    background-color: #fef2f2;
    border-radius: 8px;
    color: #991b1b;
    font-size: 14px;
    line-height: 1.7;
}
.violationMain{
    font-weight: 600;
}
.violationSub{
    margin-top: 6px;
    color: #b91c1c;
}
.violationDeadline{
    margin-top: 4px;
    font-size: 13px;
    color: #7f1d1d;
}
.titleActions{
    display: flex;
    flex-direction: column;
    align-items: stretch;
    gap: 6px;
}
.remindBtn{
    font-size: 13px;
    color: #15803d;
    background-color: #f0fdf4;
    border: 1px solid #86efac;
    border-radius: 6px;
    padding: 3px 10px;
    cursor: pointer;
    &:hover{
        background-color: #dcfce7;
    }
}
.reportMask{
    position: fixed;
    inset: 0;
    background-color: rgba(0,0,0,0.45);
    display: flex;
    justify-content: center;
    align-items: center;
    z-index: 120;
}
.reportBox{
    width: 460px;
    max-width: 92vw;
    background-color: white;
    border-radius: 10px;
    padding: 18px 20px;
    box-shadow: 0 10px 30px rgba(0,0,0,0.2);
    h2{
        margin: 0 0 12px;
        font-size: 18px;
        text-align: center;
    }
}
.reportField{
    display: flex;
    flex-direction: column;
    gap: 6px;
    margin-bottom: 14px;
    label{
        font-size: 14px;
        color: #333;
    }
    input, textarea{
        width: 100%;
        box-sizing: border-box;
        padding: 8px 10px;
        border: 1px solid #dcdfe6;
        border-radius: 6px;
        font-size: 14px;
        &.input{
            background-color: white;
        }
    }
    input[readonly]{
        background-color: #f3f4f6;
        color: #4b5563;
    }
}
.counter{
    align-self: flex-end;
    font-size: 12px;
    color: #9ca3af;
}
.reportBtns{
    display: flex;
    justify-content: center;
    gap: 12px;
}
.remindOk{
    padding: 6px 16px;
    border-radius: 6px;
    border: 1px solid #86efac;
    background-color: #f0fdf4;
    color: #15803d;
    font-weight: bold;
    cursor: pointer;
}
.reportTip{
    margin-top: 10px;
    font-size: 12px;
    color: #9ca3af;
    text-align: center;
}
.sealed{
    color:red;
    font-weight: bold;
    margin-top: 5px;
    text-align: center;
}

@media screen and (max-width: 500px){
    .info .owner{
        font-size: 14px;
    }
}

@media screen and (max-width: 1000px){
    .wikiView{
        margin-right: 0px;
        padding-right: 10px;
    }
    .wikiViewFrame{
        gap: 0px; 
        // 该元素是横向 flex，sidebarOuter 元素也占一个位置，导致右侧出现异常 padding（其实是 gap），此处清空该 gap
    }
    .subTitles{
        position: fixed;
        right: 0px;
        bottom: 0px;
        height: unset;
        top: globalValues.$topbar-height;
        border-top: 1px solid #ddd;
        padding-top: 20px;
        box-shadow: 0px 0px 12px 0px black;
        margin-right: 0px;
        z-index: 950;
        background-color: white;
    }
    .subTitles.folded{
        right: -180px;
        box-shadow: none;
    }
    .subTitlesFoldBtn{
        display: block;
        bottom: 54px;
    }
    .aiChatFoldBtn{
        width: 30px;
        height: 30px;
        //目录按钮正上方：54 + 30(目录按钮高) + 8(间距)
        bottom: 127px;
    }
    .bodyFindFoldBtn{
        width: 30px;
        height: 30px;
        //AI 按钮正上方：127 + 30(AI按钮高) + 8(间距)
        bottom: 165px;
    }

    .cover{
        display: block;
        background-color: black;
        opacity: 0.4;
        position: fixed;
        left: 0px;
        right: 0px;
        bottom: 0px;
        top: 0px;
    }
    .cover.folded{
        display: none;
    }
}

.copyrightNotice{
    color:gray;
    text-align: center;
    margin-top: 20px;
    margin-bottom: 40px;
    font-size: 14px;
}
.comments{
    margin-top: 10px;
    margin-bottom: 40px;
}
.commentsNotLoaded{
    margin-bottom: 100vh;
}
</style>