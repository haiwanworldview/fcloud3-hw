<script setup lang="ts">
import { ref, computed, watch, nextTick, onMounted, onUnmounted } from 'vue';
import { injectApi, injectPop } from '@/provides';
import { useAiChatDraftStore } from '@/utils/globalStores/aiChatDraft';
import { marked } from 'marked';
import DOMPurify from 'dompurify';
import type { AiMessage, AiChatChunk, AiToolCallInfo } from '@/models/ai/aiConversation';
import { AiMessageRole, AiMessageStatus } from '@/models/ai/aiConversation';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import AiChatTypingDots from '@/components/Ai/AiChatTypingDots.vue';
import ToolCallDisplay from '@/components/Ai/ToolCallDisplay/ToolCallDisplay.vue';
import { useAiRoutesJump } from '@/pages/Ai/routes/routesJump';
import { isWindows, isMacOS } from '@/utils/browserInfo';
import newChatIcon from '@/assets/newChat.svg';

marked.setOptions({ breaks: true });

const props = defineProps<{
    aiInstanceConfigId: number;
    conversationId?: number;
    currentWikiItemId?: number;
    /** 当前对话持久绑定的词条 Id（来自对话对象，与 currentWikiItemId 页面上下文相区分） */
    boundWikiItemId?: number;
    /** 词条正文选区文本（词条页传入）：发送时随当次请求附带，不入库 */
    selectedText?: string;
    /** 选区覆盖的段落序号（1 开始，与 get_wiki_para_list / get_wiki_paras 一致） */
    selectedParaIndexes?: number[];
    conversationTitle?: string;
    /** 当前对话指定的模型名（新建对话时选定），优先于实例默认模型显示 */
    conversationModelName?: string | null;
    ready?: boolean;
    /** 窄布局（对话列表折叠进侧栏）由父组件按容器宽度计算后传入：
     *  无对话时显示“新对话”按钮，消息气泡放宽占宽 */
    narrow?: boolean;
}>();

const emit = defineEmits<{
    (e: 'sent'): void;
    /** 生成流开始（首个 chunk 到达）：此时用户消息与对话标题已落库，父组件可刷新列表与标题 */
    (e: 'started'): void;
    (e: 'renamed', title: string): void;
    /** 对话的绑定词条被修改（切换为当前词条或解除绑定），父组件回写对话对象 */
    (e: 'wikiBindingChanged', wikiItemId: number): void;
    /** 用户清空了词条选区（通过选区 bar 的 ✕ 按钮） */
    (e: 'clearSelection'): void;
    (e: 'create'): void;
}>();

const api = injectApi();
const pop = injectPop();
const draftStore = useAiChatDraftStore();
const { jumpToAiGuide } = useAiRoutesJump();

// 本地展示用消息：附加解析后的工具调用列表与“正在使用”标记（仅流式期间为 true）
interface DisplayMessage extends AiMessage {
    toolCallList?: AiToolCallInfo[];
    toolInUse?: boolean;
}

const messages = ref<DisplayMessage[]>([]);
const prompt = ref('');
const loading = ref(false);
const streaming = ref(false);
const messagesEndRef = ref<HTMLDivElement>();
const messagesContainerRef = ref<HTMLDivElement>();

// 当前接收循环所属的对话及其中止控制器：切换对话/组件卸载时中止旧循环，
// 旧循环后续的写入一律丢弃（fire-and-forget 下服务端生成继续，仅停止本组件的订阅），避免串台
let activeStream: { conversationId: number; abort: AbortController } | undefined;

function isStreamActive(conversationId: number, abort: AbortController): boolean {
    return activeStream?.abort === abort
        && activeStream.conversationId === conversationId
        && !abort.signal.aborted;
}

function abortActiveStream() {
    activeStream?.abort.abort();
    activeStream = undefined;
}

const displayTitle = computed(() => props.conversationTitle || '新对话');

// 窄模式头部信息条：当前实例名 · 模型名（对话指定模型优先，其次实例默认模型）
const currentInstanceInfo = computed(() => {
    const inst = instances.value.find(x => x.Id === props.aiInstanceConfigId);
    if (!inst) return '';
    const name = inst.InstanceName || '未命名实例';
    const model = props.conversationModelName || inst.DefaultModelName;
    return model ? `${name} · ${model}` : name;
});

