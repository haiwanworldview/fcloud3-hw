<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useChatUnreadStore } from '@/utils/globalStores/chatUnread';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { useMessageRoutesJump } from '@/pages/Message/routes/routesJump';
import { ChatConversation } from '@/models/messages/chat';
import { GroupChatGroupItem } from '@/models/messages/groupChat';
import { UserType } from '@/models/identities/user';
import { stickerPreviewText } from '@/utils/stickers';
import { userDefaultAvatar } from '@/models/files/material';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';

const api = injectApi();
const idenStore = useIdentityInfoStore();
const chatUnreadStore = useChatUnreadStore();
const { jumpToLogin, jumpToSelfUserCenter } = useIdentityRoutesJump();
const { jumpToChat, jumpToGroupChat } = useMessageRoutesJump();

const privateConvs = ref<ChatConversation[]>([]);
const groups = ref<GroupChatGroupItem[]>([]);
const loaded = ref(false);
const loading = ref(false);
const authChecked = ref(false);
let refreshTimer: number | undefined;

const loggedIn = computed(() => idenStore.iden.Id > 0);
const isMember = computed(() => idenStore.iden.Type >= UserType.Member);
const showLogin = computed(() => authChecked.value && !loggedIn.value);
const showMemberOnly = computed(() => authChecked.value && loggedIn.value && !isMember.value);

const pinnedPrivate = computed(() => privateConvs.value.filter(c => c.Pinned));
const normalPrivate = computed(() => privateConvs.value.filter(c => !c.Pinned));
const pinnedGroup = computed(() => groups.value.filter(g => g.Pinned));
const normalGroup = computed(() => groups.value.filter(g => !g.Pinned));

type PinnedItem =
    | { kind: 'p'; conv: ChatConversation; time: string }
    | { kind: 'g'; group: GroupChatGroupItem; time: string };
const pinnedItems = computed<PinnedItem[]>(() => {
    const arr: PinnedItem[] = [
        ...pinnedPrivate.value.map(c => ({ kind: 'p' as const, conv: c, time: c.LastTime })),
        ...pinnedGroup.value.map(g => ({ kind: 'g' as const, group: g, time: g.LastTime }))
    ];
    arr.sort((a, b) => b.time.localeCompare(a.time));
    return arr;
});

function sortPrivate() {
    privateConvs.value.sort((a, b) =>
        Number(b.Pinned) - Number(a.Pinned)
        || b.LastTime.localeCompare(a.LastTime));
}
function sortGroups() {
    groups.value.sort((a, b) =>
        Number(b.Pinned) - Number(a.Pinned)
        || b.LastTime.localeCompare(a.LastTime));
}

async function loadAll() {
    if (!isMember.value || loading.value)
        return;
    loading.value = true;
    try {
        const [priv, grp] = await Promise.all([
            api.messages.chat.conversations(),
            api.messages.groupChat.groups()
        ]);
        privateConvs.value = priv ?? [];
        groups.value = grp ?? [];
        sortPrivate();
        sortGroups();
        loaded.value = true;
    } finally {
        loading.value = false;
    }
}

function openPrivate(conv: ChatConversation) {
    void api.messages.chat.markRead(conv.UserId).then(() => {
        conv.UnreadCount = 0;
        chatUnreadStore.enforceRefresh();
    });
    jumpToChat(conv.UserId);
}

function openGroup(group: GroupChatGroupItem) {
    void api.messages.groupChat.markRead(group.GroupId).then(() => {
        group.UnreadCount = 0;
        chatUnreadStore.enforceRefresh();
    });
    jumpToGroupChat(group.GroupId);
}

async function togglePrivateMute(conv: ChatConversation) {
    const next = !conv.Muted;
    conv.Muted = next;
    const ok = await api.messages.chat.setMuted(conv.UserId, next);
    if (!ok)
        conv.Muted = !next;
}

async function toggleGroupMute(group: GroupChatGroupItem) {
    const next = !group.Muted;
    group.Muted = next;
    const ok = await api.messages.groupChat.setMuted(group.GroupId, next);
    if (!ok)
        group.Muted = !next;
}

