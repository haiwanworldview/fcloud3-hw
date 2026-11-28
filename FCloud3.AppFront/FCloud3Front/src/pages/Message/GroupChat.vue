<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import Loading from '@/components/Loading.vue';
import {
    GroupChatGroupItem,
    GroupChatHistory,
    GroupChatMember,
    GroupChatMessage
} from '@/models/messages/groupChat';

const props = defineProps<{
    groupId?: string
}>()

const api = injectApi();
const idenStore = useIdentityInfoStore();
const { jumpToLogin } = useIdentityRoutesJump();

const groupId = computed(() => {
    const parsed = Number.parseInt(String(props.groupId ?? ''), 10);
    return Number.isFinite(parsed) && parsed > 0 ? parsed : 0;
});
const loggedIn = computed(() => idenStore.iden.Id > 0);

const groups = ref<GroupChatGroupItem[]>([]);
const groupsLoaded = ref(false);
const groupsLoading = ref(false);
const history = ref<GroupChatHistory>();
const messages = ref<GroupChatMessage[]>([]);
const historyLoaded = ref(false);
const historyError = ref('');
const loadingOlder = ref(false);
const loadingNew = ref(false);
const sending = ref(false);
const draft = ref('');
const errorText = ref('');
const authChecked = ref(false);
const mentionOpen = ref(false);
const mentionFilter = ref('');

const messagesEl = ref<HTMLElement>();
const composerEl = ref<HTMLTextAreaElement>();

const showLogin = computed(() => authChecked.value && !loggedIn.value);
const isThread = computed(() => groupId.value > 0);
const canSend = computed(() =>
    !sending.value && groupId.value > 0
    && draft.value.trim().length > 0
    && draft.value.length <= 512);
const title = computed(() => history.value?.GroupName || '用户组群发');
const memberCount = computed(() => history.value?.Members.length ?? 0);
const mentionCandidates = computed(() => {
    const keyword = mentionFilter.value.trim().toLowerCase();
    return (history.value?.Members ?? [])
        .filter(x => x.Id !== idenStore.iden.Id)
        .filter(x => !keyword || x.Name.toLowerCase().includes(keyword));
});

let pollTimer: number | undefined;