onMounted(() => {
    document.addEventListener('visibilitychange', resumeOnVisible);
});
onUnmounted(() => {
    document.removeEventListener('visibilitychange', resumeOnVisible);
    abortActiveStream();
});

const instances = ref<AiInstanceConfigSummary[]>([]);
async function loadInstances() {
    if (!props.ready) return;
    const list = await api.ai.instanceConfig.getMyAvailableInstances();
    instances.value = list || [];
}
// 已成功加载消息列表的对话 id：ready 抖动（false→true）或切回前台时据此判断是否需要补加载，
// 避免“conversationId 先于 ready 就位”时 loadMessages/resumeIfGenerating 被跳过后无人补偿
let loadedConversationId: number | undefined;

// 对话与登录状态合并监听：任一变化时确保当前对话的消息加载与生成流恢复到位
watch([() => props.conversationId, () => props.ready], async ([id, r], [oldId]) => {
    if (r) {
        loadInstances();
    }
    if (id !== oldId) {
        // 切换对话：中止旧对话的接收循环（服务端生成不受影响），并复位加载/流式状态
        abortActiveStream();
        loading.value = false;
        streaming.value = false;
        // 切换前先保存旧对话的草稿，再填入新对话已保存的草稿（没有则置空）
        if (oldId) {
            draftStore.setDraft(oldId, prompt.value);
        }
        prompt.value = id ? draftStore.getDraft(id) : '';
        loadedConversationId = undefined;
        if (!id) {
            messages.value = [];
            return;
        }
    } else if (!id || !r || loadedConversationId === id || activeStream) {
        // 仅 ready 变化：对话已加载或正在流式接收时无需处理
        return;
    }
    if (!r) return;
    await loadMessages(id);
    await resumeIfGenerating(id);
}, { immediate: true });

// 输入内容变化时同步保存草稿（发送后清空也会顺带清除草稿）
watch(prompt, (val) => {
    if (props.conversationId) {
        draftStore.setDraft(props.conversationId, val);
    }
});

watch(messages, () => {
    // 仅在已处于底部附近时才跟随滚动，避免打断用户向上翻阅
    if (isNearBottom()) {
        scrollToBottom();
    }
}, { deep: true });

function isNearBottom(): boolean {
    const el = messagesContainerRef.value;
    if (!el) return true;
    return el.scrollHeight - el.scrollTop - el.clientHeight <= 50;
}

function scrollToBottom() {
    nextTick(() => {
        messagesEndRef.value?.scrollIntoView({ behavior: 'smooth' });
    });
}

async function loadMessages(conversationId: number) {
    loading.value = true;
    const list = await api.ai.chat.getMessages(conversationId);
    // 等待接口期间可能已切换到别的对话（连续切换时 watcher 会重叠执行），过期结果直接丢弃
    if (conversationId !== props.conversationId) return;
    messages.value = (list || []).map(m => ({
        ...m,
        toolCallList: parseToolCalls(m.ToolCalls),
        toolInUse: false
    }));
    loadedConversationId = conversationId;
    loading.value = false;
    // 加载历史对话时始终滚到最底部
    scrollToBottom();
}

function parseToolCalls(toolCallsJson: string | null): AiToolCallInfo[] {
    if (!toolCallsJson) return [];
    try {
        const parsed: unknown = JSON.parse(toolCallsJson);
        if (Array.isArray(parsed)) {
            const result: AiToolCallInfo[] = [];
            for (const x of parsed as Record<string, unknown>[]) {
                if (typeof x?.Name === 'string') {
                    result.push({
                        Name: x.Name,
                        Arguments: typeof x.Arguments === 'string' ? x.Arguments : '',
                        TextOffset: typeof x.TextOffset === 'number' ? x.TextOffset : null,
                        CallId: typeof x.CallId === 'string' ? x.CallId : null,
                        Result: typeof x.Result === 'string' ? x.Result : null
                    });
                }
            }
            return result;
        }
    } catch {
        // 历史数据中可能存在无法解析的内容，忽略即可
    }
    return [];
}