async function togglePrivatePin(conv: ChatConversation) {
    const next = !conv.Pinned;
    conv.Pinned = next;
    sortPrivate();
    const ok = await api.messages.chat.setPinned(conv.UserId, next);
    if (!ok) {
        conv.Pinned = !next;
        sortPrivate();
    }
}

async function toggleGroupPin(group: GroupChatGroupItem) {
    const next = !group.Pinned;
    group.Pinned = next;
    sortGroups();
    const ok = await api.messages.groupChat.setPinned(group.GroupId, next);
    if (!ok) {
        group.Pinned = !next;
        sortGroups();
    }
}

function groupPreview(g: GroupChatGroupItem): string {
    const content = stickerPreviewText(g.LastMessage) || '暂无群发消息';
    if (g.LastSenderName && !g.LastFromMe)
        return `${g.LastSenderName}：${content}`;
    return content;
}

watch(
    [() => idenStore.iden.Id, () => idenStore.iden.Type],
    () => { void loadAll(); },
    { immediate: true }
);

onMounted(() => {
    setTitleTo('消息');
    window.setTimeout(() => { authChecked.value = true; }, 600);
    refreshTimer = window.setInterval(() => {
        if (!document.hidden && isMember.value)
            void loadAll();
    }, 10000);
});

onUnmounted(() => {
    if (refreshTimer)
        window.clearInterval(refreshTimer);
    recoverTitle();
});
</script>

