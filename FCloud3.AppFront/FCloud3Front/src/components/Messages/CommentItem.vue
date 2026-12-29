<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue';
import { CommentViewResult, Comment, CommentTargetType } from '@/models/messages/comment';
import { injectApi, injectPop } from '@/provides';
import { truncate } from 'lodash-es'; 
import { rateColor, rateText } from './rateTextColor';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { storeToRefs } from 'pinia';
import { UserType } from '@/models/identities/user';
import LongPress from '@/components/LongPress.vue';
import HighRiskPassword from '@/components/HighRiskPassword.vue';
import MentionInput from './MentionInput.vue';
import { useTemplateRef } from 'vue';
import { stickerKeyOf } from '@/utils/stickers';

const props = defineProps<{
    c:CommentViewResult,
    siblings:CommentViewResult[]
    objType:CommentTargetType,
    objId:number
}>()
const { jumpToUserCenter } = useIdentityRoutesJump();
const { iden } = storeToRefs(useIdentityInfoStore())

const isAdmin = computed<boolean>(()=> iden.value.Type >= UserType.Admin)
const canDelete = computed<boolean>(()=>{
    if(iden.value.Type >= UserType.Admin){
        return true;
    }
    return props.c.UserId == iden.value.Id;
})
const canReport = computed<boolean>(()=> iden.value.Id > 0 && iden.value.Type >= UserType.Member && !props.c.Hidden)
const emits = defineEmits<{
    (e:'needLoad'):void
}>()
interface ReplyInfo{
    userId:number,
    userName:string,
    cmtId:number,
    cmtBrief:string
}
const replyInfo = computed<ReplyInfo|undefined>(()=>{
    if(props.c.Replying == 0){return undefined;}
    const replying = props.siblings.find(x=>x.Id == props.c.Replying);
    if(!replying){return undefined}
    return{
        userId: replying.UserId,
        userName: replying.UserName,
        cmtId: replying.Id,
        cmtBrief: truncate(replying.Content || "", {length: 15})
    }
})
const needFold = props.c.Replies.some(r=>r.Replying != 0);
const foldOpened = ref(false);

const wantWrite = ref<boolean>(false);
const writingContent = ref<string>();
const api = injectApi();
const pop = injectPop();

async function send(){
    if(!writingContent.value){
        pop.value.show("回复不能为空","failed")
        return;
    }
    const cmt:Comment={
        Id:0,
        Content:writingContent.value||'',
        TargetType:props.objType,
        TargetObjId:props.objId,
        ReplyingTo:props.c.Id,
        Rate:0
    }
    const resp = await api.messages.comment.create(cmt)
    if(resp){
        wantWrite.value = false;
        writingContent.value = undefined;
        emits('needLoad')
    }
}

const highRisk = useTemplateRef<InstanceType<typeof HighRiskPassword>>('highRisk');
async function hide() {
    const verifyPwd = await highRisk.value?.requestPassword('删除评论');
    if(!verifyPwd) return;
    const s = await api.messages.comment.hide(props.c.Id, verifyPwd);
    if(s){
        emits('needLoad')
    }
}

async function toggleHide() {
    const s = await api.messages.comment.setHidden(props.c.Id, !props.c.Hidden);
    if(s){
        emits('needLoad')
    }
}

// 举报评论
const reportOpen = ref(false);
const reportContent = ref("");
const reportSubmitting = ref(false);
function openReport(){
    reportContent.value = "";
    reportOpen.value = true;
}
async function submitReport(){
    if(!reportContent.value.trim()){
        pop.value.show("请填写举报理由","failed");
        return;
    }
    reportSubmitting.value = true;
    const s = await api.messages.comment.reportComment(props.c.Id, reportContent.value.trim());
    reportSubmitting.value = false;
    if(s){
        reportOpen.value = false;
        reportContent.value = "";
    }
}