async function send() {
    if (!prompt.value.trim()) return;
    const conversationId = props.conversationId;
    if (!conversationId) {
        pop.value.show('请先创建或选择一个对话', 'warning');
        return;
    }
    const userPrompt = prompt.value;
    prompt.value = '';
    appendUserMessage(userPrompt);
    // 本接收循环绑定当前对话：之后的 chunk 消费与状态收尾都要求循环仍属于该对话
    const abort = new AbortController();
    activeStream = { conversationId, abort };
    loading.value = true;
    streaming.value = true;
    try {
        // 首个 chunk 到达时通知父组件：此时用户消息与自动生成的标题已落库，可立即刷新
        await streamWithReconnect(userPrompt, conversationId, abort, () => emit('started'));
    } catch (e) {
        if (abort.signal.aborted) return; // 已切换对话：静默丢弃，不污染新对话
        pop.value.show('AI 请求失败', 'failed');
        if (e instanceof Error) {
            markAssistantFailed(e.message);
        }
        console.error(e);
    } finally {
        // 只有本循环仍是当前接收流（未被切换对话中止）时才复位状态并通知父组件，
        // 避免旧流的收尾污染新对话的 loading/streaming 状态
        if (activeStream?.abort === abort) {
            activeStream = undefined;
            loading.value = false;
            streaming.value = false;
            // 流结束，所有工具调用视为已完成
            for (const m of messages.value) {
                m.toolInUse = false;
            }
            emit('sent');
        }
    }
}

// 发送并带断线自动重连：首次 seq=0 表示启动新生成；
// 重连时按已接收序号续传，若一个 chunk 都没收到过则用探测模式（resumeFromSeq=-1）
// 订阅已有会话，避免重复启动生成。seq 是本生成流的局部状态，不与其他对话共享
async function streamWithReconnect(userPrompt: string, conversationId: number, abort: AbortController,
    onFirstChunk?: () => void) {
    const maxAttempts = 4; // 首次 + 3 次重连
    let seq = 0; // 本生成流已接收的 chunk 序号（与服务端会话缓冲区的序号一致）
    let firstChunkNotified = false;
    for (let attempt = 1; ; attempt++) {
        const resumeFromSeq = attempt === 1 ? 0 : (seq > 0 ? seq : -1);
        seq = Math.max(resumeFromSeq, 0);
        try {
            const received = await fetchStreamSuggestions(userPrompt, resumeFromSeq,
                conversationId, abort.signal, (chunk) => {
                    if (!isStreamActive(conversationId, abort)) return;
                    if (!firstChunkNotified) {
                        firstChunkNotified = true;
                        onFirstChunk?.();
                    }
                    seq++;
                    consumeChunk(chunk);
                });
            if (attempt > 1 && received === 0) {
                throw new Error('连接中断且无法恢复，请稍后重新发送');
            }
            return;
        } catch (e) {
            if (abort.signal.aborted) return; // 已切换对话：静默退出
            if (attempt >= maxAttempts) throw e;
            pop.value.show('连接中断，正在尝试恢复…', 'warning');
            await new Promise(r => setTimeout(r, 3000));
        }
    }
}

// 进入已有对话时：若有进行中的生成（例如刷新/重开页面前发起的），恢复流式接收。
// 返回是否确实启动了恢复（false 表示无进行中生成或等待期间已切换对话）
async function resumeIfGenerating(conversationId: number): Promise<boolean> {
    const generating = await api.ai.chat.getGenerationStatus(conversationId);
    if (!generating) return false;
    if (conversationId !== props.conversationId) return false; // 等待状态查询期间已切换对话
    const abort = new AbortController();
    activeStream = { conversationId, abort };
    loading.value = true;
    streaming.value = true;
    try {
        await fetchStreamSuggestions('', -1, conversationId, abort.signal, (chunk) => {
            if (!isStreamActive(conversationId, abort)) return;
            consumeChunk(chunk);
        });
    } catch (e) {
        if (!abort.signal.aborted) {
            console.error(e);
        }
    } finally {
        // 只有本循环仍是当前接收流时才复位状态并回写持久化消息，
        // 避免切换对话后把新对话的消息列表替换成旧对话的
        if (activeStream?.abort === abort) {
            activeStream = undefined;
            loading.value = false;
            streaming.value = false;
            for (const m of messages.value) {
                m.toolInUse = false;
            }
            // 以数据库中的持久化结果为准，替换恢复期间临时渲染的气泡
            await loadMessages(conversationId);
        }
    }
    return true;
}