<template>
    <div class="chatAllPage">
        <div class="pageHead">
            <div>
                <h1>消息</h1>
                <div class="subtitle">{{ isMember ? '所有私聊与群聊会话' : (loggedIn ? '聊天仅限会员及以上使用' : '登录后可查看私聊与群聊会话') }}</div>
                <div class="retentionNote">聊天记录完整保留，不支持删除或撤回</div>
            </div>
        </div>

        <div v-if="showLogin" class="loginBox">
            <h2>请先登录</h2>
            <p>消息需要登录后使用。</p>
            <button class="primaryBtn" @click="jumpToLogin(true)">去登录</button>
        </div>

        <div v-else-if="showMemberOnly" class="loginBox memberGate">
            <h2>聊天仅限会员及以上使用</h2>
            <p>你当前是游客身份，升级为会员后即可查看私聊和组内群发。</p>
            <button class="primaryBtn" @click="jumpToSelfUserCenter">查看我的用户中心</button>
        </div>

        <template v-else>
            <section class="sessionSection">
                <div class="sectionHead">
                    <span class="sectionTitle">置顶</span>
                    <span class="sectionCount">{{ pinnedItems.length }}</span>
                </div>
                <div v-if="!loaded" class="emptyList">正在加载会话...</div>
                <div v-else-if="pinnedItems.length === 0" class="emptyList">暂无置顶会话</div>
                <div v-else class="sessionList">
                    <template v-for="it in pinnedItems" :key="it.kind === 'p' ? `p-${it.conv.UserId}` : `g-${it.group.GroupId}`">
                        <button
                            v-if="it.kind === 'p'"
                            class="session"
                            @click="openPrivate(it.conv)">
                            <img class="avatar" :src="it.conv.Avatar || userDefaultAvatar" :alt="it.conv.UserName + ' 头像'"/>
                            <span class="sessionBody">
                                <span class="sessionTop">
                                    <span class="sessionName">
                                        <span class="kindTag">私聊</span>{{ it.conv.UserName }}
                                    </span>
                                    <span class="sessionTime">{{ it.conv.LastTime.slice(5) }}</span>
                                </span>
                                <span class="sessionPreview">{{ stickerPreviewText(it.conv.LastContent) || '暂无消息' }}</span>
                            </span>
                            <span v-if="it.conv.UnreadCount > 0" class="unreadBadge" :class="{ muted: it.conv.Muted }" :title="`${it.conv.UnreadCount} 条未读`">{{ it.conv.UnreadCount > 9 ? '9+' : it.conv.UnreadCount }}</span>
                            <span
                                class="sessionPin pinned"
                                role="button"
                                tabindex="0"
                                :aria-label="`取消置顶 ${it.conv.UserName}`"
                                title="取消置顶"
                                @click.stop="togglePrivatePin(it.conv)"
                                @keydown.enter.stop.prevent="togglePrivatePin(it.conv)"
                                @keydown.space.stop.prevent="togglePrivatePin(it.conv)">
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                    <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                                </svg>
                            </span>
                            <span
                                class="sessionMute"
                                :class="{ muted: it.conv.Muted }"
                                role="button"
                                tabindex="0"
                                :aria-label="it.conv.Muted ? `取消免打扰 ${it.conv.UserName}` : `免打扰 ${it.conv.UserName}`"
                                :title="it.conv.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                                @click.stop="togglePrivateMute(it.conv)"
                                @keydown.enter.stop.prevent="togglePrivateMute(it.conv)"
                                @keydown.space.stop.prevent="togglePrivateMute(it.conv)">
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                    <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                    <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                    <path v-if="it.conv.Muted" d="M3 3l18 18"/>
                                </svg>
                            </span>
                        </button>
                        <button
                            v-else
                            class="session"
                            @click="openGroup(it.group)">
                            <img class="avatar" :src="it.group.Avatar || userDefaultAvatar" :alt="it.group.Name + ' 头像'"/>
                            <span class="sessionBody">
                                <span class="sessionTop">
                                    <span class="sessionName">
                                        <span class="kindTag group">群聊</span>{{ it.group.Name }}
                                    </span>
                                    <span class="sessionTime">{{ it.group.LastTime }}</span>
                                </span>
                                <span class="sessionPreview">
                                    <span v-if="it.group.MentionCount > 0" class="atMeTag">[有人@我]</span>{{ groupPreview(it.group) }}
                                </span>
                            </span>
                            <span v-if="it.group.UnreadCount > 0" class="unreadBadge" :class="{ muted: it.group.Muted }" :title="`${it.group.UnreadCount} 条未读${it.group.MentionCount > 0 ? `，其中 ${it.group.MentionCount} 条 @我` : ''}`">{{ it.group.UnreadCount > 9 ? '9+' : it.group.UnreadCount }}</span>
                            <span
                                class="sessionPin pinned"
                                role="button"
                                tabindex="0"
                                :aria-label="`取消置顶 ${it.group.Name}`"
                                title="取消置顶"
                                @click.stop="toggleGroupPin(it.group)"
                                @keydown.enter.stop.prevent="toggleGroupPin(it.group)"
                                @keydown.space.stop.prevent="toggleGroupPin(it.group)">
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                    <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                                </svg>
                            </span>
                            <span
                                class="sessionMute"
                                :class="{ muted: it.group.Muted }"
                                role="button"
                                tabindex="0"
                                :aria-label="it.group.Muted ? `取消免打扰 ${it.group.Name}` : `免打扰 ${it.group.Name}`"
                                :title="it.group.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                                @click.stop="toggleGroupMute(it.group)"
                                @keydown.enter.stop.prevent="toggleGroupMute(it.group)"
                                @keydown.space.stop.prevent="toggleGroupMute(it.group)">
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                    <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                    <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                    <path v-if="it.group.Muted" d="M3 3l18 18"/>
                                </svg>
                            </span>
                        </button>
                    </template>
                </div>
            </section>

            <section class="sessionSection">
                <div class="sectionHead">
                    <span class="sectionTitle">私聊</span>
                    <span class="sectionCount">{{ normalPrivate.length }}</span>
                </div>
                <div v-if="!loaded" class="emptyList">正在加载会话...</div>
                <div v-else-if="normalPrivate.length === 0" class="emptyList">暂无私聊会话</div>
                <div v-else class="sessionList">
                    <button
                        v-for="c in normalPrivate"
                        :key="`p-${c.UserId}`"
                        class="session"
                        @click="openPrivate(c)">
                        <img class="avatar" :src="c.Avatar || userDefaultAvatar" :alt="c.UserName + ' 头像'"/>
                        <span class="sessionBody">
                            <span class="sessionTop">
                                <span class="sessionName">{{ c.UserName }}</span>
                                <span class="sessionTime">{{ c.LastTime.slice(5) }}</span>
                            </span>
                            <span class="sessionPreview">{{ stickerPreviewText(c.LastContent) || '暂无消息' }}</span>
                        </span>
                        <span v-if="c.UnreadCount > 0" class="unreadBadge" :class="{ muted: c.Muted }" :title="`${c.UnreadCount} 条未读`">{{ c.UnreadCount > 9 ? '9+' : c.UnreadCount }}</span>
                        <span
                            class="sessionPin"
                            :class="{ pinned: c.Pinned }"
                            role="button"
                            tabindex="0"
                            :aria-label="c.Pinned ? `取消置顶 ${c.UserName}` : `置顶 ${c.UserName}`"
                            :title="c.Pinned ? '取消置顶' : '置顶会话'"
                            @click.stop="togglePrivatePin(c)"
                            @keydown.enter.stop.prevent="togglePrivatePin(c)"
                            @keydown.space.stop.prevent="togglePrivatePin(c)">
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                            </svg>
                        </span>
                        <span
                            class="sessionMute"
                            :class="{ muted: c.Muted }"
                            role="button"
                            tabindex="0"
                            :aria-label="c.Muted ? `取消免打扰 ${c.UserName}` : `免打扰 ${c.UserName}`"
                            :title="c.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                            @click.stop="togglePrivateMute(c)"
                            @keydown.enter.stop.prevent="togglePrivateMute(c)"
                            @keydown.space.stop.prevent="togglePrivateMute(c)">
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                <path v-if="c.Muted" d="M3 3l18 18"/>
                            </svg>
                        </span>
                    </button>
                </div>
            </section>

            <section class="sessionSection">
                <div class="sectionHead">
                    <span class="sectionTitle">群聊</span>
                    <span class="sectionCount">{{ normalGroup.length }}</span>
                </div>
                <div v-if="!loaded" class="emptyList">正在加载会话...</div>
                <div v-else-if="normalGroup.length === 0" class="emptyList">暂无群聊会话</div>
                <div v-else class="sessionList">
                    <button
                        v-for="g in normalGroup"
                        :key="`g-${g.GroupId}`"
                        class="session"
                        @click="openGroup(g)">
                        <img class="avatar" :src="g.Avatar || userDefaultAvatar" :alt="g.Name + ' 头像'"/>
                        <span class="sessionBody">
                            <span class="sessionTop">
                                <span class="sessionName">{{ g.Name }}</span>
                                <span class="sessionTime">{{ g.LastTime }}</span>
                            </span>
                            <span class="sessionPreview">
                                <span v-if="g.MentionCount > 0" class="atMeTag">[有人@我]</span>{{ groupPreview(g) }}
                            </span>
                        </span>
                        <span v-if="g.UnreadCount > 0" class="unreadBadge" :class="{ muted: g.Muted }" :title="`${g.UnreadCount} 条未读${g.MentionCount > 0 ? `，其中 ${g.MentionCount} 条 @我` : ''}`">{{ g.UnreadCount > 9 ? '9+' : g.UnreadCount }}</span>
                        <span
                            class="sessionPin"
                            :class="{ pinned: g.Pinned }"
                            role="button"
                            tabindex="0"
                            :aria-label="g.Pinned ? `取消置顶 ${g.Name}` : `置顶 ${g.Name}`"
                            :title="g.Pinned ? '取消置顶' : '置顶群聊'"
                            @click.stop="toggleGroupPin(g)"
                            @keydown.enter.stop.prevent="toggleGroupPin(g)"
                            @keydown.space.stop.prevent="toggleGroupPin(g)">
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                            </svg>
                        </span>
                        <span
                            class="sessionMute"
                            :class="{ muted: g.Muted }"
                            role="button"
                            tabindex="0"
                            :aria-label="g.Muted ? `取消免打扰 ${g.Name}` : `免打扰 ${g.Name}`"
                            :title="g.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                            @click.stop="toggleGroupMute(g)"
                            @keydown.enter.stop.prevent="toggleGroupMute(g)"
                            @keydown.space.stop.prevent="toggleGroupMute(g)">
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                <path v-if="g.Muted" d="M3 3l18 18"/>
                            </svg>
                        </span>
                    </button>
                </div>
            </section>
        </template>
    </div>