interface ContentPart {
    text: string
    mention: boolean
    image: string
    sticker: string
}
//把评论正文拆成 普通文本 / @提及 / 图片 / 表情 片段
function contentParts(content?:string|null, names?:string[]):ContentPart[]{
    const text = content ?? "";
    if(!text)
        return [];
    const valid = (names ?? []).filter(x => x && x.trim().length > 0)
        .sort((a, b) => b.length - a.length);
    const parts: ContentPart[] = [];

    const pushPlain = (plain:string) => {
        if(!plain) return;
        if(valid.length === 0){
            parts.push({ text: plain, mention: false, image: '', sticker: '' });
            return;
        }
        const escapeRegExp = (v:string)=>v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
        const pattern = new RegExp(`@(${valid.map(escapeRegExp).join('|')})(?![A-Za-z0-9_\\u4E00-\\u9FA5])`, 'g');
        let lastIndex = 0;
        let match:RegExpExecArray|null;
        while((match = pattern.exec(plain)) !== null){
            if(match.index > lastIndex)
                parts.push({ text: plain.slice(lastIndex, match.index), mention: false, image: '', sticker: '' });
            parts.push({ text: match[0], mention: true, image: '', sticker: '' });
            lastIndex = pattern.lastIndex;
        }
        if(lastIndex < plain.length)
            parts.push({ text: plain.slice(lastIndex), mention: false, image: '', sticker: '' });
    };

    const tokenRe = /\[图片:([^\]]+)\]|\[表情:([^\]]+)\]/g;
    let last = 0, match:RegExpExecArray|null;
    while((match = tokenRe.exec(text)) !== null){
        if(match.index > last)
            pushPlain(text.slice(last, match.index));
        if(match[1] !== undefined){
            parts.push({ text: '', mention: false, image: match[1], sticker: '' });
        }else{
            const key = match[2] ?? '';
            const token = `[表情:${key}]`;
            if(stickerKeyOf(token))
                parts.push({ text: '', mention: false, image: '', sticker: key });
            else
                pushPlain(match[0]);
        }
        last = tokenRe.lastIndex;
    }
    if(last < text.length)
        pushPlain(text.slice(last));
    return parts;
}

const imageUrls = ref<Record<string,string>>({})
const loadedImages = new Set<string>()
async function loadCommentImage(path:string){
    if(!path || loadedImages.has(path))
        return
    loadedImages.add(path)
    const blob = await api.messages.comment.downloadImage(path)
    if(blob)
        imageUrls.value[path] = URL.createObjectURL(blob)
}
watch(()=>props.c.Content, ()=>{
    contentParts(props.c.Content, props.c.MentionedNames)
        .forEach(p => { if(p.image) void loadCommentImage(p.image) })
}, {immediate:true})
onBeforeUnmount(()=>{
    Object.values(imageUrls.value).forEach(u => URL.revokeObjectURL(u))
})
</script>

<template>
    <div class="commentItem">
        <div class="info">
            <div class="sender">
                <img :src="c.UserAvtSrc" class="smallAvatar" loading="lazy"/>
                <div class="uname" @click="jumpToUserCenter(c.UserName)">{{ c.UserName }}</div>
                <div class="time">{{ c.Time }}</div>
            </div>
            <div v-if="!c.Hidden && c.Rate>0 && c.Rate<11" class="rate" :style="{backgroundColor: rateColor(c.Rate)}">{{ c.Rate }}/10 {{ rateText(c.Rate) }}</div>
        </div>
        <div class="replyInfo" v-if="replyInfo">回复: {{ replyInfo.userName }} "{{ replyInfo.cmtBrief }}"</div>
        <div class="content" :class="{hidden:c.Hidden}">
            <span v-if="c.Hidden" class="hiddenTag">已隐藏（仅管理/超管可见）</span>
            <template v-for="(p, i) in contentParts(c.Content, c.MentionedNames)" :key="i">
                <img v-if="p.image" class="cmtImg" :src="imageUrls[p.image]" alt="评论图片" loading="lazy"/>
                <img v-else-if="p.sticker" class="cmtSticker" :src="`/stickers/${p.sticker}`" alt="表情" loading="lazy"/>
                <span v-else-if="p.mention" class="atMention">{{ p.text }}</span>
                <template v-else>{{ p.text }}</template>
            </template>
        </div>
        <div class="ops">
            <div class="btn" v-if="needFold" @click="foldOpened = !foldOpened">查看{{c.Replies.length}}条回复</div>
            <div class="btn" @click="wantWrite=!wantWrite">回复ta</div>
            <div class="btn" v-if="canReport" @click="openReport">举报</div>
            <div class="btn hideBtn" v-if="isAdmin" @click="toggleHide">{{ c.Hidden ? '取消隐藏' : '隐藏评论' }}</div>
            <LongPress class="del" v-if="canDelete && !c.Hidden" :reached="hide">长按删除评论</LongPress>
            <div v-if="wantWrite" class="replyWrite">
                <MentionInput v-model="writingContent" :placeholder="'回复 '+c.UserName+'（256字以内）'" @enter="send"/>
                <div>
                <button class="ok" @click="send">发送</button>
                <button class="cancel" @click="wantWrite=false">取消</button></div>
            </div>
            <div v-if="wantWrite" class="replyTip">输入 <span class="key">/</span> 呼出功能面板，输入 <span class="key">@</span> 提醒成员</div>
        </div>
        <div class="replies" v-show="!needFold || foldOpened">
            <CommentItem v-for="r in c.Replies" :c="r" :siblings="c.Replies" :objType="objType" :objId="objId" @needLoad="emits('needLoad')"></CommentItem>
        </div>
        <HighRiskPassword ref="highRisk"></HighRiskPassword>
        <div v-if="reportOpen" class="reportMask" @click.self="reportOpen=false">
            <div class="reportBox">
                <h2>举报评论</h2>
                <div class="reportField">
                    <label>评论ID</label>
                    <input :value="c.Id" readonly />
                </div>
                <div class="reportField">
                    <label>举报理由</label>
                    <textarea v-model="reportContent" maxlength="256" rows="4"
                        placeholder="请说明该评论存在的问题"></textarea>
                    <div class="counter">{{ reportContent.length }}/256</div>
                </div>
                <div class="reportBtns">
                    <button class="ok" :disabled="reportSubmitting" @click="submitReport">提交举报</button>
                    <button class="cancel" @click="reportOpen=false">取消</button>
                </div>
                <div class="reportTip">提交后会给本站所有管理员与超管发送通知。</div>
            </div>
        </div>
    </div>