// 页面从后台切回可见时确保恢复：切后台期间浏览器可能中断流式连接，
// 此时本地接收循环已因错误退出（activeStream 清空），而服务端生成可能仍在继续
async function resumeOnVisible() {
    if (document.visibilityState !== 'visible') return;
    const id = props.conversationId;
    if (!id || !props.ready || activeStream) return;
    const resumed = await resumeIfGenerating(id);
    if (resumed || id !== props.conversationId) return;
    // 生成已在后台期间结束：若本地残留中断留下的失败气泡（未持久化，Id 为 0），以数据库为准同步一次
    const last = messages.value[messages.value.length - 1];
    if (last && last.Id === 0 && isFailed(last)) {
        await loadMessages(id);
    }
}

// 返回本次连接收到的 chunk 数量（0 可用于识别"会话不存在"的探测结果）。
// 每个 chunk 经 onChunk 回调交给调用方，由调用方判断是否仍属于当前对话
async function fetchStreamSuggestions(userPrompt: string, resumeFromSeq: number,
    conversationId: number, signal: AbortSignal,
    onChunk: (chunk: AiChatChunk) => void): Promise<number> {
    const url = `${import.meta.env.VITE_ApiUrlBase || ''}/api/AiChat/GetSuggestions`;

    const token = localStorage.getItem('fcloudAuthToken');
    const response = await fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'Authorization': `Bearer ${token ?? ''}`
        },
        // 重连（resumeFromSeq !== 0）不携带 prompt/选区：服务端天然忽略，前端也不传，语义清晰
        body: JSON.stringify({
            aiInstanceConfigId: props.aiInstanceConfigId,
            prompt: userPrompt,
            conversationId,
            resumeFromSeq,
            selection: resumeFromSeq === 0 ? props.selectedText : undefined,
            selectionParaIndexes: resumeFromSeq === 0 ? props.selectedParaIndexes : undefined
        }),
        signal
    });

    if (!response.ok) {
        if (response.status === 401) {
            throw new Error('请登录');
        }
        if (response.status === 429) {
            throw new Error('请求频率过高，请稍后再试');
        }
        throw new Error(`请求失败: ${response.status}`);
    }

    const reader = response.body?.getReader();
    if (!reader) {
        throw new Error('无法读取响应流');
    }

    let received = 0;
    const decoder = new TextDecoder();
    let buffer = '';

    while (true) {
        const { done, value } = await reader.read();
        if (done) break;
        buffer += decoder.decode(value, { stream: true });
        const lines = buffer.split('\n');
        buffer = lines.pop() ?? '';
        for (const line of lines) {
            if (!line.trim()) continue;
            onChunk(JSON.parse(line) as AiChatChunk);
            received++;
        }
    }

    if (buffer.trim()) {
        onChunk(JSON.parse(buffer) as AiChatChunk);
        received++;
    }
    return received;
}

function consumeChunk(chunk: AiChatChunk) {
    if (chunk.Error) {
        markAssistantFailed(chunk.Error);
        return;
    }
    if (chunk.ToolCalls && chunk.ToolCalls.length > 0) {
        updateToolCalls(chunk.ToolCalls);
    }
    if (chunk.Text) {
        appendAssistantMessage(chunk.Text);
    }
}

// 更新当前 assistant 消息的工具调用列表（chunk 中携带的是累积列表，直接覆盖）。
// 工具调用可能先于任何文本出现，此时补一个空的 assistant 气泡。
function updateToolCalls(toolCalls: AiToolCallInfo[]) {
    let last = messages.value[messages.value.length - 1];
    if (!last || last.Role !== AiMessageRole.Assistant || isFailed(last)) {
        appendAssistantMessage('');
        last = messages.value[messages.value.length - 1];
    }
    if ((last.toolCallList?.length ?? 0) < toolCalls.length) {
        last.toolInUse = true;
    }
    last.toolCallList = toolCalls;
}

function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) {
        e.preventDefault();
        send();
    }
    // 仅 Enter 不拦截，正常换行
}

// 发送按钮下半边的快捷键提示：Windows 显示 Ctrl+Enter，macOS 显示 ⌘+Enter，其他系统不显示
const sendShortcutHint = computed(() => {
    if (isWindows) return 'Ctrl+Enter';
    if (isMacOS) return '⌘+Enter';
    return null;
});

async function rename() {
    if (!props.conversationId) return;
    const newTitle = window.prompt('请输入新标题:', displayTitle.value);
    if (newTitle && newTitle !== displayTitle.value) {
        const ok = await api.ai.chat.renameConversation(props.conversationId, newTitle);
        if (ok) {
            emit('renamed', newTitle);
        }
    }
}