</template>

<style scoped lang="scss">
.chatAllPage {
    padding-top: 14px;
}
.pageHead {
    display: flex;
    align-items: flex-end;
    justify-content: space-between;
    gap: 16px;
    margin-bottom: 12px;
}
h1 {
    margin: 0;
    font-size: 24px;
    line-height: 1.2;
}
.subtitle {
    margin-top: 4px;
    color: #64748b;
    font-size: 13px;
}
.retentionNote {
    display: inline-flex;
    align-items: center;
    margin-top: 7px;
    padding: 3px 8px;
    border: 1px solid #dbeafe;
    border-radius: 999px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 12px;
}
.loginBox {
    padding: 48px 24px;
    border: 1px solid #e2e8f0;
    border-radius: 12px;
    background: #fff;
    text-align: center;
}
.loginBox h2 {
    margin: 0 0 8px;
    font-size: 20px;
}
.loginBox p {
    margin: 0 0 18px;
    color: #64748b;
    font-size: 14px;
}
.primaryBtn {
    padding: 8px 22px;
    border: none;
    border-radius: 6px;
    background: #2563eb;
    color: #fff;
    cursor: pointer;
}
.memberGate {
    border-color: #fde68a;
    background: #fffbeb;
}
.sessionSection {
    margin-bottom: 18px;
    border: 1px solid #dbe3ee;
    border-radius: 12px;
    background: #fff;
    box-shadow: 0 8px 28px rgba(15, 23, 42, .07);
    overflow: hidden;
}
.sectionHead {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 12px 16px;
    border-bottom: 1px solid #edf2f7;
}
.sectionTitle {
    color: #0f172a;
    font-size: 15px;
    font-weight: 700;
}
.sectionCount {
    display: inline-flex;
    min-width: 20px;
    height: 20px;
    align-items: center;
    justify-content: center;
    padding: 0 6px;
    border-radius: 10px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 12px;
    font-weight: 600;
}
.emptyList {
    padding: 28px 16px;
    color: #94a3b8;
    font-size: 13px;
    text-align: center;
}
.sessionList {
    display: flex;
    flex-direction: column;
}
.session {
    display: flex;
    width: 100%;
    gap: 8px;
    align-items: center;
    padding: 12px 16px;
    border: none;
    border-bottom: 1px solid #edf2f7;
    background: transparent;
    text-align: left;
    cursor: pointer;
}
.session:last-child {
    border-bottom: none;
}
.session:hover {
    background: #f1f5f9;
}
.avatar {
    display: inline-flex;
    width: 38px;
    height: 38px;
    flex: 0 0 38px;
    align-items: center;
    justify-content: center;
    border-radius: 50%;
    background: transparent;
    color: #fff;
    font-size: 15px;
    font-weight: 600;
    object-fit: contain;
    overflow: hidden;
}
.sessionBody {
    min-width: 0;
    flex: 1;
}
.sessionTop {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
}
.sessionName {
    overflow: hidden;
    color: #0f172a;
    font-size: 14px;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.kindTag {
    display: inline-flex;
    align-items: center;
    margin-right: 6px;
    padding: 1px 7px;
    border-radius: 6px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 11px;
    font-weight: 600;
}
.kindTag.group {
    background: #f0fdf4;
    color: #16a34a;
}
.sessionTime {
    flex-shrink: 0;
    color: #94a3b8;
    font-size: 11px;
}
.sessionPreview {
    display: block;
    overflow: hidden;
    margin-top: 4px;
    color: #64748b;
    font-size: 12px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.atMeTag {
    margin-right: 4px;
    color: #ef4444;
    font-weight: 600;
}
.sessionPin,
.sessionMute {
    display: inline-flex;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    padding: 2px;
    color: #94a3b8;
    line-height: 0;
    transition: 0.15s;
}
.sessionPin:hover,
.sessionMute:hover,
.sessionPin:focus-visible,
.sessionMute:focus-visible {
    color: #64748b;
}
.sessionPin.pinned {
    color: #f59e0b;
}
.sessionMute.muted {
    color: #ef4444;
}
.session:hover .sessionPin:not(.pinned),
.session:hover .sessionMute:not(.muted) {
    color: #475569;
}
.unreadBadge {
    display: inline-flex;
    min-width: 19px;
    height: 19px;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    padding: 0 5px;
    border-radius: 10px;
    background: #ef4444;
    color: #fff;
    font-size: 11px;
    font-weight: 600;
}
.unreadBadge.muted {
    background: #e2e8f0;
    color: #64748b;
}
</style>
