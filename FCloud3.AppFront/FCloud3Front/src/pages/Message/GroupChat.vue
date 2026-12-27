<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import jsfd from 'js-file-download';
import copy from 'copy-to-clipboard';
import { injectApi, injectPop } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { useMessageRoutesJump } from '@/pages/Message/routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import Loading from '@/components/Loading.vue';
import {
    GroupChatGroupItem,
    GroupChatHistory,
    GroupChatMember,
    GroupChatMessage,
    GroupChatReactor,
    GroupChatOnlineMember
} from '@/models/messages/groupChat';
import { ChatAttachmentType, ChatQuoteType } from '@/models/messages/chat';
import type { QuickSearchResultItem } from '@/models/etc/quickSearch';
import { CustomStickerItem } from '@/models/files/customSticker';
import { userDefaultAvatar } from '@/models/files/material';
import { UserType } from '@/models/identities/user';
import {
    ChatModerationStatus,
    ChatReportMessageKind
} from '@/models/messages/chatModeration';
import ReportChatDialog from '@/components/Message/ReportChatDialog.vue';
import ForwardChatDialog from '@/components/Message/ForwardChatDialog.vue';
import MessageSearchPanel from '@/components/Message/MessageSearchPanel.vue';
import ImagePreviewModal from '@/components/Message/ImagePreviewModal.vue';
import VoiceMessage from '@/components/Message/VoiceMessage.vue';
import { useVoiceRecorder } from '@/utils/composables/useVoiceRecorder';
import { toInternalRouteUrl } from '@/utils/routeLink';
import { ChatForwardSourceKind } from '@/models/messages/chatForward';
import {
    stickers,
    stickerToken,
    stickerKeyOf,
    stickerSrcOf,
    stickerPreviewText,
    stickerKindOf,
    customStickerToken
} from '@/utils/stickers';
import { formatMessageTime } from '@/utils/timeStamp';

const props = defineProps<{
    groupId?: string
}>()

const api = injectApi();
const pop = injectPop();
const idenStore = useIdentityInfoStore();
const { jumpToLogin, jumpToSelfUserCenter, jumpToUserCenter } = useIdentityRoutesJump();
const { jumpToChat } = useMessageRoutesJump();

interface SelectedQuote {
    Type: number
    TargetId: number
    Title: string
    TypeText: string
    Subtitle?: string
    Preview?: string
}

type QuoteSearchType = 'file' | 'material' | 'wiki';
const quoteSearchTypes: QuoteSearchType[] = ['file', 'material', 'wiki'];

//默认用户组的 id 是 0，所以「未选择用户组」改用 -1 表示
const groupId = computed(() => {
    const parsed = Number.parseInt(String(props.groupId ?? ''), 10);
    return Number.isFinite(parsed) && parsed >= 0 ? parsed : -1;
});
const loggedIn = computed(() => idenStore.iden.Id > 0);
const isMember = computed(() => idenStore.iden.Type >= UserType.Member);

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
const uploading = ref(false);
const draft = ref('');
const errorText = ref('');
const authChecked = ref(false);
const mentionOpen = ref(false);
const mentionFilter = ref('');
const searchOpen = ref(false);

interface UserActionTarget {
    Id: number
    Name: string
    Avatar: string
    Type: number
    IsOwner: boolean
}
const userActionOpen = ref(false);
const userActionTarget = ref<UserActionTarget | null>(null);
const userActionIsMember = computed(() => {
    const target = userActionTarget.value;
    if(!target)
        return false;
    return (history.value?.Members ?? []).some(x => x.Id === target.Id);
});
const userActionCanMention = computed(() => userActionIsMember.value && !isMuted.value);

const selectedQuote = ref<SelectedQuote | null>(null);
const voiceRecorder = useVoiceRecorder();
const voiceSending = ref(false);
const quotePanelOpen = ref(false);
const stickerPanelOpen = ref(false);
const stickerTab = ref<'default' | 'custom'>('default');
const customStickers = ref<CustomStickerItem[]>([]);
const customStickersLoading = ref(false);
const customPackFileInput = ref<HTMLInputElement>();
const quoteSearchType = ref<QuoteSearchType>('file');
const quoteKeyword = ref('');
const quoteResults = ref<QuickSearchResultItem[]>([]);
const quoteSearching = ref(false);
const quoteSearched = ref(false);
const quoteSearchError = ref('');

const imageUrls = ref<Record<number, string>>({});
const imageLoading = ref<Record<number, boolean>>({});
const imageErrors = ref<Record<number, boolean>>({});
const highlightedMessageId = ref(0);

const previewSrc = ref('');
const previewTitle = ref('');
function openImagePreview(m: GroupChatMessage) {
    if (!isImage(m) || !imageUrl(m.Id))
        return;
    previewSrc.value = imageUrl(m.Id);
    previewTitle.value = m.Attachment?.DisplayName || '';
}
function closeImagePreview() {
    previewSrc.value = '';
    previewTitle.value = '';
}

interface UnreadSummary {
    Count: number
    Images: number
    Files: number
    Mentions: number
}
const unreadSummary = ref<UnreadSummary | null>(null);
const firstUnreadId = ref(0);

const messagesEl = ref<HTMLElement>();
const composerEl = ref<HTMLTextAreaElement>();
const fileInputEl = ref<HTMLInputElement>();
const dragActive = ref(false);
let dragDepth = 0;

const showLogin = computed(() => authChecked.value && !loggedIn.value);
const showMemberOnly = computed(() => authChecked.value && loggedIn.value && !isMember.value);
const moderationStatus = ref<ChatModerationStatus>({
    CanChat: false, Muted: false, MuteUntil: '', ViolationCount: 0
});
const isMuted = computed(() => moderationStatus.value.Muted);
const muteUntilText = computed(() =>
    moderationStatus.value.MuteUntil || '稍后');
const isThread = computed(() => groupId.value >= 0);
const canSend = computed(() =>
    !sending.value && !uploading.value && !isMuted.value && isMember.value
    && groupId.value >= 0 && draft.value.length <= 512
    && (draft.value.trim().length > 0 || selectedQuote.value !== null));

const forwardOpen = ref(false);
const forwardMessageId = ref(0);
const forwardContext = ref('');

const reportOpen = ref(false);
const reportTitle = ref('');
const reportDetail = ref('');
const reportMessageId = ref(0);
const reportSubmitting = ref(false);
const reportError = ref('');
const title = computed(() => history.value?.GroupName || '用户组群发');
const memberCount = computed(() => history.value?.Members.length ?? 0);

// 当前打开了本群聊会话页面的成员（按群统计，与私聊在线口径分开）
const onlineMembers = ref<GroupChatOnlineMember[]>([]);
const onlinePopupOpen = ref(false);
const onlineCount = computed(() => onlineMembers.value.length);

async function refreshOnline() {
    if (groupId.value < 0)
        return;
    const res = await api.messages.groupChat.onlineMembers(groupId.value);
    if (res)
        onlineMembers.value = res.Members ?? [];
}

async function reportPresence() {
    if (!isMember.value || groupId.value < 0)
        return;
    await api.messages.groupChat.presence(groupId.value);
    await refreshOnline();
}

function openOnlinePopup() {
    if (onlineMembers.value.length === 0)
        return;
    onlinePopupOpen.value = true;
}

const mentionCandidates = computed(() => {
    const keyword = mentionFilter.value.trim().toLowerCase();
    return (history.value?.Members ?? [])
        .filter(x => x.Id !== idenStore.iden.Id)
        .filter(x => !keyword || x.Name.toLowerCase().includes(keyword));
});

let pollTimer: number | undefined;
let listTimer: number | undefined;
let onlineTimer: number | undefined;
let highlightTimer: number | undefined;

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

