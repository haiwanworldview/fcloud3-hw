<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch } from 'vue';
import { NotifViewItem, NotifType } from '@/models/messages/notification';
import { injectApi } from '@/provides';
import Loading from '@/components/Loading.vue';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { useNotifCountStore } from '@/utils/globalStores/notifCount';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useWikiParsingRoutesJump } from '../WikiParsing/routes/routesJump';
import { useIdentityRoutesJump } from '../Identities/routes/routesJump';
import { useRouter } from 'vue-router';
import { useMessageRoutesJump } from './routes/routesJump';

const api = injectApi();
const router = useRouter();
const notifs = ref<NotifViewItem[]>([])
const loaded = ref(false);
const totalCount = ref(0);
const notifCountStore = useNotifCountStore();
const {jumpToViewWikiCmt} = useWikiParsingRoutesJump();
const {jumpToUserGroup} = useIdentityRoutesJump();
const {jumpToChat, jumpToGroupChat} = useMessageRoutesJump();
const idenStore = useIdentityInfoStore();

let loading = false;
async function load(initial = false){
    if(loading)
        return;
    if(idenStore.iden.Id <= 0)
        return;
    loading = true;
    const res = await api.messages.notification.get(notifs.value.length);
    loading = false;
    if(res){
        totalCount.value = res.TotalCount;
        notifs.value.push(...res.Items);
        loaded.value = true;
        if(initial){
            //顶栏红点总数以服务端 Count 为准，不能用当前页里的未读数覆盖，
            //否则多页未读时红点会被压低、轮询后又恢复，表现为红点乱跳
            notifCountStore.enforceRefresh();
        }
    }
}
async function markRead(id:number|"all", then?:()=>void) {
    const res = await api.messages.notification.markRead(id);
    if(res){
        if(id == 'all')
        {
            notifs.value.forEach(n=>n.Read=true);
            notifCountStore.readAll()
        }
        else{
            const target = notifs.value.find(x=>x.Id==id);
            if(target){
                target.Read = true;
                notifCountStore.readOne();
            }
        }
        if(then){
            then()
        }
    }
}
async function reloadNotifs(){
    notifs.value = [];
    totalCount.value = 0;
    loaded.value = false;
    await load(true);
}
async function answerJoin(n:NotifViewItem, accept:boolean){
    const res = await api.identites.userGroup.answerJoinRequest(n.Id, accept);
    if(res){
        await reloadNotifs();
    }
}
async function answerMember(n:NotifViewItem, accept:boolean){
    const res = await api.identites.user.answerMemberRequest(n.Id, accept);
    if(res){
        await reloadNotifs();
    }
}
async function answerRecentActivity(n:NotifViewItem, accept:boolean){
    const res = await api.messages.opRecord.answerViewRequest(n.Id, accept);
    if(res){
        await reloadNotifs();
    }
}
async function answerViolation(n:NotifViewItem, accept:boolean){
    const res = await api.etc.wikiViolation.answer(n.Id, accept);
    if(res){
        await reloadNotifs();
    }
}
function jumpToAdminPanel(){
    router.push('/AdminPanel');
}
async function jumpToWiki(id:number){
    const info = await api.wiki.wikiItem.getInfoById(id);
    if(info){
        jumpToViewWikiCmt(info.UrlPathName);
    }
}

// 身份异步获取：就绪后再拉一次通知
watch(()=>idenStore.iden.Id, (id)=>{
    if(id > 0 && !loaded.value)
        load(true);
})

