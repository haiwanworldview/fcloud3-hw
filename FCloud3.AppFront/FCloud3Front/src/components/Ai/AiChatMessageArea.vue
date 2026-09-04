<script setup lang="ts">
import { ref, watch, nextTick, computed, onMounted } from 'vue';
import { injectApi, injectPop } from '@/provides';
import { useAiChatDraftStore } from '@/utils/globalStores/aiChatDraft';
import { marked } from 'marked';
import DOMPurify from 'dompurify';
import type { AiMessage, AiChatChunk } from '@/models/ai/aiConversation';
import { AiMessageRole, AiMessageStatus } from '@/models/ai/aiConversation';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import AiChatTypingDots from '@/components/Ai/AiChatTypingDots.vue';

marked.setOptions({ breaks: true });

const props = defineProps<{
    aiInstanceConfigId: number;
    conversationId?: number;
    currentWikiItemId?: number;
}>();

const emit = defineEmits<{
    (e: 'sent'): void;
    (e: 'renamed'): void;
}>();

const api = injectApi();
const pop = injectPop();
const draftStore = useAiChatDraftStore();

const messages = ref<AiMessage[]>([]);
const prompt = ref('');
const loading = ref(false);
const streaming = ref(false);
const title = ref('对话');
const messagesEndRef = ref<HTMLDivElement>();
const messagesContainerRef = ref<HTMLDivElement>();

const instances = ref<AiInstanceConfigSummary[]>([]);
onMounted(async () => {
    const list = await api.ai.instanceConfig.getMyAvailableInstances();
    instances.value = list || [];
});

// 当前实例名称，作为 AI 消息的发送者显示
const instanceName = computed(() => {
    const inst = instances.value.find(x => x.Id === props.aiInstanceConfigId);
    if (inst) {
        return inst.InstanceName || inst.GroupName || '未命名实例';
    }
    return 'AI';
});

watch(() => props.conversationId, async (id, oldId) => {
    // 切换前先保存旧对话的草稿，再填入新对话已保存的草稿（没有则置空）
    if (oldId) {
        draftStore.setDraft(oldId, prompt.value);
    }
    prompt.value = id ? draftStore.getDraft(id) : '';
    if (id) {
        await loadMessages(id);
    } else {
        messages.value = [];
        title.value = '新对话';
    }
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
    return el.scrollHeight - el.scrollTop - el.clientHeight <= 10;
}

function scrollToBottom() {
    nextTick(() => {
        messagesEndRef.value?.scrollIntoView({ behavior: 'smooth' });
    });
}

async function loadMessages(conversationId: number) {
    loading.value = true;
    const list = await api.ai.chat.getMessages(conversationId);
    messages.value = list || [];
    loading.value = false;
    // 加载历史对话时始终滚到最底部
    scrollToBottom();
}

async function send() {
    if (!prompt.value.trim()) return;
    if (!props.conversationId) {
        pop.value.show('请先创建或选择一个对话', 'warning');
        return;
    }
    const userPrompt = prompt.value;
    prompt.value = '';
    appendUserMessage(userPrompt);
    loading.value = true;
    streaming.value = true;
    try {
        await fetchStreamSuggestions(userPrompt);
    } catch (e) {
        pop.value.show('AI 请求失败', 'failed');
        if (e instanceof Error) {
            markAssistantFailed(e.message);
        }
        console.error(e);
    } finally {
        loading.value = false;
        streaming.value = false;
        emit('sent');
    }
}

async function fetchStreamSuggestions(userPrompt: string) {
    const url = new URL(`${import.meta.env.VITE_ApiUrlBase}/api/AiChat/GetSuggestions`, window.location.origin);
    url.searchParams.set('aiInstanceConfigId', props.aiInstanceConfigId.toString());
    url.searchParams.set('prompt', userPrompt);
    if (props.conversationId) {
        url.searchParams.set('conversationId', props.conversationId.toString());
    }
    if (props.currentWikiItemId) {
        url.searchParams.set('currentWikiItemId', props.currentWikiItemId.toString());
    }

    const token = localStorage.getItem('fcloudAuthToken');
    const response = await fetch(url.toString(), {
        headers: {
            'Authorization': `Bearer ${token ?? ''}`
        }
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
            consumeChunk(JSON.parse(line) as AiChatChunk);
        }
    }

    if (buffer.trim()) {
        consumeChunk(JSON.parse(buffer) as AiChatChunk);
    }
}

function consumeChunk(chunk: AiChatChunk) {
    if (chunk.Error) {
        markAssistantFailed(chunk.Error);
        return;
    }
    appendAssistantMessage(chunk.Text);
}

function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'Enter' && !e.shiftKey) {
        e.preventDefault();
        send();
    }
}