function formatSize(bytes: number): string {
    if (!bytes || bytes < 0)
        return '0 B';
    if (bytes < 1024)
        return `${bytes} B`;
    if (bytes < 1024 * 1024)
        return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

function attachmentLabel(m: GroupChatMessage): string {
    if (!m.Attachment)
        return '';
    if (m.Attachment.Type === ChatAttachmentType.Image)
        return '[图片]';
    if (m.Attachment.Type === ChatAttachmentType.Voice)
        return '[语音]';
    return `[文件] ${m.Attachment.DisplayName}`;
}

function copyMessageText(m: GroupChatMessage): string {
    const parts: string[] = [];
    if (stickerKeyOf(m.Content))
        parts.push('[表情]');
    else if (m.Content && m.Content.trim())
        parts.push(m.Content.trim());
    const attachment = attachmentLabel(m);
    if (attachment)
        parts.push(attachment);
    if (m.Quote && m.Quote.Available)
        parts.push(`引用${m.Quote.TypeText}：${m.Quote.Title}`);
    return parts.join('\n');
}

function copyMessage(m: GroupChatMessage) {
    const text = copyMessageText(m);
    if (!text) {
        pop.value?.show('无可复制的内容', 'failed');
        return;
    }
    copy(text);
    pop.value?.show('消息已复制', 'success');
}

function messagePreview(m: GroupChatMessage): string {
    if (stickerKeyOf(m.Content))
        return '[表情]';
    const text = (m.Content || '').replace(/\s+/g, ' ').trim();
    if (text)
        return text.length > 60 ? text.slice(0, 60) + '...' : text;
    const attachment = attachmentLabel(m);
    if (attachment)
        return attachment;
    if (m.Quote)
        return '[引用]';
    return '暂无内容';
}

function isImage(m: GroupChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.Image;
}

function isFile(m: GroupChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.File;
}

function isVoice(m: GroupChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.Voice;
}

function imageUrl(messageId: number): string {
    return imageUrls.value[messageId] || '';
}

function imageIsLoading(messageId: number): boolean {
    return !!imageLoading.value[messageId];
}

function imageHasError(messageId: number): boolean {
    return !!imageErrors.value[messageId];
}

function clearImageUrls() {
    for (const url of Object.values(imageUrls.value)) {
        URL.revokeObjectURL(url);
    }
    imageUrls.value = {};
    imageLoading.value = {};
    imageErrors.value = {};
}

async function loadAttachmentImage(m: GroupChatMessage) {
    if (!isImage(m) || imageUrls.value[m.Id] || imageLoading.value[m.Id] || imageErrors.value[m.Id])
        return;
    imageLoading.value[m.Id] = true;
    const blob = await api.messages.groupChat.downloadAttachment(m.Id);
    imageLoading.value[m.Id] = false;
    if (blob) {
        imageUrls.value[m.Id] = URL.createObjectURL(blob);
    } else {
        imageErrors.value[m.Id] = true;
    }
}

function queueImageLoads(list: GroupChatMessage[]) {
    for (const m of list) {
        if (isImage(m))
            void loadAttachmentImage(m);
    }
}

async function downloadAttachment(m: GroupChatMessage) {
    if (!m.Attachment)
        return;
    const blob = await api.messages.groupChat.downloadAttachment(m.Id);
    if (blob)
        jsfd(blob, m.Attachment.DisplayName);
}

function quoteTypeText(type: QuoteSearchType): string {
    if (type === 'file')
        return '文件';
    if (type === 'material')
        return '素材';
    return '词条';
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

function resetUnreadSummary() {
    unreadSummary.value = null;
    firstUnreadId.value = 0;
}

function applyServerUnreadSummary(res: GroupChatHistory) {
    if (res.UnreadCount <= 0) {
        resetUnreadSummary();
        return;
    }
    unreadSummary.value = {
        Count: res.UnreadCount,
        Images: res.UnreadImageCount,
        Files: res.UnreadFileCount,
        Mentions: res.UnreadMentionCount
    };
    firstUnreadId.value = res.FirstUnreadMessageId;
}

function collectUnread(items: GroupChatMessage[]) {
    const incoming = items.filter(x => !x.FromMe);
    if (incoming.length === 0)
        return;
    if (!unreadSummary.value)
        unreadSummary.value = { Count: 0, Images: 0, Files: 0, Mentions: 0 };
    const summary = unreadSummary.value;
    summary.Count += incoming.length;
    for (const m of incoming) {
        if (m.Attachment?.Type === ChatAttachmentType.Image)
            summary.Images++;
        else if (m.Attachment?.Type === ChatAttachmentType.File)
            summary.Files++;
        if (m.Mentions.some(x => x.UserId === idenStore.iden.Id))
            summary.Mentions++;
    }
    if (firstUnreadId.value === 0)
        firstUnreadId.value = Math.min(...incoming.map(x => x.Id));
}

function scrollToFirstUnread() {
    void nextTick(() => {
        const area = messagesEl.value;
        if (!area || firstUnreadId.value <= 0)
            return;
        const target = document.getElementById(`group-message-${firstUnreadId.value}`);
        if (!target)
            return;
        const areaRect = area.getBoundingClientRect();
        const targetRect = target.getBoundingClientRect();
        area.scrollTop += targetRect.top - areaRect.top - 58;
    });
}

async function markGroupRead() {
    if (groupId.value < 0)
        return;
    await api.messages.groupChat.markRead(groupId.value);
}

function sortGroups() {
    groups.value.sort((a, b) =>
        Number(b.Pinned) - Number(a.Pinned)
        || b.LastTime.localeCompare(a.LastTime)
        || a.Name.localeCompare(b.Name, 'zh-CN'));
}

async function loadGroups() {
    if (!isMember.value || groupsLoading.value)
        return;
    groupsLoading.value = true;
    const res = await api.messages.groupChat.groups();
    groupsLoading.value = false;
    groups.value = res ?? [];
    sortGroups();
    groupsLoaded.value = true;
}

async function toggleGroupPin(group: GroupChatGroupItem) {
    const next = !group.Pinned;
    group.Pinned = next;
    sortGroups();
    const ok = await api.messages.groupChat.setPinned(group.GroupId, next);
    if (!ok) {
        group.Pinned = !next;
        sortGroups();
        errorText.value = '置顶状态保存失败';
    }
}

async function toggleGroupMute(group: GroupChatGroupItem) {
    const next = !group.Muted;
    group.Muted = next;
    const ok = await api.messages.groupChat.setMuted(group.GroupId, next);
    if (!ok) {
        group.Muted = !next;
        errorText.value = '免打扰状态保存失败';
    }
}

function resetQuoteState() {
    selectedQuote.value = null;
    quotePanelOpen.value = false;
    quoteKeyword.value = '';
    quoteResults.value = [];
    quoteSearched.value = false;
    quoteSearchError.value = '';
}

async function loadGroup(initial = true) {
    if (!isMember.value || groupId.value < 0)
        return;
    if (initial) {
        history.value = undefined;
        messages.value = [];
        historyLoaded.value = false;
        historyError.value = '';
        clearImageUrls();
        resetQuoteState();
        resetUnreadSummary();
        mentionOpen.value = false;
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
    void reportPresence();
    if (initial)
        applyServerUnreadSummary(res);
    queueImageLoads(res.Items);
    if (initial) {
        await markGroupRead();
        if (firstUnreadId.value > 0)
            scrollToFirstUnread();
        else
            await scrollBottom(true);
    } else {
        await scrollBottom(true);
    }
}

async function refreshNew() {
    if (!isMember.value || groupId.value < 0 || !historyLoaded.value || loadingNew.value)
        return;
    const targetGroupId = groupId.value;
    const lastId = messages.value.length > 0
        ? messages.value[messages.value.length - 1].Id
        : 0;
    loadingNew.value = true;
    try {
        const res = await api.messages.groupChat.messages(targetGroupId, 0, lastId);
        if (!res || targetGroupId !== groupId.value || !historyLoaded.value)
            return;
        const incoming = res.Items.filter(x => !messages.value.some(m => m.Id === x.Id));
        if (incoming.length === 0)
            return;
        const shouldScroll = isNearBottom();
        const hasPeerMessage = incoming.some(x => !x.FromMe);
        if (hasPeerMessage && shouldScroll)
            resetUnreadSummary();
        if (history.value) {
            history.value.GroupName = res.GroupName;
            history.value.OwnerId = res.OwnerId;
            history.value.Members = res.Members;
        } else {
            history.value = res;
        }
        messages.value.push(...incoming);
        collectUnread(incoming);
        queueImageLoads(incoming);
        await markGroupRead();
        if (shouldScroll)
            await scrollBottom(true);
    } finally {
        loadingNew.value = false;
    }
}

async function loadOlder() {
    if (!history.value || !history.value.HasMore || loadingOlder.value || messages.value.length === 0)
        return;
    const targetGroupId = groupId.value;
    const firstId = messages.value[0].Id;
    const el = messagesEl.value;
    const oldHeight = el?.scrollHeight ?? 0;
    const oldTop = el?.scrollTop ?? 0;
    loadingOlder.value = true;
    const res = await api.messages.groupChat.messages(targetGroupId, firstId, 0);
    loadingOlder.value = false;
    if (!res || targetGroupId !== groupId.value)
        return;
    history.value = res;
    messages.value.unshift(...res.Items);
    queueImageLoads(res.Items);
    await nextTick();
    if (el)
        el.scrollTop = oldTop + (el.scrollHeight - oldHeight);
}

async function loadModerationStatus() {
    if (!isMember.value)
        return;
    const res = await api.messages.chatModeration.status();
    if (res)
        moderationStatus.value = res;
}

function openForward(m: GroupChatMessage) {
    if(!isMember.value || isMuted.value)
        return;
    forwardMessageId.value = m.Id;
    forwardContext.value = `“${title.value}”的群聊消息`;
    forwardOpen.value = true;
}

function openReport(m: GroupChatMessage) {
    if (m.FromMe || !isMember.value || m.SenderType === UserType.StationMaster)
        return;
    reportMessageId.value = m.Id;
    reportTitle.value = `“${m.SenderName}”在“${title.value}”的群发消息`;
    reportDetail.value = messagePreview(m);
    reportError.value = '';
    reportOpen.value = true;
}

async function submitReport(reason: string) {
    if (reportSubmitting.value)
        return;
    reportSubmitting.value = true;
    reportError.value = '';
    const ok = await api.messages.chatModeration.report(
        ChatReportMessageKind.Group, reportMessageId.value, reason
    );
    reportSubmitting.value = false;
    if (ok) {
        reportOpen.value = false;
        reportMessageId.value = 0;
        return;
    }
    reportError.value = '提交失败，请稍后再试';
}

async function send() {
    if (!canSend.value)
        return;
    errorText.value = '';
    sending.value = true;
    const content = draft.value.trim();
    const quote = selectedQuote.value;
    const res = await api.messages.groupChat.send(
        groupId.value,
        content,
        quote?.Type ?? ChatQuoteType.None,
        quote?.TargetId ?? 0
    );
    sending.value = false;
    if (!res) {
        errorText.value = '发送失败，请稍后再试。';
        void loadModerationStatus();
        return;
    }
    messages.value.push(res);
    draft.value = '';
    selectedQuote.value = null;
    quotePanelOpen.value = false;
    mentionOpen.value = false;
    await scrollBottom(true);
}

function toggleStickerPanel() {
    stickerPanelOpen.value = !stickerPanelOpen.value;
    if (stickerPanelOpen.value) {
        quotePanelOpen.value = false;
        mentionOpen.value = false;
        void loadCustomStickers();
    }
}

function selectStickerTab(tab: 'default' | 'custom') {
    stickerTab.value = tab;
    if (tab === 'custom')
        void loadCustomStickers();
}

async function loadCustomStickers() {
    if (customStickersLoading.value)
        return;
    customStickersLoading.value = true;
    const list = await api.files.customSticker.index();
    customStickersLoading.value = false;
    customStickers.value = list ?? [];
}

async function sendDefaultSticker(key: string) {
    await sendStickerToken(stickerToken(key));
}

async function sendCustomSticker(item: CustomStickerItem) {
    const fileName = item.Src.split('/').pop() || '';
    await sendStickerToken(customStickerToken(fileName));
}

async function sendStickerToken(token: string) {
    if (!isMember.value || isMuted.value || sending.value || groupId.value < 0)
        return;
    errorText.value = '';
    sending.value = true;
    const res = await api.messages.groupChat.send(
        groupId.value,
        token,
        ChatQuoteType.None,
        0
    );
    sending.value = false;
    if (!res) {
        errorText.value = '发送失败，请稍后再试。';
        void loadModerationStatus();
        return;
    }
    messages.value.push(res);
    await scrollBottom(true);
}

// ===== 双击消息弹出快捷回复表情（类似 QQ）=====
const QUICK_REPLY_GAP = 1000;
const quickReplyTarget = ref<GroupChatMessage | null>(null);
let quickReplyClicks = 0;
let quickReplyTimer: number | undefined;

/** 快捷回复面板使用系统默认表情（QQ 小表情优先），横向滚动展示 */
const quickReplyStickers = computed(() => {
    const qq = stickers.filter(s => /^qq/.test(s.Key));
    return qq.length > 0 ? qq.slice(0, 40) : stickers.slice(0, 40);
});

/** 目标消息靠近列表顶部时，面板改为向下展开，避免被列表上沿裁切 */
const quickReplyBelow = ref(false);

async function onBubbleClick(m: GroupChatMessage, ev?: MouseEvent) {
    // 已在本条消息上展开快捷表情：再点一次关闭
    if (quickReplyTarget.value && quickReplyTarget.value.Id === m.Id) {
        closeQuickReply();
        return;
    }
    // currentTarget 在 await 之后会被置空，需同步捕获所在行
    const rowEl = (ev?.currentTarget as HTMLElement | null)?.closest('.messageRow') as HTMLElement | null;
    quickReplyClicks++;
    window.clearTimeout(quickReplyTimer);
    if (quickReplyClicks >= 2) {
        quickReplyTarget.value = m;
        quickReplyClicks = 0;
        quickReplyTimer = undefined;
        await nextTick();
        const listEl = document.querySelector('.messageList');
        if (rowEl && listEl) {
            const rowRect = rowEl.getBoundingClientRect();
            const listRect = listEl.getBoundingClientRect();
            quickReplyBelow.value = rowRect.top - 72 < listRect.top;
        } else {
            quickReplyBelow.value = false;
        }
    } else {
        quickReplyTimer = window.setTimeout(() => { quickReplyClicks = 0; }, QUICK_REPLY_GAP);
    }
}

function closeQuickReply() {
    quickReplyTarget.value = null;
    quickReplyBelow.value = false;
    quickReplyClicks = 0;
    window.clearTimeout(quickReplyTimer);
}

async function toggleReaction(m: GroupChatMessage, emojiKey: string) {
    if (groupId.value < 0 || m.Id <= 0)
        return;
    const res = await api.messages.groupChat.reaction(m.Id, emojiKey);
    if (res)
        m.Reactions = res;
}

async function quickReplySticker(key: string) {
    const target = quickReplyTarget.value;
    closeQuickReply();
    if (target)
        await toggleReaction(target, key);
}

// ===== 表情回应名单弹窗（长按标签查看谁回应了该表情）=====
const reactorPopup = ref<{ messageId: number; emojiKey: string; reactors: GroupChatReactor[] } | null>(null);
let reactionPressTimer: number | undefined;
let reactionLongPressed = false;

function onReactionPressStart(m: GroupChatMessage, emojiKey: string) {
    reactionLongPressed = false;
    window.clearTimeout(reactionPressTimer);
    reactionPressTimer = window.setTimeout(() => {
        reactionLongPressed = true;
        void openReactors(m, emojiKey);
    }, 500);
}

function onReactionPressEnd() {
    window.clearTimeout(reactionPressTimer);
}

async function onReactionChipClick(m: GroupChatMessage, emojiKey: string) {
    if (reactionLongPressed) {
        reactionLongPressed = false;
        return;
    }
    await toggleReaction(m, emojiKey);
}

async function openReactors(m: GroupChatMessage, emojiKey: string) {
    const list = await api.messages.groupChat.reactors(m.Id, emojiKey);
    reactorPopup.value = { messageId: m.Id, emojiKey, reactors: list ?? [] };
}

function closeReactorPopup() {
    reactorPopup.value = null;
}

function onQuickReplyDocClick(ev: MouseEvent) {
    if (!quickReplyTarget.value)
        return;
    const el = ev.target as HTMLElement;
    if (el.closest('.quickReplyPanel') || el.closest('.quickReplyBubble'))
        return;
    closeQuickReply();
}

function chooseCustomStickerFile() {
    customPackFileInput.value?.click();
}

async function uploadCustomSticker(ev: Event) {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file)
        return;
    const id = await api.files.customSticker.add(file);
    if (id)
        await loadCustomStickers();
}

async function saveAsSticker(m: GroupChatMessage) {
    const id = await api.files.customSticker.addFromMessage(m.Id, true);
    if (id)
        await loadCustomStickers();
}

async function removeCustomSticker(item: CustomStickerItem) {
    const ok = await api.files.customSticker.delete(item.Id);
    if (ok)
        await loadCustomStickers();
}

function chooseFile() {
    fileInputEl.value?.click();
}

async function uploadAttachment(file: File, note: string, quote: typeof selectedQuote.value) {
    if (groupId.value < 0)
        return null;
    errorText.value = '';
    uploading.value = true;
    const res = await api.messages.groupChat.sendAttachment(
        groupId.value,
        file,
        note,
        quote?.Type ?? ChatQuoteType.None,
        quote?.TargetId ?? 0
    );
    uploading.value = false;
    if (!res) {
        errorText.value = '发送失败，请检查文件大小或稍后再试。';
        return null;
    }
    messages.value.push(res);
    queueImageLoads([res]);
    draft.value = '';
    selectedQuote.value = null;
    quotePanelOpen.value = false;
    mentionOpen.value = false;
    await scrollBottom(true);
    return res;
}

async function sendAttachment(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || groupId.value < 0)
        return;
    await uploadAttachment(file, draft.value.trim(), selectedQuote.value);
}

const canVoice = computed(() =>
    !isMuted.value && isMember.value && groupId.value >= 0 && !voiceRecorder.notSupported);

function startVoiceRecord() {
    if (!canVoice.value || voiceSending.value) return;
    voiceRecorder.start();
}

function cancelVoiceRecord() {
    voiceRecorder.cancel();
}

async function sendVoiceRecord() {
    if (!canVoice.value || voiceSending.value) return;
    const blob = await voiceRecorder.stop();
    if (!blob || blob.size === 0) {
        voiceRecorder.cancel();
        return;
    }
    voiceSending.value = true;
    const file = voiceRecorder.buildFile(blob);
    await uploadAttachment(file, '', selectedQuote.value);
    voiceSending.value = false;
}

function onVoiceRecordClick() {
    if (voiceRecorder.recording.value)
        void sendVoiceRecord();
    else
        startVoiceRecord();
}

async function uploadDroppedFiles(files: File[]) {
    if (groupId.value < 0 || uploading.value || files.length === 0)
        return;
    const quote = selectedQuote.value;
    const note = draft.value.trim();
    let first = true;
    for (const file of files) {
        const res = await uploadAttachment(file, first ? note : '', quote);
        first = false;
        if (!res)
            break;
    }
}

function dropHasFiles(e: DragEvent) {
    return Array.from(e.dataTransfer?.types ?? []).includes('Files');
}

function onDragEnter(e: DragEvent) {
    if (!dropHasFiles(e))
        return;
    e.preventDefault();
    dragDepth++;
    dragActive.value = true;
}

function onDragOver(e: DragEvent) {
    if (dropHasFiles(e))
        e.preventDefault();
}

function onDragLeave(e: DragEvent) {
    if (!dropHasFiles(e))
        return;
    dragDepth--;
    if (dragDepth <= 0) {
        dragDepth = 0;
        dragActive.value = false;
    }
}

function onDrop(e: DragEvent) {
    e.preventDefault();
    dragDepth = 0;
    dragActive.value = false;
    const files = Array.from(e.dataTransfer?.files ?? []);
    if (files.length > 0)
        void uploadDroppedFiles(files);
}

function onKeydown(e: KeyboardEvent) {
    if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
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
        quotePanelOpen.value = false;
    }
}