onMounted(async()=>{
    setTitleTo('通知消息')
    await load(true);
})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
    <h1>
        通知消息
        <button v-if="notifs.some(x=>!x.Read)" @click="markRead('all')">全部设为已读</button>
    </h1>
    <div v-if="loaded" class="notifs">
        <div v-for="n in notifs" class="n">
            <div v-if="n.Type == NotifType.CommentWiki">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                评论了你的词条
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                <span class="cmt">"{{ n.P2T }}"</span>
            </div>
            <div v-else-if="n.Type == NotifType.CommentWikiReply">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                回复了你在“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”下的评论“
                <span class="cmt">"{{ n.P2T }}"</span>
                ”
            </div>
            <div v-else-if="n.Type == NotifType.CommentMention">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                在词条“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”的评论中@了你
                <span class="cmt">"{{ n.P2T }}"</span>
            </div>
            <div v-else-if="n.Type == NotifType.WikiReport">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                举报了词条“<span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span>”<span class="idTag">（ID:{{ n.P1 }}）</span>
                <div class="report">举报内容：<span class="cmt">{{ n.P2T }}</span></div>
            </div>
            <div v-else-if="n.Type == NotifType.WikiReminder">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                提醒：您的词条“<span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span>”<span class="idTag">（ID:{{ n.P1 }}）</span>
                已违规，{{ n.P2T }}
            </div>
            <div v-else-if="n.Type == NotifType.CommentReport">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                举报了词条“<span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span>”<span class="idTag">（ID:{{ n.P1 }}）</span>
                下的评论
                <div class="report">举报详情：<span class="cmt">{{ n.P2T }}</span></div>
            </div>
            <div v-else-if="n.Type == NotifType.ViolationReview">
                词条“<span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span>”<span class="idTag">（ID:{{ n.P1 }}）</span>
                已被修改，请确认违规是否已消除。
                <div v-if="n.CanAnswer" class="answerBar">
                    <button class="agreeBtn" @click="answerViolation(n, true)">消除</button>
                    <button class="rejectBtn" @click="answerViolation(n, false)">退回重新更改</button>
                </div>
            </div>
            <div v-else-if="n.Type == NotifType.ViolationResult">
                你对词条“<span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToWiki(n.P1))">{{ n.P1T }}</span>”<span class="idTag">（ID:{{ n.P1 }}）</span>
                的违规整改
                <span v-if="n.P2===1" class="agreeText">已消除</span>
                <span v-else class="rejectText">已被退回，请继续修改</span>
            </div>
            <div v-else-if="n.Type == NotifType.PasswordReset" class="highRisk">
                <span class="hrAction">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.HighRiskAction" class="highRisk">
                <template v-if="n.P1 === 2 || n.P1 === 5">
                    <span class="hrAction">{{ n.P1T }}</span>
                </template>
                <template v-else>
                    <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                    <span class="hrAction">{{ n.P1T }}</span>
                    <span v-if="n.P2T" class="wikiTitle">“{{ n.P2T }}”</span><span v-if="n.P2" class="idTag">（ID:{{ n.P2 }}）</span>
                </template>
            </div>
            <div v-else-if="n.Type == NotifType.UserGroupInvite">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                邀请你加入“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToUserGroup(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”用户组
            </div>
            <div v-else-if="n.Type == NotifType.GroupJoinRequest">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                申请加入“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToUserGroup(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”用户组
                <div v-if="n.CanAnswer" class="answerBar">
                    <button class="agreeBtn" @click="answerJoin(n, true)">同意</button>
                    <button class="rejectBtn" @click="answerJoin(n, false)">拒绝</button>
                </div>
                <span v-else class="pendingHint">待组长审核</span>
            </div>
            <div v-else-if="n.Type == NotifType.MemberApply">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                申请成为会员
                <div v-if="n.CanAnswer" class="answerBar">
                    <button class="agreeBtn" @click="answerMember(n, true)">同意</button>
                    <button class="rejectBtn" @click="answerMember(n, false)">拒绝</button>
                </div>
                <span v-else class="pendingHint">待超管审核</span>
            </div>
            <div v-else-if="n.Type == NotifType.GroupJoinResult">
                你申请加入“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToUserGroup(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”用户组的请求
                <span :class="n.P2===1 ? 'agreeText' : 'rejectText'">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.PrivateChat">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                给你发来私聊消息
                <span class="cmt">“{{ n.P2T }}”</span>
                <span class="wikiTitle" style="margin-left:8px" @click="markRead(n.Id, ()=>jumpToChat(n.P1))">查看私聊</span>
            </div>
            <div v-else-if="n.Type == NotifType.ChatReport">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                提交了聊天举报，请核实
                <div class="report">{{ n.P2T }}</div>
                <span class="wikiTitle" @click="markRead(n.Id, jumpToAdminPanel)">去管理面板核实</span>
            </div>
            <div v-else-if="n.Type == NotifType.ChatReportResult">
                你的聊天举报（记录ID:{{ n.P1 }}）处理结果：
                <span :class="n.P2===1 ? 'agreeText' : 'rejectText'">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.ChatPunishment">
                你因聊天内容违规受到处罚：
                <span class="rejectText">{{ n.P1T }}</span>
                <span v-if="n.P2T" class="idTag">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.ChatUnmute">
                <span class="agreeText">{{ n.P1T }}</span>
                <span v-if="n.P2T" class="idTag">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.GroupChat">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                在“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToGroupChat(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”组内群发中发送了新消息
                <span class="cmt">“{{ n.P2T }}”</span>
            </div>
            <div v-else-if="n.Type == NotifType.GroupMention">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                在“
                <span class="wikiTitle" @click="markRead(n.Id, ()=>jumpToGroupChat(n.P1))">{{ n.P1T }}</span><span class="idTag">（ID:{{ n.P1 }}）</span>
                ”组内群发中@了你
            </div>
            <div v-else-if="n.Type == NotifType.MemberApplyResult">
                你申请成为会员的请求
                <span :class="n.P2===1 ? 'agreeText' : 'rejectText'">{{ n.P2T }}</span>
            </div>
            <div v-else-if="n.Type == NotifType.RecentActivityRequest">
                <span class="s">{{ n.SName }}</span><span class="idTag">（ID:{{ n.SId }}）</span>
                申请查看“{{ n.P1T }}”<span class="idTag">（ID:{{ n.P1 }}）</span>
                的最近动态
                <div v-if="n.CanAnswer" class="answerBar">
                    <button class="agreeBtn" @click="answerRecentActivity(n, true)">同意</button>
                    <button class="rejectBtn" @click="answerRecentActivity(n, false)">拒绝</button>
                </div>
                <span v-else class="pendingHint">待站长同意</span>
            </div>
            <div v-else-if="n.Type == NotifType.RecentActivityResult">
                你申请查看“{{ n.P1T }}”<span class="idTag">（ID:{{ n.P1 }}）</span>
                的最近动态
                <span :class="n.P2===1 ? 'agreeText' : 'rejectText'">{{ n.P2T }}</span>
            </div>
            <div class="right">
                {{ n.Time }}
                <div v-if="!n.Read" class="unread" @click="markRead(n.Id)">未读</div>
                <div v-else class="read">已读</div>
            </div>
        </div>
    </div>
    <Loading v-else></Loading>
    <div v-if="loaded && notifs.length == 0" class="empty">暂无通知</div>
    <div v-if="totalCount>notifs.length" class="more" @click="load()">加载更多</div>
</template>

<style scoped lang="scss">
.cmt{
    color: black;
    font-style: italic;
}
.answerBar{
    display: flex;
    gap: 8px;
    margin-top: 8px;
}
.answerBar button{
    padding: 2px 14px;
    border-radius: 4px;
    cursor: pointer;
}
.agreeBtn{
    border: 1px solid #86efac;
    background-color: #f0fdf4;
    color: #15803d;
}
.rejectBtn{
    border: 1px solid #fecaca;
    background-color: #fef2f2;
    color: #b91c1c;
}
.agreeText{
    color: #15803d;
    font-weight: bold;
}
.rejectText{
    color: #b91c1c;
    font-weight: bold;
}
.pendingHint{
    color: #b45309;
}
.idTag{
    font-size: 12px;
    color: #999;
    margin-left: 3px;
    font-weight: normal;
}
.report{
    margin-top: 4px;
    color: #666;
    font-size: 13px;
    line-height: 1.4;
}
.wikiTitle{
    color: olivedrab;
    font-weight: bold;
    cursor: pointer;
    &:hover{
        text-decoration: underline;
    }
}
.s{
    color: black;
    font-weight: bold;
}
.n{
    color: #888;
    background-color: #eee;
    margin-bottom: 10px;
    padding: 10px;
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 10px;
    &:hover{
        background-color: #e3e3e3;
    }
}
@media screen and (max-width: 600px) {
    .n{
        flex-direction: column;
        align-items: flex-start;
    }
}
.empty{
    text-align: center;
    color: #888;
}
.more{
    text-align: center;
    color:cornflowerblue;
    text-decoration: underline;
    cursor: pointer;
    &:hover{
        font-weight: bold;
    }
}
.right{
    display: flex;
    gap:10px;
    white-space: nowrap;
    .unread{
        color: plum;
        &:hover{
            text-decoration: underline;
            cursor: pointer;
        }
    }
    .read{
        color:#aaa
    }
}
h1{
    display: flex;
    height: 34px;
    justify-content: space-between;
    button{
        height: 30px;
        font-size: 16px;
    }
}
</style>