// ===== 绑定词条展示与切换 =====
const boundWikiTitle = ref<string | null>(null);
const boundTitleLoaded = ref(false);
let titleRequestedForId: number | undefined;

// 绑定词条变化时重新取标题；等待接口期间绑定又变化则丢弃过期结果
watch([() => props.boundWikiItemId, () => props.ready], async ([id, r]) => {
    titleRequestedForId = id;
    boundWikiTitle.value = null;
    boundTitleLoaded.value = false;
    if (!r || !id || id <= 0) return;
    const title = await api.ai.chat.getWikiTitle(id);
    if (titleRequestedForId !== id) return;
    boundWikiTitle.value = title;
    boundTitleLoaded.value = true;
}, { immediate: true });

// 已有词条绑定、或处于词条页且绑定与该词条不符时显示
const wikiBindingBarVisible = computed(() => {
    if (!props.conversationId) return false;
    const bound = props.boundWikiItemId ?? 0;
    if (bound > 0) return true;
    return !!props.currentWikiItemId && props.currentWikiItemId !== bound;
});

// 词条页中绑定与当前词条不符（含未绑定）时提供切换
const showSwitchWikiBtn = computed(() =>
    !!props.currentWikiItemId && props.currentWikiItemId !== (props.boundWikiItemId ?? 0));

// 非词条页（独立 AI 对话页）且存在绑定时提供解除
const showUnbindWikiBtn = computed(() =>
    !props.currentWikiItemId && (props.boundWikiItemId ?? 0) > 0);

function showSelectionHint() {
    window.alert('AI 会获知的你当前选中的文本区域，如果不再需要围绕它展开话题，请点击 ✕ 清除')

    console.log('词条选区调试：', {
        text: props.selectedText,
        paraIndexes: props.selectedParaIndexes
    });
}

async function switchToCurrentWiki() {
    if (!props.conversationId || !props.currentWikiItemId) return;
    const ok = await api.ai.chat.setConversationWikiItem(props.conversationId, props.currentWikiItemId);
    if (ok) emit('wikiBindingChanged', props.currentWikiItemId);
}

async function unbindWiki() {
    if (!props.conversationId) return;
    const ok = await api.ai.chat.setConversationWikiItem(props.conversationId, 0);
    if (ok) emit('wikiBindingChanged', 0);
}

function roleClass(role: AiMessageRole): string {
    switch (role) {
        case AiMessageRole.User: return 'user';
        case AiMessageRole.Assistant: return 'assistant';
        case AiMessageRole.Tool: return 'tool';
        default: return 'system';
    }
}

function renderMarkdown(content: string | null): string {
    if (!content) return '';
    const html = marked.parse(content) as string;
    return DOMPurify.sanitize(html);
}

const isFailed = (m: AiMessage): boolean => {
    return m.Status === AiMessageStatus.Failed;
}

// AI 尚未开始输出（或刚失败）时的等待期：最后一条不是未失败的 assistant 消息，
// 此时在列表末尾单独显示打字点，覆盖“已发送但无任何气泡”的真空期
const pendingDots = computed(() => {
    if (!streaming.value || messages.value.length === 0) return false;
    const last = messages.value[messages.value.length - 1];
    return last.Role !== AiMessageRole.Assistant || isFailed(last);
});

function displayContent(m: AiMessage): string {
    const content = m.Content ?? '';
    if (isFailed(m) && m.ErrorMessage) {
        const errorText = `请求失败：${m.ErrorMessage}`;
        return content ? `${content}\n\n${errorText}` : errorText;
    }
    return content;
}

interface ToolTag {
    info: AiToolCallInfo;
    /** 是否为该消息全部工具调用中的最后一个（“正在使用”状态只挂在它上面） */
    last: boolean;
}
interface ContentSegment {
    text: string;
    tools: ToolTag[];
}