async function insertMention(member: Pick<GroupChatMember, 'Id' | 'Name'>) {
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

function openUserActions(m: GroupChatMessage) {
    if(m.FromMe)
        return;
    const member = history.value?.Members.find(x => x.Id === m.SenderId);
    userActionTarget.value = {
        Id: m.SenderId,
        Name: m.SenderName,
        Avatar: m.SenderAvatar,
        Type: m.SenderType,
        IsOwner: member?.IsOwner ?? false
    };
    userActionOpen.value = true;
    mentionOpen.value = false;
    quotePanelOpen.value = false;
}
function closeUserActions() {
    userActionOpen.value = false;
}
function mentionUserAction() {
    const target = userActionTarget.value;
    if(!target || !userActionCanMention.value)
        return;
    closeUserActions();
    insertMention({ Id: target.Id, Name: target.Name });
}
function profileUserAction() {
    const target = userActionTarget.value;
    if(!target)
        return;
    closeUserActions();
    jumpToUserCenter(target.Name);
}
function privateChatUserAction() {
    const target = userActionTarget.value;
    if(!target)
        return;
    closeUserActions();
    jumpToChat(target.Id);
}

function toggleMention() {
    mentionOpen.value = !mentionOpen.value;
    mentionFilter.value = '';
    if (mentionOpen.value)
        quotePanelOpen.value = false;
}

function toggleQuotePanel() {
    quotePanelOpen.value = !quotePanelOpen.value;
    quoteSearchError.value = '';
    if (quotePanelOpen.value) {
        mentionOpen.value = false;
        nextTick(() => composerEl.value?.blur());
    }
}

function clearSelectedQuote() {
    selectedQuote.value = null;
}

function selectQuoteSearchType(type: QuoteSearchType) {
    quoteSearchType.value = type;
    quoteResults.value = [];
    quoteSearched.value = false;
    quoteSearchError.value = '';
}

async function searchQuote() {
    const keyword = quoteKeyword.value.trim();
    if (!keyword) {
        quoteSearchError.value = '请输入名称后再搜索';
        quoteResults.value = [];
        quoteSearched.value = false;
        return;
    }
    quoteSearchError.value = '';
    quoteSearching.value = true;
    quoteSearched.value = false;
    let res;
    if (quoteSearchType.value === 'file')
        res = await api.etc.quickSearch.fileItem(keyword);
    else if (quoteSearchType.value === 'material')
        res = await api.etc.quickSearch.material(keyword);
    else
        res = await api.etc.quickSearch.wikiItem(keyword, 0);
    quoteSearching.value = false;
    quoteSearched.value = true;
    if (!res) {
        quoteSearchError.value = '搜索失败，请稍后再试';
        quoteResults.value = [];
        return;
    }
    quoteResults.value = res.Items;
}

function onQuoteKeywordKeydown(event: KeyboardEvent) {
    if (event.key !== 'Enter' || event.isComposing)
        return;
    event.preventDefault();
    searchQuote();
}

function chooseQuoteItem(item: QuickSearchResultItem) {
    const type = quoteSearchType.value;
    selectedQuote.value = {
        Type: type === 'file'
            ? ChatQuoteType.File
            : type === 'material' ? ChatQuoteType.Material : ChatQuoteType.Wiki,
        TargetId: item.Id,
        Title: item.Name,
        TypeText: quoteTypeText(type),
        Subtitle: `ID:${item.Id}`
    };
    quotePanelOpen.value = false;
    quoteKeyword.value = '';
    quoteResults.value = [];
    quoteSearched.value = false;
    composerEl.value?.focus();
}

function selectMessageQuote(m: GroupChatMessage) {
    selectedQuote.value = {
        Type: ChatQuoteType.GroupMessage,
        TargetId: m.Id,
        Title: m.FromMe ? '我' : m.SenderName,
        TypeText: '群发消息',
        Preview: messagePreview(m)
    };
    quotePanelOpen.value = false;
    mentionOpen.value = false;
    composerEl.value?.focus();
}

function openQuote(q: NonNullable<GroupChatMessage['Quote']>) {
    if (!q.Available)
        return;
    if (q.Type === ChatQuoteType.GroupMessage) {
        scrollToQuotedMessage(q.TargetId);
        return;
    }
    if (q.Src) {
        window.open(q.Src, '_blank');
        return;
    }
    const target = toInternalRouteUrl(q.Url);
    if (target)
        window.open(target, '_blank');
}

function scrollToQuotedMessage(messageId: number) {
    const el = document.getElementById(`group-message-${messageId}`);
    if (!el)
        return;
    el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    highlightedMessageId.value = messageId;
    if (highlightTimer)
        window.clearTimeout(highlightTimer);
    highlightTimer = window.setTimeout(() => {
        highlightedMessageId.value = 0;
    }, 1800);
}

function jumpToMessage(messageId: number) {
    const exist = messages.value.find(x => x.Id === messageId);
    if (exist) {
        scrollToQuotedMessage(messageId);
        return;
    }
    void loadGroup(false);
    nextTick(() => scrollToQuotedMessage(messageId));
}

async function refreshView() {
    if (!isMember.value) {
        groups.value = [];
        history.value = undefined;
        groupsLoaded.value = true;
        return;
    }
    void loadModerationStatus();
    if (isThread.value)
        await loadGroup(true);
    else {
        onlineMembers.value = [];
        onlinePopupOpen.value = false;
        await loadGroups();
    }
}

function syncVisibleGroupChat() {
    if (document.hidden || !isMember.value)
        return;
    if (groupId.value >= 0) {
        if (historyLoaded.value)
            void refreshNew();
    } else {
        void loadGroups();
    }
}

watch(
    () => props.groupId,
    () => {
        if (authChecked.value)
            refreshView();
    }
);

watch(
    [() => idenStore.iden.Id, () => idenStore.iden.Type],
    ([id]) => {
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
        void loadModerationStatus();
    }, 500);
    pollTimer = window.setInterval(() => {
        if (!document.hidden && groupId.value >= 0 && historyLoaded.value)
            refreshNew();
    }, 500);
    listTimer = window.setInterval(() => {
        if (!document.hidden && groupId.value < 0) {
            loadGroups();
            loadModerationStatus();
        }
    }, 10000);
    onlineTimer = window.setInterval(() => {
        if (!document.hidden && groupId.value >= 0 && historyLoaded.value)
            void reportPresence();
    }, 5000);
    document.addEventListener('visibilitychange', syncVisibleGroupChat);
    window.addEventListener('focus', syncVisibleGroupChat);
    document.addEventListener('click', onQuickReplyDocClick);
});