function escapeRegExp(value: string) {
    return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

interface MessagePart {
    text: string
    mention: boolean
}

function messageParts(message: GroupChatMessage): MessagePart[] {
    const names = message.Mentions
        .map(x => x.Name)
        .filter(x => x.trim().length > 0)
        .sort((a, b) => b.length - a.length);
    if (names.length === 0)
        return [{ text: message.Content, mention: false }];
    const pattern = new RegExp(
        `@(${names.map(escapeRegExp).join('|')})(?![A-Za-z0-9_\\u4E00-\\u9FA5])`,
        'g'
    );
    const parts: MessagePart[] = [];
    let lastIndex = 0;
    let match: RegExpExecArray | null;
    while ((match = pattern.exec(message.Content)) !== null) {
        if (match.index > lastIndex)
            parts.push({ text: message.Content.slice(lastIndex, match.index), mention: false });
        parts.push({ text: match[0], mention: true });
        lastIndex = pattern.lastIndex;
    }
    if (lastIndex < message.Content.length)
        parts.push({ text: message.Content.slice(lastIndex), mention: false });
    return parts.length > 0 ? parts : [{ text: message.Content, mention: false }];
}

function isNearBottom() {
    const el = messagesEl.value;
    if (!el)
        return true;
    return el.scrollHeight - el.scrollTop - el.clientHeight < 80;
}

async function scrollBottom(force = false) {
    await nextTick();
    const el = messagesEl.value;
    if (el && (force || isNearBottom()))
        el.scrollTop = el.scrollHeight;
}

async function loadGroups() {
    if (!loggedIn.value || groupsLoading.value)
        return;
    groupsLoading.value = true;
    const res = await api.messages.groupChat.groups();
    groupsLoading.value = false;
    groups.value = res ?? [];
    groupsLoaded.value = true;
}

async function loadGroup(initial = true) {
    if (!loggedIn.value || groupId.value <= 0)
        return;
    if (initial) {
        history.value = undefined;
        messages.value = [];
        historyLoaded.value = false;
        historyError.value = '';
    }
    const res = await api.messages.groupChat.messages(groupId.value);
    if (!res) {
        if (initial) {
            history.value = undefined;
            historyLoaded.value = true;
            historyError.value = '无法查看该用户组的群发，请确认你仍是组内正式成员。';
        }
        return;
    }
    history.value = res;
    messages.value = res.Items;
    historyLoaded.value = true;
    historyError.value = '';
    await scrollBottom(true);
}

async function refreshNew() {
    if (!loggedIn.value || groupId.value <= 0 || loadingNew.value)
        return;
    const lastId = messages.value.length > 0
        ? messages.value[messages.value.length - 1].Id
        : 0;
    loadingNew.value = true;
    const res = await api.messages.groupChat.messages(groupId.value, 0, lastId);
    loadingNew.value = false;
    if (!res || res.Items.length === 0)
        return;
    const shouldScroll = isNearBottom();
    history.value = res;
    messages.value.push(...res.Items);
    if (shouldScroll)
        await scrollBottom(true);
}

async function loadOlder() {
    if (!history.value || !history.value.HasMore || loadingOlder.value || messages.value.length === 0)
        return;
    const firstId = messages.value[0].Id;
    const el = messagesEl.value;
    const oldHeight = el?.scrollHeight ?? 0;
    const oldTop = el?.scrollTop ?? 0;
    loadingOlder.value = true;
    const res = await api.messages.groupChat.messages(groupId.value, firstId, 0);
    loadingOlder.value = false;
    if (!res)
        return;
    history.value = res;
    messages.value.unshift(...res.Items);
    await nextTick();
    if (el)
        el.scrollTop = oldTop + (el.scrollHeight - oldHeight);
}

async function send() {
    if (!canSend.value)
        return;
    errorText.value = '';
    sending.value = true;
    const content = draft.value.trim();
    const res = await api.messages.groupChat.send(groupId.value, content);
    sending.value = false;
    if (!res) {
        errorText.value = '发送失败，请稍后再试。';
        return;
    }
    messages.value.push(res);
    draft.value = '';
    mentionOpen.value = false;
    await scrollBottom(true);
}

function onKeydown(e: KeyboardEvent) {
    if (e.key === 'Enter' && !e.shiftKey) {
        e.preventDefault();
        send();
    }
}

function onComposerInput() {
    const el = composerEl.value;
    if (!el)
        return;
    const pos = el.selectionStart ?? 0;
    if (pos > 0 && draft.value[pos - 1] === '@') {
        mentionFilter.value = '';
        mentionOpen.value = true;
    }
}

async function insertMention(member: GroupChatMember) {
    const el = composerEl.value;
    const pos = el?.selectionStart ?? draft.value.length;
    const before = draft.value.slice(0, pos);
    const after = draft.value.slice(pos);
    const prefix = before.length > 0 && !/\s$/.test(before) ? ' ' : '';
    const token = `${prefix}@${member.Name} `;
    draft.value = before + token + after;
    mentionOpen.value = false;
    await nextTick();
    el?.focus();
    const caret = before.length + token.length;
    el?.setSelectionRange(caret, caret);
}

function toggleMention() {
    mentionOpen.value = !mentionOpen.value;
    mentionFilter.value = '';
}

async function refreshView() {
    if (!loggedIn.value) {
        groups.value = [];
        history.value = undefined;
        groupsLoaded.value = true;
        return;
    }
    if (isThread.value)
        await loadGroup(true);
    else
        await loadGroups();
}

watch(
    () => props.groupId,
    () => {
        if (authChecked.value)
            refreshView();
    }
);

watch(
    () => idenStore.iden.Id,
    (id) => {
        if (id > 0) {
            authChecked.value = true;
            refreshView();
        }
    }
);

onMounted(() => {
    setTitleTo('组内群发');
    document.body.classList.add('chatPageOpen');
    window.setTimeout(() => {
        authChecked.value = true;
        refreshView();
    }, 500);
    pollTimer = window.setInterval(() => {
        if (!document.hidden && groupId.value > 0 && historyLoaded.value)
            refreshNew();
    }, 6000);
});

onUnmounted(() => {
    document.body.classList.remove('chatPageOpen');
    if (pollTimer)
        window.clearInterval(pollTimer);
    recoverTitle();
});
</script>

<template>
    <div class="groupChatPage">
        <div v-if="!authChecked" class="loadingWrap"><Loading></Loading></div>

        <div v-else-if="showLogin" class="loginBox">
            <h2>请先登录</h2>
            <p>组内群发需要登录后使用。</p>
            <button class="primaryBtn" @click="jumpToLogin(true)">去登录</button>
        </div>

        <template v-else-if="!isThread">
            <div class="pageHead">
                <div>
                    <h1>用户组群发</h1>
                    <div class="subtitle">向所在用户组的全部成员发送消息，输入 @ 可提及成员</div>
                </div>
                <RouterLink class="userListLink" to="/UserGroup">我的用户组</RouterLink>
            </div>

            <div v-if="groupsLoading" class="loadingWrap"><Loading></Loading></div>
            <div v-else-if="groupsLoaded && groups.length === 0" class="emptyBox">
                <div>你还没有加入任何用户组</div>
                <RouterLink to="/UserGroup">去查看用户组</RouterLink>
            </div>
            <div v-else class="groupList">
                <RouterLink
                    v-for="g in groups"
                    :key="g.GroupId"
                    class="groupCard"
                    :to="`/GroupChat/${g.GroupId}`"
                >
                    <div class="groupAvatar">{{ g.Name.slice(0, 1) }}</div>
                    <div class="groupInfo">
                        <div class="groupName">{{ g.Name }}</div>
                        <div class="groupMeta">{{ g.MemberCount }} 名成员</div>
                        <div class="lastMessage">{{ g.LastMessage || '暂无群发消息' }}</div>
                    </div>
                    <div class="groupRight">
                        <div class="lastTime">{{ g.LastTime }}</div>
                        <div class="enter">进入 ›</div>
                    </div>
                </RouterLink>
            </div>
        </template>

        <template v-else>
            <div class="threadHead">
                <RouterLink class="backToGroups" to="/GroupChat">‹ 用户组群发</RouterLink>
                <div class="threadTitle">
                    <h1>{{ title }}</h1>
                    <div class="subtitle">{{ history ? `${memberCount} 名成员 · 组内群发` : '仅组内正式成员可见' }}</div>
                </div>
                <RouterLink class="groupDetailLink" :to="`/UserGroup/${groupId}`">用户组详情</RouterLink>
            </div>

            <div v-if="historyError" class="emptyBox">
                <div>{{ historyError }}</div>
                <RouterLink to="/GroupChat">返回用户组列表</RouterLink>
            </div>
            <div v-else-if="!historyLoaded" class="loadingWrap"><Loading></Loading></div>
            <div v-else class="threadBody">
                <div ref="messagesEl" class="messageList">
                    <div v-if="history?.HasMore" class="olderBar">
                        <button :disabled="loadingOlder" @click="loadOlder">
                            {{ loadingOlder ? '加载中…' : '加载更早的消息' }}
                        </button>
                    </div>
                    <div v-if="messages.length === 0" class="emptyThread">
                        暂无群发消息，发一条消息开始组内交流吧。
                    </div>
                    <div
                        v-for="m in messages"
                        :key="m.Id"
                        class="messageRow"
                        :class="{ mine: m.FromMe }"
                    >
                        <div class="messageAvatar" :title="m.SenderName">{{ m.SenderName.slice(0, 1) }}</div>
                        <div class="messageMain">
                            <div class="messageMeta">
                                <span class="senderName">{{ m.FromMe ? '我' : m.SenderName }}</span>
                                <span class="messageTime">{{ m.Time }}</span>
                            </div>
                            <div class="bubble">
                                <template v-for="(p, i) in messageParts(m)" :key="i">
                                    <span v-if="p.mention" class="mention">{{ p.text }}</span>
                                    <span v-else>{{ p.text }}</span>
                                </template>
                            </div>
                        </div>
                    </div>
                </div>

                <div class="composer">
                    <div v-if="mentionOpen" class="mentionPanel">
                        <div class="mentionHead">
                            <span>提及成员</span>
                            <button class="closeMention" @click="mentionOpen = false">×</button>
                        </div>
                        <input v-model="mentionFilter" class="mentionSearch" placeholder="搜索成员名" autofocus>
                        <div class="mentionList">
                            <button
                                v-for="m in mentionCandidates"
                                :key="m.Id"
                                class="mentionItem"
                                @click="insertMention(m)"
                            >
                                <span class="mentionAvatar">{{ m.Name.slice(0, 1) }}</span>
                                <span class="mentionName">{{ m.Name }}</span>
                                <span v-if="m.IsOwner" class="ownerTag">组长</span>
                            </button>
                            <div v-if="mentionCandidates.length === 0" class="noMention">没有可提及的成员</div>
                        </div>
                    </div>

                    <div class="composerTools">
                        <button class="mentionBtn" :class="{ active: mentionOpen }" @click="toggleMention">@ 提及成员</button>
                        <span class="composerHint">Enter 发送，Shift + Enter 换行</span>
                    </div>
                    <div class="composerRow">
                        <textarea
                            ref="composerEl"
                            v-model="draft"
                            maxlength="512"
                            rows="2"
                            placeholder="输入群发内容，输入 @ 可提及成员…"
                            @input="onComposerInput"
                            @keydown="onKeydown"
                        ></textarea>
                        <div class="sendCol">
                            <div class="counter">{{ draft.length }}/512</div>
                            <button class="sendBtn" :disabled="!canSend" @click="send">
                                {{ sending ? '发送中…' : '发送' }}
                            </button>
                        </div>
                    </div>
                    <div v-if="errorText" class="sendError">{{ errorText }}</div>
                </div>
            </div>
        </template>
    </div>
</template>

<style scoped lang="scss">
.groupChatPage {
    height: calc(100vh - 120px);
    max-height: 820px;
    display: flex;
    flex-direction: column;
    overflow: hidden;
}
.pageHead, .threadHead {
    flex: 0 0 auto;
    display: flex;
    align-items: flex-start;
    justify-content: space-between;
    gap: 16px;
    padding: 4px 2px 14px;
}
.pageHead h1, .threadTitle h1 {
    margin: 0 0 6px;
    font-size: 24px;
    color: #0f172a;
}
.subtitle {
    color: #94a3b8;
    font-size: 13px;
}
.userListLink, .groupDetailLink {
    flex: 0 0 auto;
    margin-top: 4px;
    padding: 6px 12px;
    border: 1px solid #dbe3ef;
    border-radius: 10px;
    color: #2563eb;
    font-size: 13px;
    text-decoration: none;
    background: #fff;
}
.userListLink:hover, .groupDetailLink:hover {
    border-color: #93c5fd;
    background: #f8fbff;
}
.loadingWrap {
    flex: 1;
    display: flex;
    align-items: center;
    justify-content: center;
}
.loginBox, .emptyBox {
    margin: 70px auto 0;
    max-width: 420px;
    padding: 32px;
    text-align: center;
    border: 1px solid #e2e8f0;
    border-radius: 16px;
    background: #fff;
    color: #64748b;
}
.loginBox h2 {
    margin: 0 0 8px;
    color: #0f172a;
}
.loginBox p {
    margin: 0 0 20px;
}
.primaryBtn {
    padding: 8px 20px;
    border: none;
    border-radius: 10px;
    background: #2563eb;
    color: #fff;
    cursor: pointer;
}
.emptyBox a {
    display: inline-block;
    margin-top: 12px;
    color: #2563eb;
    text-decoration: none;
}
.groupList {
    flex: 1;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 10px;
    padding-bottom: 20px;
}
.groupCard {
    display: flex;
    align-items: center;
    gap: 14px;
    padding: 16px 18px;
    border: 1px solid #e2e8f0;
    border-radius: 14px;
    background: #fff;
    color: inherit;
    text-decoration: none;
    transition: border-color .15s, box-shadow .15s, transform .15s;
}
.groupCard:hover {
    border-color: #bfdbfe;
    box-shadow: 0 8px 20px rgba(37, 99, 235, .08);
    transform: translateY(-1px);
}
.groupAvatar, .messageAvatar, .mentionAvatar {
    flex: 0 0 auto;
    display: flex;
    align-items: center;
    justify-content: center;
    border-radius: 50%;
    background: linear-gradient(135deg, #dbeafe, #bfdbfe);
    color: #1d4ed8;
    font-weight: 700;
}
.groupAvatar {
    width: 46px;
    height: 46px;
    font-size: 20px;
}
.groupInfo {
    flex: 1;
    min-width: 0;
}
.groupName {
    font-size: 16px;
    font-weight: 700;
    color: #0f172a;
}
.groupMeta {
    margin-top: 2px;
    color: #94a3b8;
    font-size: 12px;
}
.lastMessage {
    margin-top: 6px;
    color: #64748b;
    font-size: 13px;
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
}
.groupRight {
    flex: 0 0 auto;
    text-align: right;
    color: #94a3b8;
    font-size: 12px;
}
.enter {
    margin-top: 8px;
    color: #2563eb;
}
.threadHead {
    align-items: center;
    padding-bottom: 10px;
    border-bottom: 1px solid #e2e8f0;
}
.backToGroups {
    flex: 0 0 auto;
    color: #64748b;
    font-size: 13px;
    text-decoration: none;
}
.backToGroups:hover {
    color: #2563eb;
}
.threadTitle {
    flex: 1;
    min-width: 0;
}
.threadTitle h1 {
    font-size: 20px;
    margin-bottom: 3px;
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
}
.threadBody {
    flex: 1;
    min-height: 0;
    display: flex;
    flex-direction: column;
    border: 1px solid #e2e8f0;
    border-radius: 14px;
    overflow: hidden;
    background: #f8fafc;
}
.messageList {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 18px 18px 8px;
    scroll-behavior: smooth;
}
.olderBar {
    text-align: center;
    margin-bottom: 12px;
}
.olderBar button {
    padding: 4px 12px;
    border: 1px solid #dbe3ef;
    border-radius: 999px;
    background: #fff;
    color: #64748b;
    font-size: 12px;
    cursor: pointer;
}
.emptyThread {
    padding: 70px 20px;
    text-align: center;
    color: #94a3b8;
    font-size: 13px;
}
.messageRow {
    display: flex;
    align-items: flex-start;
    gap: 9px;
    margin-bottom: 18px;
}
.messageRow.mine {
    flex-direction: row-reverse;
}
.messageAvatar {
    width: 32px;
    height: 32px;
    font-size: 13px;
    margin-top: 2px;
}
.mine .messageAvatar {
    background: linear-gradient(135deg, #dcfce7, #bbf7d0);
    color: #15803d;
}
.messageMain {
    max-width: min(76%, 620px);
}
.mine .messageMain {
    display: flex;
    flex-direction: column;
    align-items: flex-end;
}
.messageMeta {
    display: flex;
    gap: 8px;
    align-items: center;
    margin-bottom: 4px;
    color: #94a3b8;
    font-size: 11px;
}
.mine .messageMeta {
    flex-direction: row-reverse;
}
.senderName {
    color: #475569;
    font-weight: 600;
}
.bubble {
    padding: 9px 13px;
    border-radius: 4px 14px 14px 14px;
    background: #fff;
    border: 1px solid #e2e8f0;
    color: #1e293b;
    font-size: 14px;
    line-height: 1.65;
    white-space: pre-wrap;
    word-break: break-word;
}
.mine .bubble {
    border-color: #bbf7d0;
    border-radius: 14px 4px 14px 14px;
    background: #ecfdf5;
}
.mention {
    color: #2563eb;
    font-weight: 700;
}
.composer {
    position: relative;
    flex: 0 0 auto;
    padding: 8px 14px 12px;
    border-top: 1px solid #e2e8f0;
    background: #fff;
}
.composerTools {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 6px;
}
.mentionBtn {
    padding: 3px 9px;
    border: 1px solid #dbe3ef;
    border-radius: 8px;
    background: #fff;
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
}
.mentionBtn.active {
    border-color: #93c5fd;
    background: #eff6ff;
}
.composerHint {
    color: #b0bac8;
    font-size: 11px;
}
.composerRow {
    display: flex;
    gap: 10px;
    align-items: flex-end;
}
textarea {
    flex: 1;
    min-height: 54px;
    max-height: 130px;
    padding: 9px 11px;
    border: 1px solid #dbe3ef;
    border-radius: 10px;
    resize: vertical;
    outline: none;
    font: inherit;
    font-size: 14px;
    line-height: 1.5;
    color: #1e293b;
    background: #fbfdff;
}
textarea:focus {
    border-color: #93c5fd;
    box-shadow: 0 0 0 3px rgba(147, 197, 253, .18);
}
.sendCol {
    width: 76px;
    display: flex;
    flex-direction: column;
    align-items: flex-end;
    gap: 4px;
}
.counter {
    color: #b0bac8;
    font-size: 10px;
}
.sendBtn {
    width: 100%;
    padding: 8px 0;
    border: none;
    border-radius: 10px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    cursor: pointer;
}
.sendBtn:disabled {
    background: #cbd5e1;
    cursor: not-allowed;
}
.sendError {
    margin-top: 6px;
    color: #dc2626;
    font-size: 12px;
}
.mentionPanel {
    position: absolute;
    left: 14px;
    bottom: calc(100% - 6px);
    width: min(330px, calc(100% - 28px));
    max-height: 300px;
    display: flex;
    flex-direction: column;
    border: 1px solid #dbe3ef;
    border-radius: 12px;
    background: #fff;
    box-shadow: 0 16px 40px rgba(15, 23, 42, .16);
    overflow: hidden;
    z-index: 20;
}
.mentionHead {
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding: 10px 12px 6px;
    font-size: 13px;
    font-weight: 700;
    color: #334155;
}
.closeMention {
    border: none;
    background: transparent;
    font-size: 18px;
    color: #94a3b8;
    cursor: pointer;
}
.mentionSearch {
    margin: 0 12px 6px;
    padding: 6px 8px;
    border: 1px solid #e2e8f0;
    border-radius: 8px;
    outline: none;
    font-size: 12px;
}
.mentionList {
    overflow-y: auto;
    padding: 2px 6px 8px;
}
.mentionItem {
    width: 100%;
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 7px 8px;
    border: none;
    border-radius: 8px;
    background: transparent;
    text-align: left;
    cursor: pointer;
}
.mentionItem:hover {
    background: #f1f5f9;
}
.mentionAvatar {
    width: 26px;
    height: 26px;
    font-size: 11px;
}
.mentionName {
    flex: 1;
    color: #334155;
    font-size: 13px;
}
.ownerTag {
    padding: 1px 5px;
    border-radius: 5px;
    background: #fef3c7;
    color: #b45309;
    font-size: 10px;
}
.noMention {
    padding: 18px 10px;
    text-align: center;
    color: #94a3b8;
    font-size: 12px;
}
@media (max-width: 720px) {
    .groupChatPage {
        height: calc(100vh - 80px);
    }
    .threadHead {
        flex-wrap: wrap;
    }
    .backToGroups {
        order: 1;
        width: 100%;
    }
    .threadTitle {
        order: 2;
    }
    .groupDetailLink {
        order: 3;
        margin-top: -34px;
        margin-left: auto;
    }
    .messageMain {
        max-width: 84%;
    }
    .composerHint {
        display: none;
    }
    .sendCol {
        width: 64px;
    }
}
</style>