// 把 assistant 内容按工具调用的文本偏移（TextOffset）切段，工具标签插入对应位置；
// 缺少偏移信息（旧数据）时回退为工具标签全部平铺在文本上方
function contentSegments(m: DisplayMessage): ContentSegment[] {
    const content = displayContent(m);
    const tools = m.toolCallList ?? [];
    if (tools.length === 0) {
        return [{ text: content, tools: [] }];
    }
    const offsets: number[] = [];
    for (const t of tools) {
        if (typeof t.TextOffset !== 'number') {
            const tags = tools.map((info, i) => ({ info, last: i === tools.length - 1 }));
            return [{ text: '', tools: tags }, { text: content, tools: [] }];
        }
        offsets.push(t.TextOffset);
    }
    const segments: ContentSegment[] = [];
    let pos = 0;
    tools.forEach((t, i) => {
        // 偏移量钳制在 [已消费位置, 文本长度] 内，容忍异常数据
        const off = Math.min(Math.max(offsets[i], pos), content.length);
        segments.push({ text: content.slice(pos, off), tools: [{ info: t, last: i === tools.length - 1 }] });
        pos = off;
    });
    segments.push({ text: content.slice(pos), tools: [] });
    return segments;
}

function appendUserMessage(content: string) {
    messages.value.push({
        Id: 0,
        ConversationId: props.conversationId ?? 0,
        Role: AiMessageRole.User,
        Content: content,
        ToolCalls: null,
        Order: messages.value.length + 1,
        InputTokenCount: 0,
        OutputTokenCount: 0,
        ModelName: null,
        Status: AiMessageStatus.Sent,
        ErrorMessage: null,
        Created: new Date().toISOString()
    });
}

function appendAssistantMessage(content: string) {
    const last = messages.value[messages.value.length - 1];
    if (last && last.Role === AiMessageRole.Assistant && !isFailed(last)) {
        // 工具调用后又出现文本，说明工具已返回、模型继续输出
        last.toolInUse = false;
        last.Content = (last.Content || '') + content;
    } else {
        messages.value.push({
            Id: 0,
            ConversationId: props.conversationId ?? 0,
            Role: AiMessageRole.Assistant,
            Content: content,
            ToolCalls: null,
            Order: messages.value.length + 1,
            InputTokenCount: 0,
            OutputTokenCount: 0,
            ModelName: null,
            Status: AiMessageStatus.Received,
            ErrorMessage: null,
            Created: new Date().toISOString()
        });
    }
}

function markAssistantFailed(errorMessage: string) {
    const last = messages.value[messages.value.length - 1];
    if (last && last.Role === AiMessageRole.Assistant && !isFailed(last)) {
        last.Status = AiMessageStatus.Failed;
        last.ErrorMessage = errorMessage;
        last.toolInUse = false;
        return;
    }
    // 错误发生在任何 AI 输出之前时，补一个失败状态的气泡
    messages.value.push({
        Id: 0,
        ConversationId: props.conversationId ?? 0,
        Role: AiMessageRole.Assistant,
        Content: null,
        ToolCalls: null,
        Order: messages.value.length + 1,
        InputTokenCount: 0,
        OutputTokenCount: 0,
        ModelName: null,
        Status: AiMessageStatus.Failed,
        ErrorMessage: errorMessage,
        Created: new Date().toISOString()
    });
}
</script>