async function rename() {
    if (!props.conversationId) return;
    const newTitle = window.prompt('请输入新标题:', title.value);
    if (newTitle && newTitle !== title.value) {
        const ok = await api.ai.chat.renameConversation(props.conversationId, newTitle);
        if (ok) {
            title.value = newTitle;
            emit('renamed');
        }
    }
}

function roleClass(role: AiMessageRole): string {
    switch (role) {
        case AiMessageRole.User: return 'user';
        case AiMessageRole.Assistant: return 'assistant';
        case AiMessageRole.Tool: return 'tool';
        default: return 'system';
    }
}

function roleLabel(role: AiMessageRole): string {
    switch (role) {
        case AiMessageRole.User: return '我';
        case AiMessageRole.Assistant: return instanceName.value;
        case AiMessageRole.Tool: return '工具';
        default: return '系统';
    }
}

function renderMarkdown(content: string | null): string {
    if (!content) return '';
    const html = marked.parse(content) as string;
    return DOMPurify.sanitize(html);
}

function isFailed(m: AiMessage): boolean {
    return m.Status === AiMessageStatus.Failed;
}

function displayContent(m: AiMessage): string {
    const content = m.Content ?? '';
    if (isFailed(m) && m.ErrorMessage) {
        const errorText = `请求失败：${m.ErrorMessage}`;
        return content ? `${content}\n\n${errorText}` : errorText;
    }
    return content;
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
        ErrorMessage: null
    });
}

function appendAssistantMessage(content: string) {
    const last = messages.value[messages.value.length - 1];
    if (last && last.Role === AiMessageRole.Assistant && !isFailed(last)) {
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
            ErrorMessage: null
        });
    }
}

function markAssistantFailed(errorMessage: string) {
    const last = messages.value[messages.value.length - 1];
    if (last && last.Role === AiMessageRole.Assistant && !isFailed(last)) {
        last.Status = AiMessageStatus.Failed;
        last.ErrorMessage = errorMessage;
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
        ErrorMessage: errorMessage
    });
}
</script>

<template>
    <div class="aiChatMessageArea">
        <div class="chatHeader">
            <slot name="header-left"></slot>
            <span class="title" @click="rename">{{ title }}</span>
            <span v-if="loading" class="loadingIndicator">正在输出...</span>
        </div>
        <template v-if="conversationId">
            <div class="messages" ref="messagesContainerRef">
                <div v-for="(m, idx) in messages" :key="m.Order" :class="['msg', roleClass(m.Role), { failed: isFailed(m) }]">
                    <div class="msgLabel">{{ roleLabel(m.Role) }}</div>
                    <div v-if="m.Role === AiMessageRole.Assistant" class="msgContent md">
                        <div v-html="renderMarkdown(displayContent(m))"></div>
                        <AiChatTypingDots v-if="streaming && idx === messages.length - 1" />
                    </div>
                    <div v-else class="msgContent">{{ m.Content }}</div>
                </div>
                <div ref="messagesEndRef"></div>
            </div>
            <div class="inputArea">
                <textarea
                    v-model="prompt"
                    placeholder="向 AI 询问创作建议..."
                    @keydown="handleKeydown"
                    :disabled="loading"
                />
                <button class="ok" @click="send" :disabled="loading || !prompt.trim()">发送</button>
            </div>
        </template>
        <div v-else class="noConversation">
            <p>请选择或新建一个对话开始聊天</p>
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
    padding: 8px 12px;
    border-bottom: 1px solid #eee;
    display: flex;
    align-items: center;
    gap: 8px;
    .title {
        font-weight: bold;
        cursor: pointer;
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
.noConversation {
    flex: 1;
    display: flex;
    align-items: center;
    justify-content: center;
    color: #999;
    p {
        text-align: center;
    }
}
.msg {
    padding: 8px;
    margin: 4px 0;
    border-radius: 4px;
    .msgLabel {
        font-size: 12px;
        color: #666;
        margin-bottom: 4px;
    }
    .msgContent {
        white-space: pre-wrap;
        word-break: break-word;
        &.md {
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
                font-size: 15px;
            }
            :deep(code) {
                background: rgba(0, 0, 0, 0.06);
                padding: 1px 4px;
                border-radius: 3px;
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
                border-collapse: collapse;
                th, td {
                    border: 1px solid #ddd;
                    padding: 4px 8px;
                }
            }
            :deep(blockquote) {
                margin: 4px 0;
                padding-left: 8px;
                border-left: 3px solid #ccc;
                color: #666;
            }
            :deep(a) {
                color: #1976d2;
            }
        }
    }
}
.msg.user {
    background: #e3f2fd;
    margin-left: 20%;
}
.msg.assistant {
    background: #f5f5f5;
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
    }
}
@media (max-width: 800px) {
    .msg.user {
        margin-left: 8%;
    }
    .msg.assistant, .msg.tool, .msg.system {
        margin-right: 8%;
    }
}
</style>
