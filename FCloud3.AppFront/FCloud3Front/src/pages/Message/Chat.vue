<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import jsfd from 'js-file-download';
import copy from 'copy-to-clipboard';
import { injectApi, injectPop } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useChatUnreadStore } from '@/utils/globalStores/chatUnread';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import {
    ChatAttachmentType,
    ChatConversation,
    ChatMessage,
    ChatQuoteType
} from '@/models/messages/chat';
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

const api = injectApi();
const pop = injectPop();
const route = useRoute();
const router = useRouter();
const idenStore = useIdentityInfoStore();
const chatUnreadStore = useChatUnreadStore();
const { jumpToLogin, jumpToSelfUserCenter } = useIdentityRoutesJump();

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

const conversations = ref<ChatConversation[]>([]);
const activeUserId = ref(0);
const activeUserName = ref('');
const activeUserAvatar = ref(userDefaultAvatar);
const activeUserType = ref(0);
const peerOnline = ref(false);
const peerTyping = ref(false);
const dragActive = ref(false);
const messages = ref<ChatMessage[]>([]);
const hasMore = ref(false);
const listLoaded = ref(false);
const historyLoaded = ref(false);
const loadingHistory = ref(false);
const loadingOlder = ref(false);
const sending = ref(false);
const uploading = ref(false);
const draft = ref('');
const startId = ref('');
const starting = ref(false);
const errorText = ref('');
const authChecked = ref(false);
const messagesEl = ref<HTMLElement>();
const composerEl = ref<HTMLTextAreaElement>();
const fileInputEl = ref<HTMLInputElement>();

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
function openImagePreview(m: ChatMessage) {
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

const loggedIn = computed(() => idenStore.iden.Id > 0);
const isMember = computed(() => idenStore.iden.Type >= UserType.Member);
const showLogin = computed(() => authChecked.value && !loggedIn.value);
const showMemberOnly = computed(() => authChecked.value && loggedIn.value && !isMember.value);
const moderationStatus = ref<ChatModerationStatus>({
    CanChat: false, Muted: false, MuteUntil: '', ViolationCount: 0
});
const isMuted = computed(() => moderationStatus.value.Muted);
const muteUntilText = computed(() =>
    moderationStatus.value.MuteUntil || '稍后');
const canSend = computed(() =>
    !sending.value && !isMuted.value && isMember.value && activeUserId.value > 0
    && draft.value.length <= 512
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
const searchOpen = ref(false);

let presenceTimer: number | undefined;
let typingPollTimer: number | undefined;
let conversationTimer: number | undefined;
let activeTimer: number | undefined;
let highlightTimer: number | undefined;
let loadToken = 0;
let refreshingConversations = false;
let refreshingActive = false;
let lastTypingReportAt = 0;
let dragDepth = 0;

function parseUserId(raw: unknown): number {
    const value = Array.isArray(raw) ? raw[0] : raw;
    const parsed = Number.parseInt(String(value ?? ''), 10);
    return Number.isFinite(parsed) && parsed > 0 ? parsed : 0;
}

function newDay(index: number): boolean {
    if (index === 0)
        return true;
    return messages.value[index].Time.slice(0, 10) !== messages.value[index - 1].Time.slice(0, 10);
}

function isNearBottom(): boolean {
    const el = messagesEl.value;
    if (!el)
        return true;
    return el.scrollHeight - el.scrollTop - el.clientHeight < 80;
}

async function scrollToBottom(force = false) {
    const shouldScroll = force || isNearBottom();
    await nextTick();
    if (!shouldScroll || !messagesEl.value)
        return;
    messagesEl.value.scrollTop = messagesEl.value.scrollHeight;
}

function scrollToFirstUnread() {
    void nextTick(() => {
        const area = messagesEl.value;
        if (!area || firstUnreadId.value <= 0)
            return;
        const target = document.getElementById(`chat-message-${firstUnreadId.value}`);
        if (!target)
            return;
        const areaRect = area.getBoundingClientRect();
        const targetRect = target.getBoundingClientRect();
        area.scrollTop += targetRect.top - areaRect.top - 58;
    });
}

function resetUnreadSummary() {
    unreadSummary.value = null;
    firstUnreadId.value = 0;
}

function collectUnread(items: ChatMessage[], append = false) {
    const incoming = items.filter(x => !x.FromMe && !x.Read);
    if (incoming.length === 0)
        return;
    if (!append || !unreadSummary.value)
        unreadSummary.value = { Count: 0, Images: 0, Files: 0, Mentions: 0 };
    const summary = unreadSummary.value;
    summary.Count += incoming.length;
    for (const m of incoming) {
        if (m.Attachment?.Type === ChatAttachmentType.Image)
            summary.Images++;
        else if (m.Attachment?.Type === ChatAttachmentType.File)
            summary.Files++;
    }
    if (firstUnreadId.value === 0)
        firstUnreadId.value = Math.min(...incoming.map(x => x.Id));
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

function attachmentLabel(m: ChatMessage): string {
    if (!m.Attachment)
        return '';
    if (m.Attachment.Type === ChatAttachmentType.Image)
        return '[图片]';
    if (m.Attachment.Type === ChatAttachmentType.Voice)
        return '[语音]';
    return `[文件] ${m.Attachment.DisplayName}`;
}

function copyMessageText(m: ChatMessage): string {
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

function copyMessage(m: ChatMessage) {
    const text = copyMessageText(m);
    if (!text) {
        pop.value?.show('无可复制的内容', 'failed');
        return;
    }
    copy(text);
    pop.value?.show('消息已复制', 'success');
}

function messagePreview(m: ChatMessage): string {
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
    return '暂无消息';
}

function isImage(m: ChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.Image;
}

function isFile(m: ChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.File;
}

function isVoice(m: ChatMessage): boolean {
    return m.Attachment?.Type === ChatAttachmentType.Voice;
}

function imageUrl(messageId: number): string {
    return imageUrls.value[messageId] || '';
}

function imageIsLoading(messageId: number): boolean {
    return !!imageLoading.value[messageId];
}

function clearImageUrls() {
    for (const url of Object.values(imageUrls.value)) {
        URL.revokeObjectURL(url);
    }
    imageUrls.value = {};
    imageLoading.value = {};
    imageErrors.value = {};
}

async function loadAttachmentImage(m: ChatMessage) {
    if (!isImage(m) || imageUrls.value[m.Id] || imageLoading.value[m.Id] || imageErrors.value[m.Id])
        return;
    imageLoading.value[m.Id] = true;
    const blob = await api.messages.chat.downloadAttachment(m.Id);
    imageLoading.value[m.Id] = false;
    if (blob) {
        imageUrls.value[m.Id] = URL.createObjectURL(blob);
    } else {
        imageErrors.value[m.Id] = true;
    }
}

function queueImageLoads(list: ChatMessage[]) {
    for (const m of list) {
        if (isImage(m))
            void loadAttachmentImage(m);
    }
}

async function downloadAttachment(m: ChatMessage) {
    if (!m.Attachment)
        return;
    const blob = await api.messages.chat.downloadAttachment(m.Id);
    if (blob)
        jsfd(blob, m.Attachment.DisplayName);
}

function sortConversations() {
    conversations.value.sort((a, b) =>
        Number(b.Pinned) - Number(a.Pinned)
        || b.LastTime.localeCompare(a.LastTime));
}

async function loadConversations() {
    if (!isMember.value || refreshingConversations)
        return;
    refreshingConversations = true;
    try {
        const res = await api.messages.chat.conversations();
        if (res) {
            conversations.value = res;
            sortConversations();
            listLoaded.value = true;
        }
    } finally {
        refreshingConversations = false;
    }
}

async function toggleConversationPin(conv: ChatConversation) {
    const next = !conv.Pinned;
    conv.Pinned = next;
    sortConversations();
    const ok = await api.messages.chat.setPinned(conv.UserId, next);
    if (!ok) {
        conv.Pinned = !next;
        sortConversations();
        errorText.value = '置顶状态保存失败';
    }
}

async function toggleConversationMute(conv: ChatConversation) {
    const next = !conv.Muted;
    conv.Muted = next;
    const ok = await api.messages.chat.setMuted(conv.UserId, next);
    if (!ok) {
        conv.Muted = !next;
        errorText.value = '免打扰状态保存失败';
    }
}

async function markActiveRead() {
    if (activeUserId.value <= 0)
        return;
    await api.messages.chat.markRead(activeUserId.value);
    const target = conversations.value.find(x => x.UserId === activeUserId.value);
    if (target)
        target.UnreadCount = 0;
    chatUnreadStore.enforceRefresh();
}

async function loadConversation(userId: number, token: number) {
    if (!isMember.value)
        return;
    loadingHistory.value = true;
    historyLoaded.value = false;
    errorText.value = '';
    resetUnreadSummary();
    clearImageUrls();
    const res = await api.messages.chat.messages(userId, 0, 0);
    if (token !== loadToken)
        return;
    loadingHistory.value = false;
    if (!res) {
        activeUserName.value = `用户${userId}`;
        activeUserAvatar.value = userDefaultAvatar;
        activeUserType.value = 0;
        messages.value = [];
        historyLoaded.value = true;
        errorText.value = '无法加载与该用户的私聊，请检查用户ID是否正确';
        return;
    }
    activeUserName.value = res.UserName;
    activeUserAvatar.value = res.Avatar || userDefaultAvatar;
    activeUserType.value = res.PeerType;
    messages.value = res.Items;
    hasMore.value = res.HasMore;
    historyLoaded.value = true;
    collectUnread(res.Items);
    queueImageLoads(res.Items);
    await markActiveRead();
    if (firstUnreadId.value > 0)
        scrollToFirstUnread();
    else
        await scrollToBottom(true);
}

async function refreshPeerOnline() {
    const userId = activeUserId.value;
    if (userId <= 0) {
        peerOnline.value = false;
        return;
    }
    const res = await api.messages.chat.userOnline(userId);
    if (userId !== activeUserId.value)
        return;
    peerOnline.value = !!res?.Online;
}

async function refreshPeerTyping() {
    const userId = activeUserId.value;
    if (userId <= 0) {
        peerTyping.value = false;
        return;
    }
    const res = await api.messages.chat.typingState(userId);
    if (userId !== activeUserId.value)
        return;
    peerTyping.value = !!res?.Typing;
}

async function reportTyping() {
    const receiverId = activeUserId.value;
    if (receiverId <= 0 || !draft.value.trim())
        return;
    const now = Date.now();
    if (now - lastTypingReportAt < 2000)
        return;
    lastTypingReportAt = now;
    await api.messages.chat.typing(receiverId);
}

function onComposerInput() {
    void reportTyping();
}

async function openConversation(userId: number) {
    if (userId <= 0)
        return;
    clearSelectedQuote();
    quotePanelOpen.value = false;
    activeUserId.value = userId;
    peerOnline.value = false;
    peerTyping.value = false;
    lastTypingReportAt = 0;
    const token = ++loadToken;
    await loadConversation(userId, token);
    void refreshPeerOnline();
    void refreshPeerTyping();
}

async function syncFromRoute() {
    if (!isMember.value)
        return;
    void loadModerationStatus();
    if (!listLoaded.value)
        await loadConversations();
    const target = parseUserId(route.query.userto);
    if (target <= 0) {
        loadToken++;
        activeUserId.value = 0;
        peerOnline.value = false;
        peerTyping.value = false;
        lastTypingReportAt = 0;
        activeUserName.value = '';
        activeUserAvatar.value = userDefaultAvatar;
        messages.value = [];
        hasMore.value = false;
        historyLoaded.value = false;
        errorText.value = '';
        clearImageUrls();
        clearSelectedQuote();
        resetUnreadSummary();
        return;
    }
    if (target === activeUserId.value && historyLoaded.value)
        return;
    await openConversation(target);
}

function openConversationFromList(userId: number) {
    if (userId === activeUserId.value)
        return;
    router.push({ path: '/chat', query: { userto: String(userId) } });
}

function closeConversation() {
    router.push('/chat');
}

function onStartKeydown(event: KeyboardEvent) {
    if (event.key !== 'Enter' || event.isComposing)
        return;
    event.preventDefault();
    startConversation();
}

async function startConversation() {
    if (starting.value)
        return;
    const input = startId.value.trim();
    if (!input) {
        errorText.value = '请输入用户ID或用户名';
        return;
    }
    errorText.value = '';
    starting.value = true;
    let targetId = 0;
    if (/^\d+$/.test(input)) {
        targetId = Number.parseInt(input, 10);
        if (targetId <= 0) {
            errorText.value = '请输入正确的用户ID';
            starting.value = false;
            return;
        }
    } else {
        const user = await api.identites.user.getInfoByName(input);
        starting.value = false;
        if (!user) {
            errorText.value = `找不到用户“${input}”`;
            return;
        }
        targetId = user.Id;
    }
    if (!targetId) {
        errorText.value = '无法识别该用户';
        starting.value = false;
        return;
    }
    if (targetId === idenStore.iden.Id) {
        errorText.value = '不能和自己私聊';
        starting.value = false;
        return;
    }
    startId.value = '';
    starting.value = false;
    router.push({ path: '/chat', query: { userto: String(targetId) } });
}

async function refreshActive() {
    if (activeUserId.value <= 0 || !historyLoaded.value || loadingHistory.value || refreshingActive)
        return;
    const targetId = activeUserId.value;
    const token = loadToken;
    const lastId = messages.value.length ? messages.value[messages.value.length - 1].Id : 0;
    const wasNearBottom = isNearBottom();
    refreshingActive = true;
    try {
        const res = await api.messages.chat.messages(targetId, 0, lastId);
        if (!res || token !== loadToken || activeUserId.value !== targetId)
            return;
        const incoming = res.Items.filter(x => !messages.value.some(m => m.Id === x.Id));
        if (incoming.length === 0)
            return;
        const hasPeerMessage = incoming.some(x => !x.FromMe);
        if (hasPeerMessage)
            peerTyping.value = false;
        if (hasPeerMessage && wasNearBottom)
            resetUnreadSummary();
        messages.value.push(...incoming);
        activeUserName.value = res.UserName;
        activeUserAvatar.value = res.Avatar || userDefaultAvatar;
        collectUnread(incoming, true);
        queueImageLoads(incoming);
        await markActiveRead();
        await scrollToBottom(wasNearBottom);
    } finally {
        refreshingActive = false;
    }
}

async function loadOlder() {
    if (loadingOlder.value || !hasMore.value || messages.value.length === 0)
        return;
    loadingOlder.value = true;
    const targetId = activeUserId.value;
    const token = loadToken;
    const beforeId = messages.value[0].Id;
    const el = messagesEl.value;
    const oldHeight = el?.scrollHeight ?? 0;
    const oldTop = el?.scrollTop ?? 0;
    const res = await api.messages.chat.messages(targetId, beforeId, 0);
    loadingOlder.value = false;
    if (!res || token !== loadToken || activeUserId.value !== targetId)
        return;
    messages.value.unshift(...res.Items);
    hasMore.value = res.HasMore;
    queueImageLoads(res.Items);
    await nextTick();
    if (messagesEl.value)
        messagesEl.value.scrollTop = messagesEl.value.scrollHeight - oldHeight + oldTop;
}

function updateConversationAfterSend(targetId: number, res: ChatMessage) {
    const preview = messagePreview(res);
    const conv = conversations.value.find(x => x.UserId === targetId);
    if (conv) {
        conv.LastContent = preview;
        conv.LastTime = res.Time;
        sortConversations();
    } else {
        conversations.value.unshift({
            UserId: targetId,
            UserName: activeUserName.value,
            Avatar: activeUserAvatar.value || userDefaultAvatar,
            LastContent: preview,
            LastTime: res.Time,
            UnreadCount: 0,
            Pinned: false,
            Muted: false
        });
    }
}

async function loadModerationStatus() {
    if (!isMember.value)
        return;
    const res = await api.messages.chatModeration.status();
    if (res)
        moderationStatus.value = res;
}

function openForward(m: ChatMessage) {
    if(!isMember.value || isMuted.value)
        return;
    forwardMessageId.value = m.Id;
    forwardContext.value = `你与“${activeUserName.value}”的私聊消息`;
    forwardOpen.value = true;
}

function openReport(m: ChatMessage) {
    if (m.FromMe || !isMember.value || activeUserType.value === UserType.StationMaster)
        return;
    reportMessageId.value = m.Id;
    reportTitle.value = `你与“${activeUserName.value}”的私聊消息`;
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
        ChatReportMessageKind.Private, reportMessageId.value, reason
    );
    reportSubmitting.value = false;
    if (ok) {
        reportOpen.value = false;
        reportMessageId.value = 0;
        return;
    }
    reportError.value = '提交失败，请稍后再试';
}

async function sendMessage() {
    if (!canSend.value)
        return;
    const content = draft.value.trim();
    const targetId = activeUserId.value;
    const quote = selectedQuote.value;
    sending.value = true;
    const res = await api.messages.chat.send(
        targetId,
        content,
        quote?.Type ?? ChatQuoteType.None,
        quote?.TargetId ?? 0
    );
    sending.value = false;
    if (!res) {
        void loadModerationStatus();
        return;
    }
    draft.value = '';
    selectedQuote.value = null;
    quotePanelOpen.value = false;
    messages.value.push(res);
    updateConversationAfterSend(targetId, res);
    await scrollToBottom(true);
    composerEl.value?.focus();
}

function toggleStickerPanel() {
    stickerPanelOpen.value = !stickerPanelOpen.value;
    if (stickerPanelOpen.value) {
        quotePanelOpen.value = false;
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
    if (sending.value || isMuted.value || !isMember.value || activeUserId.value <= 0)
        return;
    const targetId = activeUserId.value;
    sending.value = true;
    const res = await api.messages.chat.send(targetId, token, ChatQuoteType.None, 0);
    sending.value = false;
    if (!res) {
        void loadModerationStatus();
        return;
    }
    messages.value.push(res);
    updateConversationAfterSend(targetId, res);
    await scrollToBottom(true);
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

async function saveAsSticker(m: ChatMessage) {
    const id = await api.files.customSticker.addFromMessage(m.Id, false);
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

async function uploadAttachment(file: File, note: string, quote: SelectedQuote | null) {
    if (activeUserId.value <= 0)
        return null;
    const targetId = activeUserId.value;
    uploading.value = true;
    const res = await api.messages.chat.sendAttachment(
        targetId,
        file,
        note,
        quote?.Type ?? ChatQuoteType.None,
        quote?.TargetId ?? 0
    );
    uploading.value = false;
    if (!res) {
        void loadModerationStatus();
        return null;
    }
    messages.value.push(res);
    queueImageLoads([res]);
    updateConversationAfterSend(targetId, res);
    await scrollToBottom(true);
    return res;
}

async function sendAttachment(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || activeUserId.value <= 0)
        return;
    const res = await uploadAttachment(file, draft.value.trim(), selectedQuote.value);
    if (res) {
        draft.value = '';
        selectedQuote.value = null;
        quotePanelOpen.value = false;
    }
}

const canVoice = computed(() =>
    !isMuted.value && isMember.value && activeUserId.value > 0 && !voiceRecorder.notSupported);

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
    const res = await uploadAttachment(file, '', selectedQuote.value);
    voiceSending.value = false;
    if (res) {
        draft.value = '';
        selectedQuote.value = null;
        quotePanelOpen.value = false;
    }
}

function onVoiceRecordClick() {
    if (voiceRecorder.recording.value)
        void sendVoiceRecord();
    else
        startVoiceRecord();
}

async function uploadDroppedFiles(files: File[]) {
    if (activeUserId.value <= 0 || uploading.value || files.length === 0)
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
    draft.value = '';
    selectedQuote.value = null;
    quotePanelOpen.value = false;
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

function onComposerKeydown(event: KeyboardEvent) {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing)
        return;
    event.preventDefault();
    sendMessage();
}

function quoteTypeText(type: QuoteSearchType): string {
    if (type === 'file')
        return '文件';
    if (type === 'material')
        return '素材';
    return '词条';
}

function selectQuoteSearchType(type: QuoteSearchType) {
    quoteSearchType.value = type;
    quoteResults.value = [];
    quoteSearched.value = false;
    quoteSearchError.value = '';
}

function toggleQuotePanel() {
    quotePanelOpen.value = !quotePanelOpen.value;
    if (quotePanelOpen.value)
        quoteSearchError.value = '';
}

function clearSelectedQuote() {
    selectedQuote.value = null;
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

function selectMessageQuote(m: ChatMessage) {
    selectedQuote.value = {
        Type: ChatQuoteType.ChatMessage,
        TargetId: m.Id,
        Title: m.FromMe ? '我' : '对方',
        TypeText: '聊天消息',
        Preview: messagePreview(m)
    };
    quotePanelOpen.value = false;
    composerEl.value?.focus();
}

function openQuote(q: NonNullable<ChatMessage['Quote']>) {
    if (!q.Available)
        return;
    if (q.Type === ChatQuoteType.ChatMessage) {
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
    const el = document.getElementById(`chat-message-${messageId}`);
    if (!el)
        return;
    el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    highlightedMessageId.value = messageId;
    if (highlightTimer)
        window.clearTimeout(highlightTimer);
    highlightTimer = window.setTimeout(() => {
        highlightedMessageId.value = 0;
    }, 1600);
}

function jumpToMessage(messageId: number) {
    const exist = messages.value.find(x => x.Id === messageId);
    if (exist) {
        scrollToQuotedMessage(messageId);
        return;
    }
    void loadConversation(activeUserId.value, loadToken);
    nextTick(() => scrollToQuotedMessage(messageId));
}

function syncVisibleChat() {
    if (document.hidden)
        return;
    void loadConversations();
    void refreshActive();
}

watch(
    [() => idenStore.iden.Id, () => idenStore.iden.Type, () => route.query.userto],
    () => {
        syncFromRoute();
    },
    { immediate: true }
);

onMounted(() => {
    setTitleTo('私聊');
    document.body.classList.add('chatPageOpen');
    window.setTimeout(() => {
        authChecked.value = true;
    }, 600);
    void loadModerationStatus();
    conversationTimer = window.setInterval(() => {
        if (!document.hidden && isMember.value) {
            loadConversations();
            loadModerationStatus();
        }
    }, 10000);
    activeTimer = window.setInterval(() => {
        if (!document.hidden)
            refreshActive();
    }, 500);
    presenceTimer = window.setInterval(() => {
        if (!document.hidden && activeUserId.value > 0)
            void refreshPeerOnline();
    }, 20000);
    typingPollTimer = window.setInterval(() => {
        if (!document.hidden && activeUserId.value > 0)
            void refreshPeerTyping();
    }, 3000);
    document.addEventListener('visibilitychange', syncVisibleChat);
    window.addEventListener('focus', syncVisibleChat);
});

onUnmounted(() => {
    document.body.classList.remove('chatPageOpen');
    document.removeEventListener('visibilitychange', syncVisibleChat);
    window.removeEventListener('focus', syncVisibleChat);
    if (conversationTimer)
        window.clearInterval(conversationTimer);
    if (activeTimer)
        window.clearInterval(activeTimer);
    if (presenceTimer)
        window.clearInterval(presenceTimer);
    if (typingPollTimer)
        window.clearInterval(typingPollTimer);
    if (highlightTimer)
        window.clearTimeout(highlightTimer);
    clearImageUrls();
    recoverTitle();
});
</script>

<template>
    <div class="chatPage">
        <div class="pageHead">
            <div>
                <h1>私聊</h1>
                <div class="subtitle">{{ isMember ? '与团队成员一对一交流' : (loggedIn ? '聊天仅限会员及以上使用' : '登录后可与其他成员一对一交流') }}</div>
                <div class="retentionNote">聊天记录完整保留，不支持删除或撤回</div>
            </div>
            <div class="headActions">
                <RouterLink class="groupChatLink" to="/GroupChat">去群聊</RouterLink>
                <RouterLink class="userListLink" to="/UserList">查看用户列表</RouterLink>
            </div>
        </div>

        <div v-if="showLogin" class="loginBox">
            <h2>请先登录</h2>
            <p>私聊需要登录后使用。</p>
            <button class="primaryBtn" @click="jumpToLogin(true)">去登录</button>
        </div>

        <div v-else-if="showMemberOnly" class="loginBox memberGate">
            <h2>聊天仅限会员及以上使用</h2>
            <p>你当前是游客身份，升级为会员后即可使用私聊和组内群发。</p>
            <button class="primaryBtn" @click="jumpToSelfUserCenter">查看我的用户中心</button>
        </div>

        <div v-else class="chatShell">
            <aside class="sidebar" :class="{ hideOnMobile: activeUserId > 0 }">
                <div class="newChat">
                    <input
                        v-model="startId"
                        type="text"
                        placeholder="输入用户ID或用户名发起私聊"
                        @keydown="onStartKeydown" />
                    <button :disabled="starting" @click="startConversation">{{ starting ? '查找中' : '开始' }}</button>
                </div>
                <div v-if="errorText" class="sideError">{{ errorText }}</div>
                <div v-if="!listLoaded" class="listLoading">正在加载会话...</div>
                <div v-else-if="conversations.length === 0" class="emptyList">暂无会话</div>
                <div v-else class="conversationList">
                    <button
                        v-for="c in conversations"
                        :key="c.UserId"
                        class="conversation"
                        :class="{ active: c.UserId === activeUserId }"
                        @click="openConversationFromList(c.UserId)">
                        <img class="avatar" :src="c.Avatar || userDefaultAvatar" :alt="c.UserName + ' 头像'"/>
                        <span class="convBody">
                            <span class="convTop">
                                <span class="convName">{{ c.UserName }}</span>
                                <span class="convTime">{{ c.LastTime.slice(5) }}</span>
                            </span>
                            <span class="convPreview">{{ stickerPreviewText(c.LastContent) || '暂无消息' }}</span>
                        </span>
                        <span v-if="c.UnreadCount > 0" class="unreadBadge" :class="{ muted: c.Muted }" :title="`${c.UnreadCount} 条未读`">{{ c.UnreadCount > 9 ? '9+' : c.UnreadCount }}</span>
                        <span
                            class="convPin"
                            :class="{ pinned: c.Pinned }"
                            role="button"
                            tabindex="0"
                            :aria-label="c.Pinned ? `取消置顶 ${c.UserName}` : `置顶 ${c.UserName}`"
                            :title="c.Pinned ? '取消置顶' : '置顶会话'"
                            @click.stop="toggleConversationPin(c)"
                            @keydown.enter.stop.prevent="toggleConversationPin(c)"
                            @keydown.space.stop.prevent="toggleConversationPin(c)"
                        >
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">
                                <path d="M16 9V4h1c.55 0 1-.45 1-1s-.45-1-1-1H7c-.55 0-1 .45-1 1s.45 1 1 1h1v5c0 1.66-1.34 3-3 3v2h5.97v7l1 1 1-1v-7h5.98v-2c-1.66 0-3-1.34-3-3z"/>
                            </svg>
                        </span>
                        <span
                            class="convMute"
                            :class="{ muted: c.Muted }"
                            role="button"
                            tabindex="0"
                            :aria-label="c.Muted ? `取消免打扰 ${c.UserName}` : `免打扰 ${c.UserName}`"
                            :title="c.Muted ? '消息免打扰中，点击恢复提醒' : '消息免打扰'"
                            @click.stop="toggleConversationMute(c)"
                            @keydown.enter.stop.prevent="toggleConversationMute(c)"
                            @keydown.space.stop.prevent="toggleConversationMute(c)"
                        >
                            <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true">
                                <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h12s-3-2-3-9"/>
                                <path d="M13.7 21a2 2 0 0 1-3.4 0"/>
                                <path v-if="c.Muted" d="M3 3l18 18"/>
                            </svg>
                        </span>
                    </button>
                </div>
            </aside>

            <main v-if="activeUserId > 0" class="thread"
                @dragenter="onDragEnter" @dragover="onDragOver"
                @dragleave="onDragLeave" @drop="onDrop">
                <header class="threadHead">
                    <button class="mobileBack" title="返回会话列表" @click="closeConversation">←</button>
                    <img class="avatar" :src="activeUserAvatar || userDefaultAvatar" :alt="activeUserName + ' 头像'"/>
                    <div class="threadIdentity">
                        <strong>{{ activeUserName }}</strong>
                        <span>ID:{{ activeUserId }} ·
                            <RouterLink :to="`/u/${activeUserName}`">查看主页</RouterLink>
                            <span
                                class="presence"
                                :class="{ online: peerOnline, typing: peerTyping }"
                                :title="peerTyping ? '对方正在输入' : peerOnline ? '对方当前在线' : '对方当前不在线'">
                                <span class="presenceDot"></span>{{ peerTyping ? '对方正在输入……' : peerOnline ? '在线' : '不在线' }}
                            </span>
                        </span>
                    </div>
                    <button class="searchOpenBtn" title="查找聊天记录" @click="searchOpen = true">查找记录</button>
                    <RouterLink class="threadSwitchLink" to="/GroupChat">群聊 ›</RouterLink>
                </header>

                <MessageSearchPanel
                    v-if="searchOpen"
                    mode="private"
                    :target-id="activeUserId"
                    @close="searchOpen = false"
                    @jump="jumpToMessage" />

                <div v-if="dragActive" class="dropOverlay">
                    <div class="dropOverlayBox">松开鼠标，上传图片 / 文件</div>
                </div>

                <div ref="messagesEl" class="messageArea">
                    <div v-if="loadingHistory" class="centerHint">正在加载聊天记录...</div>
                    <template v-else>
                        <button
                            v-if="unreadSummary && unreadSummary.Count > 0"
                            class="unreadGuide"
                            title="跳到本次新消息开始处"
                            @click="scrollToFirstUnread">
                            <span class="unreadGuideMain">{{ unreadSummary.Count }} 条新消息</span>
                            <span v-if="unreadSummary.Images > 0" class="unreadGuideChip">{{ unreadSummary.Images }} 张新图片</span>
                            <span v-if="unreadSummary.Files > 0" class="unreadGuideChip">{{ unreadSummary.Files }} 个新文件</span>
                            <span class="unreadGuideMore">查看 ›</span>
                        </button>
                        <button
                            v-if="hasMore"
                            class="loadOlderBtn"
                            :disabled="loadingOlder"
                            @click="loadOlder">
                            {{ loadingOlder ? '加载中...' : '加载更早的消息' }}
                        </button>
                        <div v-if="messages.length === 0" class="centerHint">
                            还没有消息，发一句打招呼吧
                        </div>
                        <template v-for="(m, index) in messages" :key="m.Id">
                            <div v-if="newDay(index)" class="dayLabel">{{ m.Time.slice(0, 10) }}</div>
                            <div v-if="firstUnreadId > 0 && m.Id === firstUnreadId" class="unreadDivider">
                                <span>以下是新消息</span>
                            </div>
                            <div
                                :id="`chat-message-${m.Id}`"
                                class="messageRow"
                                :class="{ fromMe: m.FromMe, highlighted: highlightedMessageId === m.Id }">
                                <div class="messageBubble" :class="{ attachmentBubble: !!m.Attachment }">
                                    <div v-if="m.ForwardFrom" class="forwardTag">本消息转发自 {{ m.ForwardFrom }}</div>
                                    <button
                                        v-if="m.Quote"
                                        class="quoteCard"
                                        :class="{ deleted: !m.Quote.Available }"
                                        @click.stop="openQuote(m.Quote)">
                                        <span class="quoteType">{{ m.Quote.TypeText }}</span>
                                        <span class="quoteMain">
                                            <strong>{{ m.Quote.Title }}</strong>
                                            <span v-if="m.Quote.Preview" class="quotePreview">{{ stickerPreviewText(m.Quote.Preview) }}</span>
                                            <span v-else-if="m.Quote.Subtitle" class="quotePreview">{{ m.Quote.Subtitle }}</span>
                                        </span>
                                    </button>

                                    <div v-if="isImage(m)" class="imageBody">
                                        <div v-if="imageIsLoading(m.Id) && !imageUrl(m.Id)" class="imageLoading">
                                            图片加载中...
                                        </div>
                                        <img
                                            v-else-if="imageUrl(m.Id)"
                                            :src="imageUrl(m.Id)"
                                            :alt="m.Attachment?.DisplayName || '图片'"
                                            title="点击放大预览"
                                            @click.stop="openImagePreview(m)" />
                                        <div v-else class="imageLoading">图片加载失败</div>
                                        <button class="imageDownload" @click.stop="downloadAttachment(m)">
                                            下载原图 {{ m.Attachment ? formatSize(m.Attachment.ByteCount) : '' }}
                                        </button>
                                    </div>

                                    <div v-else-if="isVoice(m)" class="voiceBody">
                                        <VoiceMessage
                                            :fetchBlob="() => api.messages.chat.downloadAttachment(m.Id).then(b => b ?? null)"
                                            :from-me="m.FromMe" />
                                    </div>

                                    <div v-else-if="isFile(m)" class="fileCard">
                                        <span class="fileIcon">📄</span>
                                        <span class="fileMeta">
                                            <strong>{{ m.Attachment?.DisplayName }}</strong>
                                            <span>{{ m.Attachment ? formatSize(m.Attachment.ByteCount) : '' }} · 私聊附件</span>
                                        </span>
                                        <button class="fileDownload" @click.stop="downloadAttachment(m)">下载</button>
                                    </div>

                                    <div v-if="stickerSrcOf(m.Content)" class="stickerBody">
                                        <img
                                            class="stickerImg"
                                            :src="stickerSrcOf(m.Content)"
                                            :alt="'表情 ' + stickerKeyOf(m.Content)"/>
                                    </div>
                                    <div v-else-if="m.Content" class="textBody">{{ m.Content }}</div>
                                </div>
                                <div class="messageFooter">
                                    <span class="messageTime">{{ formatMessageTime(m.Time) }}</span>
                                    <button class="quoteAction" @click="selectMessageQuote(m)">引用</button>
                                    <button class="quoteAction" @click="copyMessage(m)">复制</button>
                                    <button
                                        v-if="isImage(m) || stickerKindOf(m.Content) === 'custom'"
                                        class="quoteAction"
                                        title="保存到我的表情包"
                                        @click="saveAsSticker(m)">存为表情</button>
                                    <button class="quoteAction" :disabled="isMuted" @click="openForward(m)">转发</button>
                                    <button v-if="!m.FromMe && activeUserType !== UserType.StationMaster" class="quoteAction reportAction" @click="openReport(m)">举报</button>
                                </div>
                            </div>
                        </template>
                    </template>
                    <div v-if="peerTyping" class="typingRow">
                        <div class="typingBubble">
                            <span></span><span></span><span></span>
                        </div>
                    </div>
                </div>

                <footer class="composer">
                    <div v-if="isMuted" class="muteBanner">
                        🚫 你已被禁言，解除时间：{{ muteUntilText }}。禁言期间可以查看消息，但不能发送。
                    </div>
                    <div v-if="selectedQuote" class="selectedQuote">
                        <span class="selectedQuoteType">{{ selectedQuote.TypeText }}</span>
                        <span class="selectedQuoteTitle">{{ selectedQuote.Title }}</span>
                        <span v-if="selectedQuote.Preview" class="selectedQuotePreview">{{ selectedQuote.Preview }}</span>
                        <span v-else-if="selectedQuote.Subtitle" class="selectedQuotePreview">{{ selectedQuote.Subtitle }}</span>
                        <button class="clearQuote" title="取消引用" @click="clearSelectedQuote">×</button>
                    </div>

                    <div class="composerTools">
                        <button
                            class="toolBtn"
                            :class="{ active: quotePanelOpen }"
                            :disabled="isMuted"
                            @click="toggleQuotePanel">
                            引用文件 / 素材 / 词条
                        </button>
                        <button class="toolBtn" :class="{ active: stickerPanelOpen }" :disabled="isMuted" @click="toggleStickerPanel">
                            表情包
                        </button>
                        <button class="toolBtn" :disabled="uploading || isMuted" @click="chooseFile">
                            {{ uploading ? '上传中...' : '发送图片 / 文件' }}
                        </button>
                        <button
                            class="toolBtn"
                            :disabled="!canVoice || uploading || voiceSending"
                            :title="voiceRecorder.notSupported ? '当前浏览器不支持语音' : '语音消息'"
                            @click="onVoiceRecordClick">
                            🎤 语音
                        </button>
                        <input ref="fileInputEl" class="hiddenFileInput" type="file" @change="sendAttachment" />
                        <span class="toolHint">图片 20MB、其他文件 200MB 以内</span>
                    </div>

                    <div v-if="voiceRecorder.recording.value" class="voiceRecordBar">
                        <span class="voiceRecDot"></span>
                        <span class="voiceRecTime">{{ voiceRecorder.secondsText() }}</span>
                        <span class="voiceRecTip">正在录音，最长 60 秒</span>
                        <button class="voiceCancel" @click="cancelVoiceRecord">取消</button>
                        <button class="voiceSend" :disabled="voiceSending" @click="sendVoiceRecord">
                            {{ voiceSending ? '发送中...' : '发送语音' }}
                        </button>
                    </div>
                    <div v-if="voiceRecorder.error.value" class="voiceRecError">{{ voiceRecorder.error.value }}</div>

                    <div v-if="quotePanelOpen" class="quotePanel">
                        <div class="quoteTabs">
                            <button
                                v-for="t in quoteSearchTypes"
                                :key="t"
                                :class="{ active: quoteSearchType === t }"
                                @click="selectQuoteSearchType(t)">
                                {{ quoteTypeText(t) }}
                            </button>
                        </div>
                        <div class="quoteSearchRow">
                            <input
                                v-model="quoteKeyword"
                                type="text"
                                :placeholder="`搜索${quoteTypeText(quoteSearchType)}名称`"
                                @keydown="onQuoteKeywordKeydown" />
                            <button :disabled="quoteSearching" @click="searchQuote">
                                {{ quoteSearching ? '搜索中' : '搜索' }}
                            </button>
                        </div>
                        <div v-if="quoteSearchError" class="quoteSearchHint error">{{ quoteSearchError }}</div>
                        <div v-else-if="quoteSearching" class="quoteSearchHint">正在搜索...</div>
                        <div v-else-if="quoteSearched && quoteResults.length === 0" class="quoteSearchHint">
                            没有找到匹配的{{ quoteTypeText(quoteSearchType) }}
                        </div>
                        <div v-else-if="quoteResults.length > 0" class="quoteResults">
                            <button
                                v-for="r in quoteResults"
                                :key="r.Id"
                                class="quoteResult"
                                @click="chooseQuoteItem(r)">
                                <span class="quoteResultName">{{ r.Name }}</span>
                                <span class="quoteResultMeta">{{ quoteTypeText(quoteSearchType) }} · ID:{{ r.Id }}</span>
                            </button>
                        </div>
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
                    <textarea
                        ref="composerEl"
                        v-model="draft"
                        maxlength="512"
                        :disabled="isMuted"
                        :placeholder="isMuted ? '禁言期间不能发送消息' : '输入消息，Enter 发送，Shift+Enter 换行'"
                        @keydown="onComposerKeydown"
                        @input="onComposerInput"></textarea>
                    <div class="composerBar">
                        <span class="counter" :class="{ over: draft.length > 512 }">{{ draft.length }}/512</span>
                        <button class="sendBtn" :disabled="!canSend || uploading" @click="sendMessage">
                            {{ sending ? '发送中...' : '发送' }}
                        </button>
                    </div>
                </footer>
            </main>

            <main v-else class="thread placeholderPane">
                <div class="placeholder">
                    <div class="placeholderIcon">💬</div>
                    <strong>选择一个会话开始聊天</strong>
                    <span>也可以在上方输入用户ID或用户名，打开指定成员的私聊</span>
                </div>
            </main>
        </div>

        <ForwardChatDialog
            v-if="forwardOpen"
            :source-kind="ChatForwardSourceKind.Private"
            :source-message-id="forwardMessageId"
            :context-title="forwardContext"
            :exclude-user-id="activeUserId"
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
    </div>
</template>

<style scoped lang="scss">
.chatPage {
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
.headActions {
    flex: 0 0 auto;
    display: flex;
    align-items: center;
    gap: 10px;
}
.groupChatLink {
    padding: 7px 13px;
    border: 1px solid #bfdbfe;
    border-radius: 10px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 13px;
    font-weight: 600;
    text-decoration: none;
    white-space: nowrap;
}
.groupChatLink:hover {
    border-color: #93c5fd;
    background: #dbeafe;
}
.userListLink {
    flex-shrink: 0;
    color: #2563eb;
    font-size: 13px;
    text-decoration: none;
}
.threadSwitchLink {
    margin-left: auto;
    flex: 0 0 auto;
    padding: 5px 10px;
    border: 1px solid #dbeafe;
    border-radius: 9px;
    background: #f8fbff;
    color: #2563eb;
    font-size: 12px;
    text-decoration: none;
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
.threadSwitchLink:hover {
    border-color: #93c5fd;
    background: #eff6ff;
}
.userListLink:hover {
    text-decoration: underline;
}
.memberGate {
    border-color: #fde68a;
    background: #fffbeb;
}
.muteBanner {
    margin: 10px 14px 0;
    padding: 9px 12px;
    border: 1px solid #fecaca;
    border-radius: 8px;
    background: #fef2f2;
    color: #b91c1c;
    font-size: 12px;
    line-height: 1.5;
}
.loginBox {
    padding: 48px 24px;
    border: 1px solid var(--border);
    border-radius: 12px;
    background: var(--bg-surface);
    text-align: center;
}
.loginBox h2 {
    margin: 0 0 8px;
    font-size: 20px;
}
.loginBox p {
    margin: 0 0 18px;
    color: var(--text-secondary);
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
.chatShell {
    display: flex;
    height: calc(100vh - 210px);
    min-height: 520px;
    overflow: hidden;
    border: 1px solid var(--border);
    border-radius: 12px;
    background: var(--bg-surface);
    box-shadow: 0 8px 28px rgba(15, 23, 42, .07);
}
.sidebar {
    display: flex;
    flex: 0 0 310px;
    flex-direction: column;
    min-width: 0;
    border-right: 1px solid var(--border);
    background: var(--bg-surface-2);
}
.newChat {
    display: flex;
    gap: 6px;
    padding: 12px;
    border-bottom: 1px solid var(--border);
}
.newChat input {
    min-width: 0;
    flex: 1;
    padding: 7px 9px;
    border: 1px solid var(--border-strong);
    border-radius: 6px;
    background: var(--bg-surface);
    color: var(--text-primary);
    font-size: 13px;
    outline: none;
}
.newChat input:focus {
    border-color: #60a5fa;
    box-shadow: 0 0 0 2px rgba(96, 165, 250, .18);
}
.newChat button {
    flex-shrink: 0;
    padding: 0 11px;
    border: none;
    border-radius: 6px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    cursor: pointer;
}
.newChat button:disabled {
    background: #cbd5e1;
    cursor: default;
}
.sideError {
    margin: 8px 12px 0;
    color: #b91c1c;
    font-size: 12px;
    line-height: 1.4;
}
.listLoading,
.emptyList {
    padding: 22px 12px;
    color: #94a3b8;
    font-size: 13px;
    text-align: center;
}
.conversationList {
    flex: 1;
    overflow-y: auto;
}
.conversation {
    display: flex;
    width: 100%;
    gap: 8px;
    align-items: center;
    padding: 12px 10px;
    border: none;
    border-bottom: 1px solid var(--border);
    background: transparent;
    text-align: left;
    cursor: pointer;
}
.conversation:hover {
    background: var(--bg-hover);
}
.conversation.active {
    background: var(--primary-soft);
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
.convBody {
    min-width: 0;
    flex: 1;
}
.convTop {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
}
.convName {
    overflow: hidden;
    color: #0f172a;
    font-size: 14px;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.convTime {
    flex-shrink: 0;
    color: #94a3b8;
    font-size: 11px;
}
.convPreview {
    display: block;
    overflow: hidden;
    margin-top: 4px;
    color: #64748b;
    font-size: 12px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.convPin,
.convMute {
    display: inline-flex;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    padding: 2px;
    color: #94a3b8;
    line-height: 0;
    transition: 0.15s;
}
.convPin:hover,
.convMute:hover,
.convPin:focus-visible,
.convMute:focus-visible {
    color: #64748b;
}
.convPin.pinned {
    color: #f59e0b;
}
.convMute.muted {
    color: #ef4444;
}
.conversation:hover .convPin:not(.pinned),
.conversation:hover .convMute:not(.muted) {
    color: #475569;
}
.conversation:hover .convPin {
    opacity: 0.75;
}
.conversation:hover .convPin.pinned {
    opacity: 1;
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
.unreadGuideMore {
    margin-left: auto;
    color: #2563eb;
    font-size: 11px;
}
.unreadDivider {
    display: flex;
    align-items: center;
    gap: 10px;
    margin: 4px 0 14px;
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
.thread {
    display: flex;
    min-width: 0;
    flex: 1;
    flex-direction: column;
    position: relative;
}
.threadHead {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 12px 18px;
    border-bottom: 1px solid var(--border);
    background: var(--bg-surface);
}
.threadIdentity {
    display: flex;
    min-width: 0;
    flex-direction: column;
    line-height: 1.35;
}
.threadIdentity strong {
    overflow: hidden;
    color: var(--text-primary);
    font-size: 15px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.threadIdentity span {
    color: var(--text-secondary);
    font-size: 12px;
}
.threadIdentity a {
    color: #2563eb;
    text-decoration: none;
}
.presence {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    margin-left: 8px;
    color: #94a3b8;
    font-size: 12px;
    line-height: 1;
    vertical-align: middle;
}
.presenceDot {
    display: inline-block;
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background: #cbd5e1;
}
.presence.online {
    color: #16a34a;
}
.presence.online .presenceDot {
    background: #22c55e;
}
.presence.typing {
    color: #2563eb;
}
.presence.typing .presenceDot {
    background: #3b82f6;
}
.typingRow {
    display: flex;
    padding: 6px 18px;
}
.typingBubble {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    padding: 10px 14px;
    background: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 14px;
    box-shadow: 0 1px 2px rgba(15, 23, 42, 0.06);
}
.typingBubble span {
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background: #94a3b8;
    animation: typingDot 1.2s infinite ease-in-out;
}
.typingBubble span:nth-child(2) { animation-delay: 0.18s; }
.typingBubble span:nth-child(3) { animation-delay: 0.36s; }
@keyframes typingDot {
    0%, 60%, 100% { transform: translateY(0); opacity: 0.5; }
    30% { transform: translateY(-4px); opacity: 1; }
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
    background: #fff;
    border: 1px solid #3b82f6;
    border-radius: 12px;
    color: #2563eb;
    font-size: 15px;
    font-weight: 600;
    box-shadow: 0 6px 20px rgba(37, 99, 235, 0.18);
}
.mobileBack {
    display: none;
    padding: 4px 8px;
    border: 1px solid #cbd5e1;
    border-radius: 6px;
    background: #fff;
    color: #334155;
    cursor: pointer;
}
.messageArea {
    flex: 1;
    overflow-y: auto;
    padding: 18px;
    background: var(--bg-surface-2);
}
.centerHint {
    padding: 28px 12px;
    color: #94a3b8;
    font-size: 13px;
    text-align: center;
}
.loadOlderBtn {
    display: block;
    margin: 0 auto 16px;
    padding: 4px 12px;
    border: 1px solid #cbd5e1;
    border-radius: 12px;
    background: rgba(255, 255, 255, .8);
    color: #64748b;
    font-size: 12px;
    cursor: pointer;
}
.loadOlderBtn:disabled {
    cursor: default;
    opacity: .6;
}
.dayLabel {
    margin: 6px 0 14px;
    color: #94a3b8;
    font-size: 11px;
    text-align: center;
}
.messageRow {
    display: flex;
    align-items: flex-start;
    flex-direction: column;
    margin-bottom: 12px;
    border-radius: 10px;
    transition: background .25s ease, box-shadow .25s ease;
}
.messageRow.fromMe {
    align-items: flex-end;
}
.messageRow.highlighted {
    background: rgba(250, 204, 21, .22);
    box-shadow: 0 0 0 5px rgba(250, 204, 21, .22);
}
.messageBubble {
    width: fit-content;
    max-width: min(74%, 640px);
    padding: 9px 13px;
    border-radius: 4px 12px 12px 12px;
    background: var(--bg-surface);
    color: var(--text-primary);
    font-size: 14px;
    line-height: 1.55;
    overflow-wrap: anywhere;
    white-space: pre-wrap;
    box-shadow: 0 1px 2px rgba(15, 23, 42, .06);
}
.messageRow.fromMe .messageBubble {
    border-radius: 12px 4px 12px 12px;
    background: #2563eb;
    color: #fff;
}
.messageBubble.attachmentBubble {
    width: fit-content;
}
.quoteCard {
    display: flex;
    width: fit-content;
    min-width: 220px;
    max-width: 100%;
    box-sizing: border-box;
    gap: 8px;
    align-items: flex-start;
    margin-bottom: 8px;
    padding: 8px 10px;
    border: none;
    border-left: 3px solid var(--primary);
    border-radius: 6px;
    background: var(--primary-soft);
    color: var(--text-primary);
    font-size: 12px;
    text-align: left;
    cursor: pointer;
}
.messageRow.fromMe .quoteCard {
    border-left-color: rgba(255, 255, 255, .65);
    background: rgba(255, 255, 255, .16);
    color: #fff;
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
.messageRow.fromMe .quoteType {
    background: rgba(255, 255, 255, .25);
    color: #fff;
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
    color: #64748b;
    font-size: 11px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.messageRow.fromMe .quotePreview {
    color: rgba(255, 255, 255, .75);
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
    max-height: 300px;
    border-radius: 8px;
    object-fit: contain;
    cursor: zoom-in;
}
.imageLoading {
    display: flex;
    width: 220px;
    height: 120px;
    align-items: center;
    justify-content: center;
    border-radius: 8px;
    background: #eef2f7;
    color: #94a3b8;
    font-size: 12px;
}
.messageRow.fromMe .imageLoading {
    background: rgba(255, 255, 255, .18);
    color: rgba(255, 255, 255, .8);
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
.messageRow.fromMe .imageDownload {
    color: rgba(255, 255, 255, .88);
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
    background: #f8fafc;
    color: #334155;
}
.messageRow.fromMe .fileCard {
    background: rgba(255, 255, 255, .16);
    color: #fff;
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
    color: #64748b;
    font-size: 11px;
}
.messageRow.fromMe .fileMeta span {
    color: rgba(255, 255, 255, .78);
}
.fileDownload {
    flex: 0 0 auto;
    padding: 3px 9px;
    border: 1px solid #bfdbfe;
    border-radius: 5px;
    background: #fff;
    color: #2563eb;
    font-size: 12px;
    cursor: pointer;
}
.messageRow.fromMe .fileDownload {
    border-color: rgba(255, 255, 255, .55);
    background: transparent;
    color: #fff;
}
.messageFooter {
    display: flex;
    gap: 8px;
    align-items: center;
    margin-top: 3px;
}
.messageTime {
    color: #94a3b8;
    font-size: 11px;
    white-space: nowrap;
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
.messageRow.fromMe .forwardTag {
    border-color: rgba(255, 255, 255, .35);
    background: rgba(255, 255, 255, .14);
    color: #fff;
}
.quoteAction:disabled {
    cursor: default;
    opacity: .45;
}
:global(body.chatPageOpen .pageBackBtn) {
    display: none;
}
.composer {
    position: relative;
    padding: 10px 14px 12px;
    border-top: 1px solid var(--border);
    background: var(--bg-surface);
}
.selectedQuote {
    display: flex;
    gap: 6px;
    align-items: center;
    margin-bottom: 7px;
    padding: 6px 8px;
    border-left: 3px solid var(--primary);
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
    color: #334155;
    font-weight: 600;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.selectedQuotePreview {
    overflow: hidden;
    flex: 1;
    color: #64748b;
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
    color: #64748b;
    font-size: 16px;
    line-height: 1;
    cursor: pointer;
}
.clearQuote:hover {
    background: #e2e8f0;
}
.stickerBody {
    line-height: 0;
}
.stickerImg {
    display: block;
    width: 108px;
    max-height: 108px;
    height: auto;
    margin: -2px;
    user-select: none;
}
.stickerPanel {
    border: 1px solid #e2e8f0;
    border-radius: 8px;
    background: #f8fafc;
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
    color: #64748b;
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
    background: #fff;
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
    border: 1px solid #e2e8f0;
    background: #fff;
    border-radius: 6px;
    padding: 2px 10px;
    font-size: 12px;
    color: #64748b;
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
    background: #fff;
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
    gap: 6px;
    align-items: center;
    margin-bottom: 6px;
}
.toolBtn {
    padding: 4px 9px;
    border: 1px solid #dbe3ee;
    border-radius: 5px;
    background: #f8fafc;
    color: #475569;
    font-size: 12px;
    cursor: pointer;
}
.toolBtn:hover,
.toolBtn.active {
    border-color: #93c5fd;
    background: #eff6ff;
    color: #2563eb;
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
    margin-bottom: 6px;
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
    color: #64748b;
    font-size: 12px;
}
.voiceCancel {
    padding: 5px 12px;
    border: 1px solid #cbd5e1;
    border-radius: 5px;
    background: #fff;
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
.toolHint {
    margin-left: auto;
    color: #94a3b8;
    font-size: 11px;
}
.hiddenFileInput {
    display: none;
}
.quotePanel {
    position: absolute;
    bottom: calc(100% - 4px);
    left: 14px;
    z-index: 20;
    width: min(430px, calc(100% - 28px));
    box-sizing: border-box;
    padding: 10px;
    border: 1px solid #dbe3ee;
    border-radius: 9px;
    background: #fff;
    box-shadow: 0 12px 30px rgba(15, 23, 42, .16);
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
    background: #f1f5f9;
    color: #64748b;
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
    background: #f8fafc;
}
.quoteResultName {
    overflow: hidden;
    flex: 1;
    color: #334155;
    font-size: 13px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.quoteResultMeta {
    flex: 0 0 auto;
    color: #94a3b8;
    font-size: 11px;
}
.composer textarea {
    display: block;
    width: 100%;
    min-height: 54px;
    max-height: 130px;
    box-sizing: border-box;
    padding: 9px 10px;
    border: 1px solid var(--border-strong);
    border-radius: 8px;
    background: var(--bg-page);
    color: var(--text-primary);
    font: inherit;
    font-size: 14px;
    line-height: 1.45;
    outline: none;
    resize: vertical;
}
.composer textarea:focus {
    border-color: #60a5fa;
    box-shadow: 0 0 0 2px rgba(96, 165, 250, .18);
}
.composerBar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-top: 6px;
}
.counter {
    color: #94a3b8;
    font-size: 11px;
}
.counter.over {
    color: #dc2626;
}
.sendBtn {
    padding: 6px 22px;
    border: none;
    border-radius: 6px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    cursor: pointer;
}
.sendBtn:disabled {
    background: #cbd5e1;
    cursor: default;
}
.placeholderPane {
    align-items: center;
    justify-content: center;
    background: var(--bg-surface-2);
}
.placeholder {
    display: flex;
    align-items: center;
    flex-direction: column;
    gap: 7px;
    padding: 24px;
    color: var(--text-secondary);
    text-align: center;
}
.placeholderIcon {
    font-size: 40px;
    line-height: 1;
    opacity: .75;
}
.placeholder strong {
    color: var(--text-primary);
    font-size: 16px;
}
.placeholder span {
    font-size: 13px;
}
@media (max-width: 768px) {
    .pageHead {
        align-items: flex-start;
        flex-direction: column;
        gap: 8px;
    }
    .subtitle,
    .userListLink {
        display: none;
    }
    .headActions {
        width: 100%;
        justify-content: flex-end;
    }
    .chatShell {
        height: calc(100vh - 172px);
        min-height: 420px;
        border-radius: 0;
    }
    .sidebar {
        flex-basis: 100%;
        border-right: none;
    }
    .sidebar.hideOnMobile,
    .placeholderPane {
        display: none;
    }
    .mobileBack {
        display: inline-flex;
    }
    .threadHead {
        padding: 9px 12px;
    }
    .messageArea {
        padding: 12px;
    }
    .messageBubble {
        max-width: 84%;
    }
    .messageBubble.attachmentBubble {
        width: 84%;
    }
    .toolHint {
        display: none;
    }
    .quotePanel {
        left: 8px;
        width: calc(100% - 16px);
    }
}
</style>