</template>

<style scoped lang="scss">
.info{
    display: flex;
    justify-content: flex-start;
    align-items: center;
    font-size: 18px;
    gap: 10px;
    .sender{
        display: flex;
        justify-content: flex-start;
        gap:5px;
        flex-wrap: wrap;
        align-items:end;
        div{
            margin-bottom: 3px;
        }
    }
}
.uname{
    color: #666;
    white-space: nowrap;
    cursor: pointer;
    &:hover{
        text-decoration: underline;
    }
}
.time{
    color: #aaa;
    font-size: 14px;
    margin-top: -4px;
}
.rate{
    background-color: black;
    color:white;
    padding: 3px;
    text-align: center;
    border-radius: 5px;
    white-space: nowrap;
}
.ops{
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-start;
    align-items: center;
    position: relative;
    gap: 10px;
    .btn{
        transition: 0.3s;
        font-size: 14px;
        color: #888;
        cursor: pointer;
        user-select: none;
        &:hover{
            color:#000
        }
    }
    .hideBtn{
        color: #b45309 !important;
    }
    .del{
        margin-left: auto;
        :deep(button){
            font-size: 14px;
            color: #888;
            padding: 0 2px;
            &:hover{
                color: #000;
            }
        }
    }
}
.replyWrite{
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    justify-content: center;
    input{
        height: 28px;
    }
}
.replyTip{
    margin-top: 4px;
    font-size: 12px;
    color: #94a3b8;
    .key{
        display: inline-block;
        padding: 0 5px;
        border: 1px solid #cbd5e1;
        border-radius: 4px;
        background-color: #f1f5f9;
        color: #475569;
        font-size: 11px;
    }
}
.replies{
    margin-left: 30px;
}
.content{
    margin: 5px;
    font-weight: bold;
    .atMention{
        color: #2563eb;
        background-color: #eff6ff;
        border-radius: 4px;
        padding: 0 2px;
    }
    .cmtImg{
        max-width: 220px;
        max-height: 180px;
        border-radius: 8px;
        margin: 3px 4px 3px 0;
        cursor: pointer;
        display: inline-block;
    }
    .cmtSticker{
        max-width: 64px;
        max-height: 64px;
        margin: 2px 4px 2px 0;
        display: inline-block;
        vertical-align: middle;
    }
}
.content.hidden{
    color: #888;
    font-style: italic;
}
.hiddenTag{
    display: inline-block;
    margin-right: 6px;
    padding: 0 6px;
    border-radius: 4px;
    background-color: #fee2e2;
    color: #b91c1c;
    font-size: 12px;
    font-style: normal;
}
.replyInfo{
    font-size: 14px;
    color: #666;
    text-decoration: underline;
    margin: 3px 0px 3px 0px;
    white-space: nowrap;
    overflow-x: hidden;
    text-overflow: ellipsis;
}
.commentItem{
    margin: 10px 0px 0px 0px;
    padding: 10px;
    background-color: rgba(0,0,0,0.05)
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
    width: 440px;
    max-width: 92vw;
    background-color: white;
    border-radius: 10px;
    padding: 18px 20px;
    box-shadow: 0 10px 30px rgba(0,0,0,0.2);
    h2{
        margin: 0 0 12px;
        font-size: 19px;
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
        padding: 7px 9px;
        border: 1px solid #d1d5db;
        border-radius: 6px;
        font-size: 14px;
        resize: vertical;
    }
}
.counter{
    text-align: right;
    font-size: 12px;
    color: #9ca3af;
}
.reportBtns{
    display: flex;
    justify-content: center;
    gap: 12px;
}
.reportTip{
    margin-top: 10px;
    font-size: 12px;
    color: #9ca3af;
    text-align: center;
}
</style>