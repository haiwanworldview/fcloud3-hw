<script setup lang="ts">
import foldImg from '@/assets/fold.svg';
import { useRouter } from 'vue-router';
import { TopbarModel, TopbarModelItem } from './topbarModel';
import { onMounted, onUnmounted, ref, watch } from 'vue';
import { SwipeListener } from '@/utils/eventListeners/swipeListener'
import { useMessageRoutesJump } from '@/pages/Message/routes/routesJump';
import { useNotifCountStore } from '@/utils/globalStores/notifCount';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { injectApi } from '@/provides';
import { storeToRefs } from 'pinia';
import { UserType } from '@/models/identities/user';

const router = useRouter();
const api = injectApi();
const idenStore = useIdentityInfoStore();
const { unreadNotifCount } = storeToRefs(useNotifCountStore())
const { jumpToNotifs } = useMessageRoutesJump();
const privateUnread = ref(0);
const groupUnread = ref(0);
let unreadTimer: number | undefined;

function badgeText(count: number) {
    return count > 9 ? '9+' : String(count);
}
function subItemUnread(title: string) {
    if (title === '私聊')
        return privateUnread.value;
    if (title === '组内群发')
        return groupUnread.value;
    return 0;
}
function topItemUnread(item: TopbarModelItem) {
    return item.Title === '用户' ? privateUnread.value + groupUnread.value : 0;
}
async function refreshChatUnread() {
    if (idenStore.iden.Id <= 0 || idenStore.iden.Type < UserType.Member) {
        privateUnread.value = 0;
        groupUnread.value = 0;
        return;
    }
    try {
        const [privateCount, groupCount] = await Promise.all([
            api.messages.chat.unreadCount(),
            api.messages.groupChat.unreadCount()
        ]);
        privateUnread.value = privateCount ?? 0;
        groupUnread.value = groupCount ?? 0;
    } catch {
        // 侧栏计数失败不影响其他功能，下一轮轮询会重试
    }
}
onMounted(() => {
    window.setTimeout(() => { void refreshChatUnread(); }, 1000);
    unreadTimer = window.setInterval(() => {
        if (!document.hidden)
            void refreshChatUnread();
    }, 10000);
});
onUnmounted(() => {
    if (unreadTimer)
        window.clearInterval(unreadTimer);
});
watch([() => idenStore.iden.Id, () => idenStore.iden.Type], () => { void refreshChatUnread(); });
const props = defineProps<{
    data: TopbarModel
}>();
function navigate(link: string){
    if(/^https?:\/\//i.test(link))
        window.open(link, '_blank', 'noopener,noreferrer');
    else
        router.push(link);
}
function clickHandler(item: TopbarModelItem){
    if(item.SubItems){
        const willOpen = activeItemTitle.value !== item.Title;
        props.data.Items.forEach(i=>{
            i.IsActive = false;
        });
        activeItemTitle.value = willOpen ? item.Title : null;
        item.IsActive = willOpen;
        return;
    }
    if(item.Link){
        navigate(item.Link);
        folded.value = true;
    }
}

const folded = ref<boolean>(true);
const activeItemTitle = ref<string | null>(null);
function toggleFold(force:"fold"|"extend"|"toggle"= "toggle"){
    if(force=="toggle"){
        folded.value = !folded.value;
    }
    else if(force=="fold"){
        folded.value = true;
    }
    else if(force=="extend"){
        folded.value = false;
    }
    if(!folded.value){
        props.data.Items.forEach(i=>{
            i.IsActive = false;
        });
        activeItemTitle.value = null;
        swl = new SwipeListener((n)=>{
            if(n=="right"){
                toggleFold('fold');
            }
        },"hor",100)
        swl.startListen()
    }
    else{
        swl?.stopListen()
        swl = undefined;
    }
}
defineExpose({
    toggleFold
});

let swl: SwipeListener|undefined
</script>

<template>
<div class="topbarBodyVertical" :class="{folded}">
    <div v-for="i in data.Items" class="topbarItem">
        <div class="topbarText" @click="clickHandler(i)">
            <span>{{ i.Title }}</span>
            <span v-if="topItemUnread(i) > 0" class="topbarUnreadBadge">{{ badgeText(topItemUnread(i)) }}</span>
            <img v-show="i.SubItems" :src="foldImg" :class="{activeSubFoldImg:i.IsActive}"/>
        </div>
        <div v-if="i.SubItems && (i.IsActive || activeItemTitle === i.Title)" class="topbarSubItemList">
            <div v-for="si in i.SubItems" @click="navigate(si.Link);toggleFold('fold')">
                <span>{{ si.Title }}</span>
                <span v-if="subItemUnread(si.Title) > 0" class="subUnreadBadge">{{ badgeText(subItemUnread(si.Title)) }}</span>
            </div>
        </div>
    </div>
    <div class="topbarItem">
        <div class="topbarText" @click="jumpToNotifs">通知消息</div>
        <div v-show="unreadNotifCount>0" class="notifExists"></div>
    </div>
</div>
<div class="cover" :class="{folded}" @click="toggleFold('fold')">

</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

$topbar-body-vert-width: 200px;
.notifExists{
    position: absolute;
    top: 50%;
    right: 16px;
    transform: translateY(-50%);
    background-color: #ef4444;
    height: 8px;
    width: 8px;
    border-radius: 1000px;
}
.topbarBodyVertical{
    position: fixed;
    top: 0px;
    right: 0px;
    height: 100vh;
    height: 100dvh;
    width: $topbar-body-vert-width;
    box-sizing: border-box;
    overflow-x: hidden;
    overflow-y: auto;
    overscroll-behavior: contain;
    -webkit-overflow-scrolling: touch;
    transition: 0.3s;
    box-shadow: gv.$shadow-lg;
    background-color: gv.$white;
    z-index: 960;
    padding-top: gv.$topbar-height + 12px;
    padding-bottom: calc(24px + env(safe-area-inset-bottom));
    display: flex;
    flex-direction: column;
    user-select: none;
}
.topbarBodyVertical.folded{
    right: - $topbar-body-vert-width;
    box-shadow: none;
}
.topbarText{
    display: flex;
    justify-content: space-between;
    align-items: center;
    > span:first-child{
        flex: 1;
        min-width: 0;
    }
    img{
        width: 14px;
        height: 14px;
        transform: rotate(-90deg);
        object-fit: contain;
        transition: 0.2s;
    }
    img.activeSubFoldImg{
        transform: rotate(0deg);
    }
}
.topbarUnreadBadge,
.subUnreadBadge{
    display: inline-flex;
    min-width: 18px;
    height: 18px;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    padding: 0 5px;
    border-radius: 9px;
    background: #ef4444;
    color: #fff;
    font-size: 11px;
    font-weight: 600;
    line-height: 1;
}
.topbarUnreadBadge{
    margin-right: 8px;
}
.topbarItem{
    position: relative;
    flex-shrink: 0;
    padding: 12px 16px;
    font-size: 16px;
    border-top: 1px solid gv.$slate-100;
    color: gv.$slate-700;
    cursor: pointer;
    transition: 0.15s;
    &:hover{
        background-color: gv.$blue-50;
    }
}
.topbarSubItemList{
    font-size: 14px;
    margin: 8px 0px 0px 8px;
    div{
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
        border-top: 1px solid gv.$slate-100;
        padding: 10px 12px;
        color: gv.$slate-500;
        border-radius: gv.$radius-sm;
        transition: 0.15s;
        &:hover{
            background-color: gv.$blue-50;
            color: gv.$blue-600;
        }
    }
}
.cover{
    position: fixed;
    left: 0px;
    right: 0px;
    top: 0px;
    bottom: 0px;
    transition: 0.3s;
    background-color: black;
    opacity: 0;
    z-index: 800;
}
.cover.folded{
    left: 100vw;
}
</style>