<template>
    <div :class="['aiChatMessageArea', { narrow }]">
        <div class="chatHeader">
            <div class="titleOuter" @click="rename">
                <div class="title">{{ conversationId ? displayTitle : '' }}</div>
                <div v-if="narrow && currentInstanceInfo" class="instanceInfoBar">{{ currentInstanceInfo }}</div>
            </div>
            <slot name="header-left"></slot>
        </div>
        <template v-if="conversationId">
            <div class="messages" ref="messagesContainerRef">
                <div v-for="(m, idx) in messages" :key="m.Order" :class="['msg', roleClass(m.Role), { failed: isFailed(m) }]">
                    <div v-if="m.Role === AiMessageRole.Assistant" class="msgContent md">
                        <template v-for="(seg, si) in contentSegments(m)" :key="si">
                            <template v-if="seg.tools.length">
                                <ToolCallDisplay v-for="(tt, i) in seg.tools" :key="i"
                                    :info="tt.info" :in-use="m.toolInUse === true && tt.last"
                                    :persisted="m.Id > 0" />
                            </template>
                            <div v-if="seg.text" v-html="renderMarkdown(seg.text)"></div>
                        </template>
                        <AiChatTypingDots v-if="streaming && idx === messages.length - 1" />
                    </div>
                    <div v-else class="msgContent">{{ m.Content }}</div>
                </div>
                <div v-if="pendingDots" class="msg assistant">
                    <div class="msgContent md"><AiChatTypingDots /></div>
                </div>
                <div ref="messagesEndRef"></div>
            </div>
            <div v-if="wikiBindingBarVisible" class="wikiBindingBar">
                <span v-if="boundWikiItemId" class="boundTitle" :class="{boundTitleWrong: showSwitchWikiBtn}">
                    已绑定词条：{{ boundTitleLoaded ? (boundWikiTitle ?? '（不可访问）') : '加载中…' }}
                </span>
                <span v-else class="boundTitle" :class="{boundTitleWrong: showSwitchWikiBtn}">当前对话未绑定词条</span>
                <button v-if="showSwitchWikiBtn" class="bindingBtn" @click="switchToCurrentWiki">切换为当前词条</button>
                <button v-else-if="showUnbindWikiBtn" class="bindingBtn" @click="unbindWiki">解除绑定</button>
            </div>
            <div v-if="selectedText" class="selectionBar">
                <span class="selectionLabel">已选中文本: </span>
                <span class="selectionText" @click="showSelectionHint">{{ selectedText }}</span>
                <button class="clearSelectionBtn" title="清除选区" @click="emit('clearSelection')">✕</button>
            </div>
            <div class="inputArea">
                <textarea
                    v-model="prompt"
                    placeholder="向 AI 询问创作建议..."
                    @keydown="handleKeydown"
                    :disabled="loading"
                />
                <button :class="{ sendDisabled: loading || !prompt.trim() }"
                        @click="send" :disabled="loading || !prompt.trim()">
                    <span>发送</span>
                    <span v-if="sendShortcutHint" class="sendHint">{{ sendShortcutHint }}</span>
                </button>
            </div>
        </template>
        <div v-else class="noConversation">
            <p v-if="!ready">请登录以使用本功能</p>
            <p v-else-if="instances.length === 0">当前无可用 AI 实例</p>
            <p v-else>
                请选择或新建一个对话开始聊天
                <template v-if="currentWikiItemId">
                    <div class="selectionHint">提示：选中词条正文后再打开对话，AI 可获知你的选中处</div>
                </template>
            </p>
            <button v-if="narrow && instances.length > 0" class="newChatBtn" @click="emit('create')">
                <img :src="newChatIcon" alt="新建对话" />
                <span>新对话</span>
            </button>
            <button v-else-if="instances.length === 0" class="guideBtn" @click="jumpToAiGuide">
                <span>查看 AI 功能指引</span>
            </button>
        </div>
    </div>
</template>