onUnmounted(() => {
    document.body.classList.remove('chatPageOpen');
    document.removeEventListener('visibilitychange', syncVisibleGroupChat);
    window.removeEventListener('focus', syncVisibleGroupChat);
    document.removeEventListener('click', onQuickReplyDocClick);
    if (pollTimer)
        window.clearInterval(pollTimer);
    if (listTimer)
        window.clearInterval(listTimer);
    if (onlineTimer)
        window.clearInterval(onlineTimer);
    if (highlightTimer)
        window.clearTimeout(highlightTimer);
    clearImageUrls();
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

        <div v-else-if="showMemberOnly" class="loginBox memberGate">
            <h2>聊天仅限会员及以上使用</h2>
            <p>你当前是游客身份，升级为会员后即可使用私聊和组内群发。</p>
            <button class="primaryBtn" @click="jumpToSelfUserCenter">查看我的用户中心</button>
        </div>

        <template v-else-if="!isThread">
            <div class="pageHead">
                <div>
                    <h1>用户组群发</h1>
                    <div class="subtitle">向所在用户组的全部成员发送消息，支持图片文件与内容引用，输入 @ 可提及成员</div>
                    <div class="retentionNote">聊天记录完整保留，不支持删除或撤回</div>
                </div>
                <div class="headActions">
                    <RouterLink class="privateChatLink" to="/Chat">去私聊</RouterLink>
                    <RouterLink class="userListLink" to="/UserGroup">我的用户组</RouterLink>
                </div>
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
                    <div class="groupAvatar">
                        <img v-if="g.Avatar" :src="g.Avatar" :alt="g.Name + ' 头像'"/>
                        <span v-else>{{ g.Name.slice(0, 1) }}</span>
                    </div>
                    <div class="groupInfo">
                        <div class="groupName">{{ g.Name }}</div>
                        <div class="groupMeta">{{ g.MemberCount }} 名成员</div>
                        <div class="lastMessage">
                            <span v-if="g.MentionCount > 0" class="atMeTag">[有人@我]</span><span v-if="g.LastMessage && g.LastSenderName && !g.LastFromMe" class="lastSender">{{ g.LastSenderName }}:</span><span>{{ stickerPreviewText(g.LastMessage) || '暂无群发消息' }}</span>
                        </div>
                    </div>
                    <div class="groupRight">
                        <div class="groupRightHead">
                            <span class="lastTime">{{ g.LastTime }}</span>
                            <span
                                class="groupPin"
                                :class="{ pinned: g.Pinned }"
                                role="button"
                                tabindex="0"
                                :aria-label="g.Pinned ? `取消置顶 ${g.Name}` : `置顶 ${g.Name}`"
                                :title="g.Pinned ? '取消置顶' : '置顶群聊'"
                                @click.prevent.stop="toggleGroupPin(g)"
                                @keydown.enter.prevent.stop="toggleGroupPin(g)"
                                @keydown.space.prevent.stop="toggleGroupPin(g)"
                            >
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                    <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                                </svg>
                            </span>
                            <span
                                class="groupMute"
                                :class="{ muted: g.Muted }"
                                role="button"
                                tabindex="0"
                                :aria-label="g.Muted ? `取消免打扰 ${g.Name}` : `免打扰 ${g.Name}`"
                                :title="g.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                                @click.prevent.stop="toggleGroupMute(g)"
                                @keydown.enter.prevent.stop="toggleGroupMute(g)"
                                @keydown.space.prevent.stop="toggleGroupMute(g)"
                            >
                                <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                    <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                    <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                    <path v-if="g.Muted" d="M3 3l18 18"/>
                                </svg>
                            </span>
                        </div>
                        <div class="enter">进入 ›</div>
                        <span
                            v-if="g.UnreadCount > 0"
                            class="unreadBadge"
                            :class="{ muted: g.Muted }"
                            :title="`${g.UnreadCount} 条未读${g.MentionCount > 0 ? `，其中 ${g.MentionCount} 条 @我` : ''}`"
                        >{{ g.UnreadCount > 9 ? '9+' : g.UnreadCount }}</span>
                    </div>
                </RouterLink>
            </div>
        </template>

        <template v-else>
            <div class="threadHead">
                <RouterLink class="backToGroups" to="/GroupChat">‹ 用户组群发</RouterLink>
                <div class="threadAvatar">
                    <img v-if="history?.GroupAvatar" :src="history.GroupAvatar" :alt="title + ' 头像'"/>
                    <span v-else>{{ title.slice(0, 1) }}</span>
                </div>
                <div class="threadTitle">
                    <h1>{{ title }}</h1>
                    <div class="subtitle">
                        <span>{{ history ? `${memberCount} 名成员` : '仅组内正式成员可见' }}</span>
                        <button
                            v-if="history"
                            class="onlineChip"
                            :title="onlineCount > 0 ? '查看当前在本群聊页面的成员' : '当前没有其他成员在本群聊页面'"
                            @click="openOnlinePopup"
                        >
                            <span class="onlineDot"></span>在线 {{ onlineCount }}
                        </button>
                        <span class="subtitleTail">· 组内群发</span>
                    </div>
                    <div class="retentionNote">聊天记录完整保留，不支持删除或撤回</div>
                </div>
                <div class="threadActions">
                    <button class="searchOpenBtn" title="查找聊天记录" @click="searchOpen = true">查找记录</button>
                    <RouterLink class="privateChatLink compact" to="/Chat">去私聊</RouterLink>
                    <RouterLink class="groupDetailLink" :to="`/UserGroup/${groupId}`">用户组详情</RouterLink>
                </div>
            </div>

            <MessageSearchPanel
                v-if="searchOpen"
                mode="group"
                :target-id="groupId"
                :members="history?.Members ?? []"
                @close="searchOpen = false"
                @jump="jumpToMessage" />

            <div v-if="historyError" class="emptyBox">
                <div>{{ historyError }}</div>
                <RouterLink to="/GroupChat">返回用户组列表</RouterLink>
            </div>
            <div v-else-if="!historyLoaded" class="loadingWrap"><Loading></Loading></div>
            <div v-else class="threadBody"
                @dragenter="onDragEnter" @dragover="onDragOver"
                @dragleave="onDragLeave" @drop="onDrop">
                <div v-if="dragActive" class="dropOverlay">
                    <div class="dropOverlayBox">松开鼠标，上传图片 / 文件</div>
                </div>
                <div ref="messagesEl" class="messageList">
                    <button
                        v-if="unreadSummary && unreadSummary.Count > 0"
                        class="unreadGuide"
                        title="跳到本次新消息开始处"
                        @click="scrollToFirstUnread"
                    >
                        <span class="unreadGuideMain">{{ unreadSummary.Count }} 条新消息</span>
                        <span v-if="unreadSummary.Images > 0" class="unreadGuideChip">{{ unreadSummary.Images }} 张新图片</span>
                        <span v-if="unreadSummary.Files > 0" class="unreadGuideChip">{{ unreadSummary.Files }} 个新文件</span>
                        <span v-if="unreadSummary.Mentions > 0" class="unreadGuideChip mentionChip">@我 {{ unreadSummary.Mentions }} 条</span>
                        <span class="unreadGuideMore">查看 ›</span>
                    </button>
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
                        :id="`group-message-${m.Id}`"
                        :key="m.Id"
                    >
                        <div v-if="firstUnreadId > 0 && m.Id === firstUnreadId" class="unreadDivider">
                            <span>以下是新消息</span>
                        </div>
                        <div
                            class="messageRow"
                            :class="{ mine: m.FromMe, quotedHighlight: highlightedMessageId === m.Id }"
                        >
                        <div
                            v-if="quickReplyTarget && quickReplyTarget.Id === m.Id"
                            class="quickReplyPanel"
                            :class="{ below: quickReplyBelow }"
                            @click.stop
                        >
                            <button
                                v-for="s in quickReplyStickers"
                                :key="s.Key"
                                class="quickReplyItem"
                                :title="s.Name"
                                @click="quickReplySticker(s.Key)"
                            >
                                <img :src="`/stickers/${s.Key}`" :alt="s.Name"/>
                            </button>
                        </div>
                        <img
                            class="messageAvatar"
                            :class="{ actionable: !m.FromMe }"
                            :src="m.SenderAvatar || userDefaultAvatar"
                            :alt="m.SenderName + ' 头像'"
                            :title="m.FromMe ? m.SenderName : '点击头像：提及、查看主页或发起私聊'"
                            :tabindex="m.FromMe ? undefined : 0"
                            :role="m.FromMe ? undefined : 'button'"
                            @click="openUserActions(m)"
                            @keydown.enter.prevent="openUserActions(m)"
                            @keydown.space.prevent="openUserActions(m)"
                        />
                        <div class="messageMain">
                            <div class="messageMeta">
                                <span class="senderName">{{ m.FromMe ? '我' : m.SenderName }}</span>
                                <span class="messageTime">{{ formatMessageTime(m.Time) }}</span>
                                <button class="quoteAction" @click="selectMessageQuote(m)">引用</button>
                                <button class="quoteAction" @click="copyMessage(m)">复制</button>
                                <button
                                    v-if="isImage(m) || stickerKindOf(m.Content) === 'custom'"
                                    class="quoteAction"
                                    title="保存到我的表情包"
                                    @click="saveAsSticker(m)">存为表情</button>
                                <button class="quoteAction" :disabled="isMuted" @click="openForward(m)">转发</button>
                                <button v-if="!m.FromMe && m.SenderType !== UserType.StationMaster" class="quoteAction reportAction" @click="openReport(m)">举报</button>
                            </div>
                            <div class="bubble quickReplyBubble" :class="{ attachmentBubble: !!m.Attachment }" @click="onBubbleClick(m, $event)">
                                <div v-if="m.ForwardFrom" class="forwardTag">本消息转发自 {{ m.ForwardFrom }}</div>
                                <button
                                    v-if="m.Quote"
                                    class="quoteCard"
                                    :class="{ deleted: !m.Quote.Available }"
                                    :disabled="!m.Quote.Available"
                                    @click="openQuote(m.Quote)"
                                >
                                    <span class="quoteType">{{ m.Quote.TypeText }}</span>
                                    <span class="quoteMain">
                                        <strong>{{ m.Quote.Title }}</strong>
                                        <span v-if="m.Quote.Preview" class="quotePreview">{{ stickerPreviewText(m.Quote.Preview) }}</span>
                                        <span v-else-if="m.Quote.Subtitle" class="quotePreview">{{ m.Quote.Subtitle }}</span>
                                    </span>
                                </button>

                                <div v-if="isImage(m)" class="imageBody">
                                    <div v-if="imageIsLoading(m.Id)" class="imageLoading">图片加载中…</div>
                                    <div v-else-if="imageHasError(m.Id)" class="imageLoading">图片加载失败</div>
                                    <img v-else :src="imageUrl(m.Id)" :alt="m.Attachment?.DisplayName" title="点击放大预览" @click.stop="openImagePreview(m)">
                                    <button class="imageDownload" @click.stop="downloadAttachment(m)">下载原图</button>
                                </div>
                                <div v-else-if="isVoice(m)" class="voiceBody">
                                    <VoiceMessage
                                        :fetchBlob="() => api.messages.groupChat.downloadAttachment(m.Id).then(b => b ?? null)"
                                        :from-me="m.FromMe" />
                                </div>
                                <div v-else-if="isFile(m)" class="fileCard">
                                    <span class="fileIcon">📄</span>
                                    <span class="fileMeta">
                                        <strong>{{ m.Attachment?.DisplayName }}</strong>
                                        <span>{{ formatSize(m.Attachment?.ByteCount ?? 0) }} · 组内附件</span>
                                    </span>
                                    <button class="fileDownload" @click.stop="downloadAttachment(m)">下载</button>
                                </div>

                                <div v-if="stickerSrcOf(m.Content)" class="stickerBody">
                                    <img class="stickerImg" :src="stickerSrcOf(m.Content)" :alt="'表情 ' + stickerKeyOf(m.Content)"/>
                                </div>
                                <div v-else-if="m.Content" class="textBody">
                                    <template v-for="(p, i) in messageParts(m)" :key="i">
                                        <span v-if="p.mention" class="mention">{{ p.text }}</span>
                                        <span v-else>{{ p.text }}</span>
                                    </template>
                                </div>
                            </div>
                            <div v-if="m.Reactions && m.Reactions.length" class="reactionBar">
                                <div
                                    v-for="r in m.Reactions"
                                    :key="r.EmojiKey"
                                    class="reactionChip"
                                    :class="{ mine: r.ReactedByMe }"
                                    @pointerdown="onReactionPressStart(m, r.EmojiKey)"
                                    @pointerup="onReactionPressEnd"
                                    @pointerleave="onReactionPressEnd"
                                    @click="onReactionChipClick(m, r.EmojiKey)"
                                >
                                    <img :src="`/stickers/${r.EmojiKey}`" :alt="r.EmojiKey"/>
                                    <span class="reactionCount">{{ r.Count }}</span>
                                </div>
                            </div>
                        </div>
                    </div>
                    </div>
                </div>

                <div class="composer">
                    <div v-if="isMuted" class="muteBanner">
                        🚫 你已被禁言，解除时间：{{ muteUntilText }}。禁言期间可以查看消息，但不能发送。
                    </div>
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
                                <img class="mentionAvatar" :src="m.Avatar || userDefaultAvatar" :alt="m.Name + ' 头像'"/>
                                <span class="mentionName">{{ m.Name }}</span>
                                <span v-if="m.IsOwner" class="ownerTag">组长</span>
                            </button>
                            <div v-if="mentionCandidates.length === 0" class="noMention">没有可提及的成员</div>
                        </div>
                    </div>

                    <div v-if="quotePanelOpen" class="quotePanel">
                        <div class="quoteTabs">
                            <button
                                v-for="t in quoteSearchTypes"
                                :key="t"
                                :class="{ active: quoteSearchType === t }"
                                @click="selectQuoteSearchType(t)"
                            >{{ quoteTypeText(t) }}</button>
                        </div>
                        <div class="quoteSearchRow">
                            <input
                                v-model="quoteKeyword"
                                :placeholder="`搜索要引用的${quoteTypeText(quoteSearchType)}名称`"
                                @keydown="onQuoteKeywordKeydown"
                            >
                            <button :disabled="quoteSearching" @click="searchQuote">
                                {{ quoteSearching ? '搜索中…' : '搜索' }}
                            </button>
                        </div>
                        <div v-if="quoteSearchError" class="quoteSearchHint error">{{ quoteSearchError }}</div>
                        <div v-else-if="quoteSearching" class="quoteSearchHint">正在搜索…</div>
                        <div v-else-if="quoteSearched && quoteResults.length === 0" class="quoteSearchHint">没有找到可引用的内容</div>
                        <div v-else-if="!quoteSearched" class="quoteSearchHint">输入名称搜索，或在消息下方点“引用”引用群发消息</div>
                        <div v-if="quoteResults.length > 0" class="quoteResults">
                            <button
                                v-for="item in quoteResults"
                                :key="item.Id"
                                class="quoteResult"
                                @click="chooseQuoteItem(item)"
                            >
                                <span class="quoteResultName">{{ item.Name }}</span>
                                <span class="quoteResultMeta">ID:{{ item.Id }}</span>
                            </button>
                        </div>
                    </div>

                    <div v-if="selectedQuote" class="selectedQuote">
                        <span class="selectedQuoteType">{{ selectedQuote.TypeText }}</span>
                        <span class="selectedQuoteTitle">{{ selectedQuote.Title }}</span>
                        <span v-if="selectedQuote.Preview" class="selectedQuotePreview">{{ selectedQuote.Preview }}</span>
                        <span v-else-if="selectedQuote.Subtitle" class="selectedQuotePreview">{{ selectedQuote.Subtitle }}</span>
                        <button class="clearQuote" title="取消引用" @click="clearSelectedQuote">×</button>
                    </div>

                    <div class="composerTools">
                        <div class="toolBtns">
                            <button class="toolBtn" :class="{ active: mentionOpen }" :disabled="isMuted" @click="toggleMention">@ 提及成员</button>
                            <button class="toolBtn" :class="{ active: quotePanelOpen }" :disabled="isMuted" @click="toggleQuotePanel">引用文件 / 素材 / 词条</button>
                            <button class="toolBtn" :class="{ active: stickerPanelOpen }" :disabled="isMuted" @click="toggleStickerPanel">表情包</button>
                            <button class="toolBtn" :disabled="uploading || isMuted" @click="chooseFile">
                                {{ uploading ? '发送中…' : '发送图片 / 文件' }}
                            </button>
                            <button
                                class="toolBtn"
                                :disabled="!canVoice || uploading || voiceSending"
                                :title="voiceRecorder.notSupported ? '当前浏览器不支持语音' : '语音消息'"
                                @click="onVoiceRecordClick">
                                🎤 语音
                            </button>
                            <input ref="fileInputEl" class="hiddenFileInput" type="file" @change="sendAttachment" />
                        </div>
                        <div v-if="voiceRecorder.recording.value" class="voiceRecordBar">
                            <span class="voiceRecDot"></span>
                            <span class="voiceRecTime">{{ voiceRecorder.secondsText() }}</span>
                            <span class="voiceRecTip">正在录音，最长 60 秒</span>
                            <button class="voiceCancel" @click="cancelVoiceRecord">取消</button>
                            <button class="voiceSend" :disabled="voiceSending" @click="sendVoiceRecord">
                                {{ voiceSending ? '发送中…' : '发送语音' }}
                            </button>
                        </div>
                        <div v-if="voiceRecorder.error.value" class="voiceRecError">{{ voiceRecorder.error.value }}</div>
                        <span class="composerHint">Enter 发送，Shift + Enter 换行</span>
                    </div>
                    <div v-if="stickerPanelOpen" class="stickerPanel">
                        <div class="stickerPanelHead">
                            <div class="stickerTabs">
                                <button
                                    :class="{ active: stickerTab === 'default' }"
                                    @click="selectStickerTab('default')">默认</button>
                                <button
                                    :class="{ active: stickerTab === 'custom' }"
                                    @click="selectStickerTab('custom')">自定义</button>
                            </div>
                            <button class="closeSticker" title="收起表情" @click="stickerPanelOpen = false">×</button>
                        </div>
                        <div v-if="stickerTab === 'default'" class="stickerGrid">
                            <button
                                v-for="s in stickers"
                                :key="s.Key"
                                class="stickerItem"
                                :title="s.Name"
                                @click="sendDefaultSticker(s.Key)">
                                <img :src="`/stickers/${s.Key}`" :alt="s.Name"/>
                            </button>
                        </div>
                        <div v-else class="customStickerPanel">
                            <div class="customStickerBar">
                                <button class="customUploadBtn" :disabled="isMuted" @click="chooseCustomStickerFile">上传表情</button>
                                <span v-if="customStickersLoading" class="customHint">加载中...</span>
                                <span v-else-if="customStickers.length === 0" class="customHint">还没有自定义表情，可直接上传，或在聊天图片上点“存为表情”</span>
                            </div>
                            <div class="stickerGrid">
                                <div v-for="item in customStickers" :key="item.Id" class="customStickerItem">
                                    <button class="stickerItem" :title="item.Name" @click="sendCustomSticker(item)">
                                        <img :src="item.Src" :alt="item.Name"/>
                                    </button>
                                    <button class="customStickerRemove" title="删除该表情" @click="removeCustomSticker(item)">×</button>
                                </div>
                            </div>
                        </div>
                        <input ref="customPackFileInput" class="hiddenFileInput" type="file" accept="image/*" @change="uploadCustomSticker"/>
                    </div>
                    <div class="composerRow">
                        <textarea
                            ref="composerEl"
                            v-model="draft"
                            maxlength="512"
                            rows="2"
                            :disabled="isMuted"
                            :placeholder="isMuted ? '禁言期间不能发送消息' : '输入群发内容，可附带图片文件或引用内容，输入 @ 可提及成员…'"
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

        <div v-if="userActionOpen && userActionTarget" class="userActionMask" @click.self="closeUserActions">
            <div class="userActionCard" role="dialog" aria-modal="true" aria-label="用户操作">
                <div class="userActionHead">
                    <img class="userActionAvatar" :src="userActionTarget.Avatar || userDefaultAvatar" :alt="userActionTarget.Name + ' 头像'"/>
                    <div class="userActionIdentity">
                        <strong>{{ userActionTarget.Name }}</strong>
                        <span>ID:{{ userActionTarget.Id }}<template v-if="userActionTarget.IsOwner"> · 组长</template></span>
                    </div>
                    <button class="userActionClose" title="关闭" @click="closeUserActions">×</button>
                </div>
                <div class="userActionList">
                    <button class="userActionItem" :disabled="!userActionCanMention" @click="mentionUserAction">
                        <span class="userActionIcon">@</span>
                        <span>
                            <strong>@ 提及 TA</strong>
                            <small>{{ isMuted ? '禁言期间不能发送消息' : (userActionIsMember ? '插入到当前输入框' : '该用户已不在本用户组') }}</small>
                        </span>
                    </button>
                    <button class="userActionItem" @click="profileUserAction">
                        <span class="userActionIcon">👤</span>
                        <span>
                            <strong>查看个人主页</strong>
                            <small>打开 {{ userActionTarget.Name }} 的用户主页</small>
                        </span>
                    </button>
                    <button class="userActionItem" @click="privateChatUserAction">
                        <span class="userActionIcon">💬</span>
                        <span>
                            <strong>发起私聊</strong>
                            <small>进入与 {{ userActionTarget.Name }} 的一对一聊天</small>
                        </span>
                    </button>
                </div>
            </div>
        </div>

        <ForwardChatDialog
            v-if="forwardOpen"
            :source-kind="ChatForwardSourceKind.Group"
            :source-message-id="forwardMessageId"
            :context-title="forwardContext"
            :exclude-group-id="groupId"
            @close="forwardOpen = false" />

        <ReportChatDialog
            v-if="reportOpen"
            :context-title="reportTitle"
            :context-detail="reportDetail"
            :submitting="reportSubmitting"
            :error-message="reportError"
            @submit="submitReport"
            @close="reportOpen = false" />

        <ImagePreviewModal
            v-if="previewSrc"
            :src="previewSrc"
            :title="previewTitle"
            @close="closeImagePreview" />

        <Teleport to="body">
            <div v-if="reactorPopup" class="reactorMask" @click.self="closeReactorPopup">
                <div class="reactorDialog">
                    <div class="reactorHead">
                        <div class="reactorTitle">
                            <img class="reactorTitleEmoji" :src="`/stickers/${reactorPopup.emojiKey}`" :alt="reactorPopup.emojiKey"/>
                            回应成员
                        </div>
                        <button class="reactorClose" @click="closeReactorPopup">×</button>
                    </div>
                    <div class="reactorBody">
                        <div v-if="!reactorPopup.reactors.length" class="reactorEmpty">暂无成员回应</div>
                        <div v-for="u in reactorPopup.reactors" :key="u.UserId" class="reactorItem">
                            <img class="reactorAvatar" :src="u.Avatar || userDefaultAvatar" :alt="u.Name"/>
                            <span class="reactorName">{{ u.Name }}</span>
                        </div>
                    </div>
                </div>
            </div>
        </Teleport>

        <Teleport to="body">
            <div v-if="onlinePopupOpen" class="reactorMask" @click.self="onlinePopupOpen = false">
                <div class="reactorDialog">
                    <div class="reactorHead">
                        <div class="reactorTitle">
                            <span class="onlineDot onlineDotTitle"></span>
                            当前在线 {{ onlineCount }} 人
                        </div>
                        <button class="reactorClose" @click="onlinePopupOpen = false">×</button>
                    </div>
                    <div class="reactorBody">
                        <div v-if="!onlineMembers.length" class="reactorEmpty">当前没有其他成员在本群聊页面</div>
                        <div v-for="u in onlineMembers" :key="u.UserId" class="reactorItem">
                            <img class="reactorAvatar" :src="u.Avatar || userDefaultAvatar" :alt="u.Name"/>
                            <span class="reactorName">{{ u.Name }}</span>
                        </div>
                    </div>
                </div>
            </div>
        </Teleport>
    </div>
</template>

<style scoped lang="scss">
.groupChatPage {
    height: calc(100vh - 120px);
    max-height: 820px;
    display: flex;
    flex-direction: column;
    overflow: hidden;
    position: relative;
}
.searchOpenBtn {
    flex: 0 0 auto;
    padding: 5px 10px;
    border: 1px solid #dbeafe;
    border-radius: 9px;
    background: #f8fbff;
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
    &:hover { background: #eff6ff; border-color: #93c5fd; }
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
    color: var(--text-primary);
}
.subtitle {
    color: #94a3b8;
    font-size: 13px;
    display: flex;
    align-items: center;
    gap: 8px;
}
.onlineChip {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    padding: 2px 9px;
    border: 1px solid var(--border);
    border-radius: 999px;
    background: var(--bg-surface-2);
    color: var(--text-secondary);
    font-size: 12px;
    cursor: pointer;
    line-height: 1.4;
}
.onlineChip:hover { background: var(--bg-hover); }
.onlineDot {
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background: #22c55e;
    display: inline-block;
}
.onlineDotTitle { margin-right: 2px; }
.subtitleTail { color: #94a3b8; }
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
.headActions {
    flex: 0 0 auto;
    display: flex;
    align-items: center;
    gap: 8px;
}
.threadActions {
    flex: 0 0 auto;
    display: flex;
    align-items: center;
    gap: 8px;
}
.privateChatLink {
    flex: 0 0 auto;
    margin-top: 4px;
    padding: 6px 12px;
    border: 1px solid #bfdbfe;
    border-radius: 10px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 13px;
    font-weight: 600;
    text-decoration: none;
    white-space: nowrap;
}
.privateChatLink:hover {
    border-color: #93c5fd;
    background: #dbeafe;
}
.privateChatLink.compact {
    margin-top: 0;
    padding: 5px 10px;
    font-size: 12px;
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
    background: var(--bg-surface);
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
    border: 1px solid var(--border);
    border-radius: 16px;
    background: var(--bg-surface);
    color: var(--text-secondary);
}
.loginBox h2 {
    margin: 0 0 8px;
    color: var(--text-primary);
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
    border: 1px solid var(--border);
    border-radius: 14px;
    background: var(--bg-surface);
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
    overflow: hidden;
}
.groupAvatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
}
.threadAvatar {
    flex: 0 0 auto;
    width: 46px;
    height: 46px;
    border-radius: 50%;
    overflow: hidden;
    display: flex;
    align-items: center;
    justify-content: center;
    background: linear-gradient(135deg, #dbeafe, #bfdbfe);
    color: #1d4ed8;
    font-size: 20px;
    font-weight: 700;
}

.threadAvatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
}
.groupInfo {
    flex: 1;
    min-width: 0;
}
.groupName {
    font-size: 16px;
    font-weight: 700;
    color: var(--text-primary);
}
.groupMeta {
    margin-top: 2px;
    color: #94a3b8;
    font-size: 12px;
}
.lastMessage {
    margin-top: 6px;
    color: var(--text-secondary);
    font-size: 13px;
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
}
.lastSender {
    color: #475569;
    font-weight: 600;
    margin-right: 2px;
}
.atMeTag {
    color: #dc2626;
    font-weight: 700;
    margin-right: 4px;
}
.groupRight {
    flex: 0 0 auto;
    text-align: right;
    color: #94a3b8;
    font-size: 12px;
}
.groupRightHead {
    display: flex;
    align-items: center;
    justify-content: flex-end;
    gap: 6px;
}
.groupPin,
.groupMute {
    display: inline-flex;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    padding: 1px;
    color: #94a3b8;
    line-height: 0;
    transition: 0.15s;
}
.groupPin:hover,
.groupMute:hover,
.groupPin:focus-visible,
.groupMute:focus-visible {
    color: var(--text-secondary);
}
.groupPin.pinned {
    color: #f59e0b;
}
.groupMute.muted {
    color: #ef4444;
}
.groupCard:hover .groupPin:not(.pinned),
.groupCard:hover .groupMute:not(.muted) {
    color: #475569;
}
.enter {
    margin-top: 8px;
    color: #2563eb;
}
.unreadBadge {
    display: inline-flex;
    min-width: 19px;
    height: 19px;
    align-items: center;
    justify-content: center;
    margin-top: 7px;
    padding: 0 5px;
    border-radius: 10px;
    background: #ef4444;
    color: #fff;
    font-size: 11px;
    font-weight: 600;
}
.unreadBadge.muted {
    background: var(--bg-surface-3);
    color: var(--text-secondary);
}
.unreadGuide {
    position: sticky;
    z-index: 3;
    top: 0;
    display: flex;
    width: 100%;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px;
    margin-bottom: 12px;
    padding: 8px 12px;
    border: 1px solid #bfdbfe;
    border-radius: 10px;
    background: rgba(239, 246, 255, .96);
    color: #1d4ed8;
    font-size: 12px;
    text-align: left;
    cursor: pointer;
    backdrop-filter: blur(4px);
}
.unreadGuide:hover {
    border-color: #93c5fd;
    background: #eff6ff;
}
.unreadGuideMain {
    color: #dc2626;
    font-size: 14px;
    font-weight: 700;
}
.unreadGuideChip {
    padding: 1px 7px;
    border-radius: 999px;
    background: #dbeafe;
    color: #2563eb;
    font-size: 11px;
}
.mentionChip {
    background: #fee2e2;
    color: #dc2626;
}
.unreadGuideMore {
    margin-left: auto;
    color: #2563eb;
    font-size: 11px;
}
.unreadDivider {
    display: flex;
    align-items: center;
    gap: 10px;
    margin: 2px 0 12px;
    color: #dc2626;
    font-size: 11px;
    text-align: center;
}
.unreadDivider::before, .unreadDivider::after {
    height: 1px;
    flex: 1;
    background: #fecaca;
    content: '';
}
.unreadDivider span {
    flex: 0 0 auto;
    padding: 2px 10px;
    border-radius: 999px;
    background: #fee2e2;
}
.threadHead {
    align-items: center;
    padding-bottom: 10px;
    border-bottom: 1px solid #e2e8f0;
}
.backToGroups {
    flex: 0 0 auto;
    color: var(--text-secondary);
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
    border: 1px solid var(--border);
    border-radius: 14px;
    overflow: hidden;
    background: var(--bg-surface-2);
    position: relative;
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
    background: var(--bg-surface);
    color: var(--text-secondary);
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
    position: relative;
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
    background: transparent;
    object-fit: contain;
    overflow: hidden;
}
.mine .messageAvatar {
    background: transparent;
    color: #15803d;
}
.forwardTag {
    display: block;
    width: fit-content;
    max-width: 100%;
    margin-bottom: 7px;
    padding: 3px 8px;
    border: 1px solid #ddd6fe;
    border-radius: 7px;
    background: #f5f3ff;
    color: #6d28d9;
    font-size: 11px;
    line-height: 1.4;
    white-space: normal;
}
.mine .forwardTag {
    border-color: #c4b5fd;
    background: #f5f3ff;
    color: #6d28d9;
}
.quoteAction:disabled {
    cursor: default;
    opacity: .45;
}
.messageAvatar.actionable {
    cursor: pointer;
    transition: box-shadow .15s, transform .15s;
}
.messageAvatar.actionable:hover,
.messageAvatar.actionable:focus-visible {
    box-shadow: 0 0 0 2px #93c5fd;
    transform: scale(1.06);
    outline: none;
}
.userActionMask {
    position: fixed;
    inset: 0;
    z-index: 90;
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 20px;
    background: rgba(15, 23, 42, .34);
}
.userActionCard {
    width: min(360px, calc(100vw - 32px));
    overflow: hidden;
    border: 1px solid #dbe3ef;
    border-radius: 16px;
    background: var(--bg-surface);
    box-shadow: 0 24px 60px rgba(15, 23, 42, .24);
}
.userActionHead {
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 18px;
    border-bottom: 1px solid #eef2f7;
}
.userActionAvatar {
    flex: 0 0 auto;
    width: 52px;
    height: 52px;
    border-radius: 50%;
    background: #eff6ff;
    object-fit: cover;
}
.userActionIdentity {
    flex: 1;
    min-width: 0;
    display: flex;
    flex-direction: column;
    gap: 3px;
}
.userActionIdentity strong {
    overflow: hidden;
    color: var(--text-primary);
    font-size: 16px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.userActionIdentity span {
    color: #94a3b8;
    font-size: 12px;
}
.userActionClose {
    flex: 0 0 auto;
    width: 30px;
    height: 30px;
    padding: 0;
    border: 0;
    border-radius: 50%;
    background: var(--bg-surface-2);
    color: var(--text-secondary);
    font-size: 20px;
    line-height: 1;
    cursor: pointer;
}
.userActionClose:hover {
    background: var(--bg-surface-3);
    color: var(--text-primary);
}
.userActionList {
    display: flex;
    flex-direction: column;
    gap: 6px;
    padding: 10px;
}
.userActionItem {
    display: flex;
    align-items: center;
    gap: 12px;
    width: 100%;
    padding: 11px 12px;
    border: 0;
    border-radius: 10px;
    background: var(--bg-surface);
    color: inherit;
    text-align: left;
    cursor: pointer;
}
.userActionItem:hover:not(:disabled) {
    background: #f8fbff;
}
.userActionItem:disabled {
    cursor: default;
    opacity: .55;
}
.userActionIcon {
    flex: 0 0 auto;
    display: flex;
    align-items: center;
    justify-content: center;
    width: 34px;
    height: 34px;
    border-radius: 9px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 18px;
    font-weight: 700;
}
.userActionItem span:last-child {
    display: flex;
    min-width: 0;
    flex-direction: column;
    gap: 2px;
}
.userActionItem strong {
    color: var(--text-primary);
    font-size: 14px;
}
.userActionItem small {
    color: #94a3b8;
    font-size: 12px;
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
.messageTime {
    white-space: nowrap;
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
    background: var(--bg-surface);
    border: 1px solid var(--border);
    color: var(--text-primary);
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
    background: var(--bg-surface);
}
.stickerBody {
    line-height: 0;
}
.quickReplyPanel {
    position: absolute;
    bottom: 100%;
    z-index: 30;
    display: flex;
    align-items: center;
    gap: 6px;
    max-width: 380px;
    padding: 8px;
    background: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 12px;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.15);
    overflow-x: auto;
}
:not(.mine) .quickReplyPanel { left: 49px; right: auto; }
.mine .quickReplyPanel { right: 49px; left: auto; }
.quickReplyPanel.below { top: 100%; bottom: auto; }
.quickReplyItem {
    flex: 0 0 auto;
    padding: 2px;
    border: none;
    background: none;
    cursor: pointer;
    border-radius: 6px;
    line-height: 0;
}
.quickReplyItem:hover { background: var(--bg-hover); }
.quickReplyItem img { width: 36px; height: 36px; object-fit: contain; }
.reactionBar {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    margin-top: 4px;
}
.reactionChip {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    padding: 3px 8px;
    border: 1px solid var(--border);
    border-radius: 14px;
    background: var(--bg-surface-2);
    cursor: pointer;
    line-height: 0;
    user-select: none;
}
.reactionChip img { width: 20px; height: 20px; object-fit: contain; }
.reactionChip .reactionCount { font-size: 12px; color: var(--text-primary); line-height: 1; }
.reactionChip.mine { background: var(--primary); border-color: var(--primary); }
.reactionChip.mine .reactionCount { color: #fff; }
.reactorMask { position: fixed; inset: 0; background: #0008; z-index: 2000; display: flex; align-items: center; justify-content: center; padding: 18px; }
.reactorDialog { width: min(360px, 92vw); background: var(--bg-surface); border-radius: 14px; box-shadow: 0 20px 50px #0003; overflow: hidden; display: flex; flex-direction: column; }
.reactorHead { display: flex; align-items: center; justify-content: space-between; padding: 16px 18px; border-bottom: 1px solid var(--border); }
.reactorTitle { display: flex; align-items: center; gap: 8px; font-size: 15px; font-weight: 700; color: var(--text-primary); }
.reactorTitleEmoji { width: 22px; height: 22px; object-fit: contain; }
.reactorClose { border: 0; background: transparent; font-size: 24px; line-height: 1; color: var(--text-secondary); cursor: pointer; }
.reactorBody { padding: 10px 14px 14px; display: flex; flex-direction: column; gap: 6px; max-height: 320px; overflow: auto; }
.reactorEmpty { font-size: 13px; color: var(--text-secondary); padding: 14px 0; text-align: center; }
.reactorItem { display: flex; align-items: center; gap: 10px; padding: 6px 4px; }
.reactorAvatar { width: 32px; height: 32px; border-radius: 50%; object-fit: contain; }
.reactorName { font-size: 13px; color: var(--text-primary); }
.stickerImg {
    display: block;
    width: 108px;
    max-height: 108px;
    height: auto;
    margin: -2px;
    user-select: none;
}
.stickerPanel {
    border: 1px solid var(--border);
    border-radius: 8px;
    background: var(--bg-surface-2);
    padding: 8px 10px 10px;
    margin-bottom: 8px;
    max-height: 300px;
    overflow-y: auto;
}
.stickerPanelHead {
    display: flex;
    align-items: center;
    justify-content: space-between;
    font-size: 12px;
    color: var(--text-secondary);
    margin-bottom: 8px;
}
.closeSticker {
    border: 0;
    background: transparent;
    color: #94a3b8;
    font-size: 16px;
    line-height: 1;
    cursor: pointer;
}
.closeSticker:hover {
    color: #475569;
}
.stickerGrid {
    display: grid;
    grid-template-columns: repeat(6, minmax(0, 1fr));
    gap: 6px;
}
.stickerItem {
    border: 1px solid transparent;
    border-radius: 8px;
    background: var(--bg-surface);
    padding: 4px;
    cursor: pointer;
    line-height: 0;
    transition: border-color .15s, transform .15s;
}
.stickerItem:hover {
    border-color: #93c5fd;
    background: #eff6ff;
    transform: translateY(-1px);
}
.stickerItem img {
    display: block;
    width: 100%;
    aspect-ratio: 1 / 1;
    object-fit: contain;
}
.stickerTabs {
    display: flex;
    gap: 6px;
}
.stickerTabs button {
    border: 1px solid var(--border);
    background: var(--bg-surface);
    border-radius: 6px;
    padding: 2px 10px;
    font-size: 12px;
    color: var(--text-secondary);
    cursor: pointer;
}
.stickerTabs button.active {
    background: #2563eb;
    border-color: #2563eb;
    color: #fff;
}
.customStickerBar {
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 8px;
}
.customUploadBtn {
    border: 1px solid #cbd5e1;
    background: var(--bg-surface);
    border-radius: 6px;
    padding: 3px 12px;
    font-size: 12px;
    color: #2563eb;
    cursor: pointer;
}
.customUploadBtn:disabled {
    color: #94a3b8;
    cursor: not-allowed;
}
.customHint {
    font-size: 12px;
    color: #94a3b8;
}
.customStickerItem {
    position: relative;
}
.customStickerItem .stickerItem {
    width: 100%;
}
.customStickerRemove {
    position: absolute;
    top: -4px;
    right: -4px;
    width: 18px;
    height: 18px;
    border: 0;
    border-radius: 50%;
    background: #ef4444;
    color: #fff;
    font-size: 12px;
    line-height: 18px;
    cursor: pointer;
    display: none;
}
.customStickerItem:hover .customStickerRemove {
    display: block;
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
    background: var(--bg-surface);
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
    color: var(--text-primary);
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
    background: var(--bg-surface);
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
    color: var(--text-primary);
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
    border: 1px solid var(--border);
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
    background: var(--bg-surface-2);
}
.mentionAvatar {
    width: 26px;
    height: 26px;
    font-size: 11px;
    background: transparent;
    object-fit: contain;
    overflow: hidden;
}
.mentionName {
    flex: 1;
    color: var(--text-primary);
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

.bubble.attachmentBubble {
    width: fit-content;
    max-width: 100%;
}
.quotedHighlight .bubble {
    box-shadow: 0 0 0 3px rgba(37, 99, 235, .22);
    transition: box-shadow .2s;
}
.quoteCard {
    display: flex;
    width: fit-content;
    min-width: 230px;
    max-width: 100%;
    box-sizing: border-box;
    gap: 8px;
    align-items: flex-start;
    margin-bottom: 8px;
    padding: 8px 10px;
    border: none;
    border-left: 3px solid #93c5fd;
    border-radius: 6px;
    background: var(--primary-soft);
    color: var(--text-primary);
    font-size: 12px;
    text-align: left;
    cursor: pointer;
}
.quoteCard.deleted {
    cursor: default;
    opacity: .6;
}
.quoteType {
    flex: 0 0 auto;
    padding: 1px 5px;
    border-radius: 3px;
    background: rgba(37, 99, 235, .12);
    color: #2563eb;
    font-size: 11px;
}
.quoteMain {
    display: flex;
    min-width: 0;
    flex: 1;
    flex-direction: column;
    gap: 2px;
}
.quoteMain strong {
    overflow: hidden;
    font-size: 12px;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.quotePreview {
    overflow: hidden;
    color: var(--text-secondary);
    font-size: 11px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.textBody {
    white-space: pre-wrap;
}
.imageBody {
    display: flex;
    flex-direction: column;
    gap: 7px;
}
.imageBody img {
    display: block;
    max-width: 100%;
    max-height: 280px;
    border-radius: 8px;
    object-fit: contain;
    cursor: zoom-in;
}
.imageLoading {
    display: flex;
    width: 210px;
    height: 110px;
    align-items: center;
    justify-content: center;
    border-radius: 8px;
    background: #eef2f7;
    color: #94a3b8;
    font-size: 12px;
}
.mine .imageLoading {
    background: #e5f7ec;
}
.imageDownload {
    align-self: flex-start;
    padding: 2px 0;
    border: none;
    background: transparent;
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
}
.fileCard {
    display: flex;
    width: fit-content;
    min-width: 260px;
    max-width: 100%;
    box-sizing: border-box;
    gap: 10px;
    align-items: center;
    padding: 8px 10px;
    border-radius: 8px;
    background: var(--bg-surface-2);
    color: var(--text-primary);
}
.mine .fileCard {
    background: #e5f7ec;
}
.voiceBody {
    display: flex;
    width: fit-content;
    max-width: 100%;
}
.fileIcon {
    flex: 0 0 auto;
    font-size: 23px;
    line-height: 1;
}
.fileMeta {
    display: flex;
    min-width: 0;
    flex: 1;
    flex-direction: column;
    gap: 2px;
}
.fileMeta strong {
    overflow: hidden;
    font-size: 13px;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.fileMeta span {
    color: var(--text-secondary);
    font-size: 11px;
}
.fileDownload {
    flex: 0 0 auto;
    padding: 3px 9px;
    border: 1px solid #bfdbfe;
    border-radius: 5px;
    background: var(--bg-surface);
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
}
.quoteAction {
    padding: 0;
    border: none;
    background: transparent;
    color: #94a3b8;
    font-size: 11px;
    cursor: pointer;
    opacity: .75;
}
.quoteAction:hover {
    color: #2563eb;
    opacity: 1;
}
.quoteAction.reportAction {
    color: #b91c1c;
}
.quoteAction.reportAction:hover {
    color: #dc2626;
}
.selectedQuote {
    display: flex;
    gap: 6px;
    align-items: center;
    margin-bottom: 7px;
    padding: 6px 8px;
    border-left: 3px solid #60a5fa;
    border-radius: 5px;
    background: var(--primary-soft);
    font-size: 12px;
}
.selectedQuoteType {
    flex: 0 0 auto;
    padding: 1px 5px;
    border-radius: 3px;
    background: #dbeafe;
    color: #2563eb;
    font-size: 11px;
}
.selectedQuoteTitle {
    overflow: hidden;
    max-width: 40%;
    color: var(--text-primary);
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.selectedQuotePreview {
    overflow: hidden;
    flex: 1;
    color: var(--text-secondary);
    font-size: 11px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.clearQuote {
    flex: 0 0 auto;
    width: 20px;
    height: 20px;
    padding: 0;
    border: none;
    border-radius: 50%;
    background: transparent;
    color: var(--text-secondary);
    font-size: 16px;
    line-height: 1;
    cursor: pointer;
}
.clearQuote:hover {
    background: var(--bg-surface-3);
}
.toolBtns {
    display: flex;
    gap: 6px;
    align-items: center;
    flex-wrap: wrap;
}
.toolBtn {
    padding: 3px 9px;
    border: 1px solid #dbe3ef;
    border-radius: 8px;
    background: var(--bg-surface);
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
}
.toolBtn:hover,
.toolBtn.active {
    border-color: #93c5fd;
    background: #eff6ff;
}
.toolBtn:disabled {
    cursor: default;
    opacity: .65;
}
.voiceRecordBar {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 8px 10px;
    margin: 6px 0;
    border: 1px solid #fecaca;
    border-radius: 6px;
    background: #fef2f2;
}
.voiceRecDot {
    width: 10px;
    height: 10px;
    border-radius: 50%;
    background: #dc2626;
    animation: voiceRecPulse 1s infinite;
}
@keyframes voiceRecPulse {
    0% { opacity: 1; }
    50% { opacity: .35; }
    100% { opacity: 1; }
}
.voiceRecTime {
    font-weight: 600;
    color: #dc2626;
    font-variant-numeric: tabular-nums;
}
.voiceRecError {
    margin-top: 6px;
    color: #b91c1c;
    font-size: 12px;
}
.voiceRecTip {
    flex: 1;
    color: var(--text-secondary);
    font-size: 12px;
}
.voiceCancel {
    padding: 5px 12px;
    border: 1px solid #cbd5e1;
    border-radius: 5px;
    background: var(--bg-surface);
    color: #475569;
    cursor: pointer;
    font-size: 12px;
}
.voiceSend {
    padding: 5px 12px;
    border: none;
    border-radius: 5px;
    background: #2563eb;
    color: #fff;
    cursor: pointer;
    font-size: 12px;
}
.voiceSend:disabled {
    opacity: .65;
    cursor: default;
}
.hiddenFileInput {
    display: none;
}
.dropOverlay {
    position: absolute;
    inset: 12px;
    z-index: 30;
    display: flex;
    align-items: center;
    justify-content: center;
    background: rgba(37, 99, 235, 0.08);
    border: 2px dashed #3b82f6;
    border-radius: 14px;
    pointer-events: none;
}
.dropOverlayBox {
    padding: 18px 28px;
    background: var(--bg-surface);
    border: 1px solid #3b82f6;
    border-radius: 12px;
    color: #2563eb;
    font-size: 15px;
    font-weight: 600;
    box-shadow: 0 6px 20px rgba(37, 99, 235, 0.18);
}
.quotePanel {
    position: absolute;
    left: 14px;
    bottom: calc(100% - 6px);
    width: min(430px, calc(100% - 28px));
    box-sizing: border-box;
    padding: 10px;
    border: 1px solid #dbe3ef;
    border-radius: 12px;
    background: var(--bg-surface);
    box-shadow: 0 16px 40px rgba(15, 23, 42, .16);
    z-index: 21;
}
.quoteTabs {
    display: flex;
    gap: 3px;
    margin-bottom: 8px;
}
.quoteTabs button {
    padding: 4px 12px;
    border: 1px solid transparent;
    border-radius: 5px;
    background: var(--bg-surface-2);
    color: var(--text-secondary);
    font-size: 12px;
    cursor: pointer;
}
.quoteTabs button.active {
    border-color: #bfdbfe;
    background: #eff6ff;
    color: #2563eb;
    font-weight: 600;
}
.quoteSearchRow {
    display: flex;
    gap: 6px;
}
.quoteSearchRow input {
    min-width: 0;
    flex: 1;
    padding: 6px 8px;
    border: 1px solid #cbd5e1;
    border-radius: 5px;
    font-size: 13px;
    outline: none;
}
.quoteSearchRow input:focus {
    border-color: #60a5fa;
}
.quoteSearchRow button {
    flex: 0 0 auto;
    padding: 0 12px;
    border: none;
    border-radius: 5px;
    background: #2563eb;
    color: #fff;
    font-size: 12px;
    cursor: pointer;
}
.quoteSearchRow button:disabled {
    background: #cbd5e1;
    cursor: default;
}
.quoteSearchHint {
    padding: 9px 2px 3px;
    color: #94a3b8;
    font-size: 12px;
}
.quoteSearchHint.error {
    color: #b91c1c;
}
.quoteResults {
    display: flex;
    max-height: 190px;
    flex-direction: column;
    margin-top: 6px;
    overflow-y: auto;
}
.quoteResult {
    display: flex;
    width: 100%;
    gap: 8px;
    align-items: center;
    padding: 7px 8px;
    border: none;
    border-bottom: 1px solid #f1f5f9;
    background: transparent;
    text-align: left;
    cursor: pointer;
}
.quoteResult:hover {
    background: var(--bg-surface-2);
}
.quoteResultName {
    overflow: hidden;
    flex: 1;
    color: var(--text-primary);
    font-size: 13px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.quoteResultMeta {
    flex: 0 0 auto;
    color: #94a3b8;
    font-size: 11px;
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
    .threadActions {
        order: 3;
        width: 100%;
        justify-content: flex-end;
        margin-top: 2px;
    }
    .threadActions .groupDetailLink {
        margin-top: 0;
        margin-left: 0;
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