<style lang="scss" scoped>
.aiChatMessageArea {
    display: flex;
    flex-direction: column;
    height: 100%;
}
.chatHeader {
    padding: 8px 0px 8px 12px;
    border-bottom: 1px solid #eee;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    .titleOuter{
        display: flex;
        flex-direction: column;
        align-items: flex-start;
        gap: 2px;
        min-width: 0px;
        flex-grow: 0;
    }
    .title {
        font-weight: bold;
        cursor: pointer;
        min-width: 0;
        width: 100%;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        &:hover {
            text-decoration: underline;
        }
    }
    .loadingIndicator {
        color: #999;
        font-size: 12px;
    }
}
.messages {
    flex: 1;
    overflow-y: auto;
    padding: 8px;
}
.instanceInfoBar {
    font-size: 12px;
    color: #999;
    white-space: normal;
    line-break: normal;
}
.noConversation {
    flex: 1;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 12px;
    color: #999;
    p {
        text-align: center;
        margin: 0;
    }
    .newChatBtn {
        display: flex;
        align-items: center;
        gap: 6px;
        background: none;
        border: none;
        padding: 8px 16px;
        cursor: pointer;
        border-radius: 6px;
        background-color: #f0f0f0;
        img {
            width: 28px;
            height: 28px;
            display: block;
        }
        span {
            font-size: 15px;
            color: #333;
            line-height: 1em;
        }
        &:hover, &:active {
            filter: brightness(0.9);
        }
    }
    .guideBtn {
        padding: 8px 16px;
        cursor: pointer;
        border: none;
        border-radius: 6px;
        background-color: #e3f2fd;
        span {
            font-size: 15px;
            color: cornflowerblue;
            line-height: 1em;
        }
        &:hover, &:active {
            filter: brightness(0.95);
        }
    }
    .selectionHint{
        font-size: 10px;
        margin-top: 6px;
    }
}
.msg {
    padding: 8px;
    margin: 4px 0;
    border-radius: 4px;
    .msgLabel {
        font-size: 14px;
        color: #666;
        margin-bottom: 4px;
    }
    .msgContent {
        white-space: pre-wrap;
        word-break: break-word;
        &.md {
            font-size: 15px;
            line-height: 1.6em;
            white-space: normal;
            :deep(p) {
                margin: 4px 0;
                &:first-child { margin-top: 0; }
                &:last-child { margin-bottom: 0; }
            }
            :deep(ul), :deep(ol) {
                margin: 4px 0;
                padding-left: 20px;
            }
            :deep(h1), :deep(h2), :deep(h3), :deep(h4) {
                margin: 8px 0 4px 0;
                font-size: 16px;
                font-weight: bold;
                color: black
            }
            :deep(h1) {
                font-size: 20px;
                padding-bottom: 0px;
                border-bottom: none;
            }
            :deep(h2) {
                font-size: 18px;
            }
            :deep(code) {
                background: rgba(0, 0, 0, 0.06);
                padding: 1px 4px;
                border-radius: 3px;
                font-size: 13px;
            }
            :deep(pre) {
                background: rgba(0, 0, 0, 0.06);
                padding: 8px;
                border-radius: 4px;
                overflow-x: auto;
                code {
                    background: none;
                    padding: 0;
                }
            }
            :deep(table) {
                border-collapse: separate;
                th, td {
                    padding: 4px 8px;
                    font-size: 15px;
                }
                th {
                    background-color: #ccc;
                    color: black;
                    font-weight: bold;
                }
            }
            :deep(blockquote) {
                margin: 4px 0;
                padding-left: 8px;
                border-left: 3px solid #ccc;
                color: #666;
            }
            :deep(a) {
                color: cornflowerblue;
            }
        }
    }
}
.msg.user {
    background: #e3f2fd;
    margin-left: auto;
    width: fit-content;
    max-width: 80%;
}
.msg.assistant {
    margin-right: 20%;
}
.msg.failed {
    background: #ffebee;
    .msgLabel {
        color: #c62828;
    }
    .msgContent {
        color: #c62828;
    }
}
.msg.tool {
    background: #fff3e0;
    margin-right: 20%;
    font-size: 12px;
}
.msg.system {
    background: #e8f5e9;
    margin-right: 20%;
    font-size: 12px;
}
.wikiBindingBar {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 4px 8px;
    border-top: 1px solid #eee;
    font-size: 12px;
    color: #666;
    .boundTitle {
        flex: 1;
        min-width: 0;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .boundTitleWrong {
        color: palevioletred;
    }
    .bindingBtn {
        flex-shrink: 0;
        padding: 2px 8px;
        font-size: 12px;
        border: 1px solid cornflowerblue;
        border-radius: 4px;
        background: none;
        color: cornflowerblue;
        cursor: pointer;
        &:hover, &:active {
            background-color: #e3f2fd;
        }
    }
}
.selectionBar {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 4px 8px;
    border-top: 1px solid #eee;
    font-size: 12px;
    color: #666;
    .selectionLabel {
        flex-shrink: 0;
    }
    .selectionText {
        flex: 1;
        min-width: 0;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .clearSelectionBtn {
        flex-shrink: 0;
        padding: 0px 6px;
        font-size: 12px;
        border: none;
        border-radius: 4px;
        background: none;
        color: #999;
        cursor: pointer;
        &:hover, &:active {
            background-color: #eee;
            color: #666;
        }
    }
}
.inputArea {
    display: flex;
    gap: 8px;
    padding: 8px;
    border-top: 1px solid #eee;
    textarea {
        flex: 1;
        resize: none;
        height: 60px;
        padding: 8px;
        border: none;
        background-color: #f5f5f5;
        border-radius: 6px;
    }
    button {
        margin: 0px;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        gap: 4px;
        .sendHint {
            font-size: 10px;
            opacity: 0.75;
            line-height: 1em;
        }
        &.sendDisabled {
            background-color: #999;
            cursor: not-allowed;
            &:hover {
                background-color: #999;
            }
        }
    }
}
.aiChatMessageArea.narrow {
    .msg.user {
        max-width: 92%;
    }
    .msg.assistant, .msg.tool, .msg.system {
        margin-right: 0px;
        padding-left: 0px;
        padding-right: 0px;
    }
}
</style>
