<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted, useTemplateRef } from 'vue';
import { injectApi } from '@/provides';
import { useAiSelectedInstanceStore } from '@/utils/globalStores/aiSelectedInstance';
import type { AiConversation } from '@/models/ai/aiConversation';
import AiChatConversationList from '@/components/Ai/AiChatConversationList.vue';
import AiChatMessageArea from '@/components/Ai/AiChatMessageArea.vue';
import AiInstanceSelector from '@/components/Ai/AiInstanceSelector.vue';
import SideBar from '@/components/SideBar.vue';
import menuIcon from '@/assets/menu.svg';

// AI 聊天面板：不依赖路由，可嵌入页面主区域或任意侧边栏（窄宽度自动切换为折叠式对话列表）
const props = defineProps<{
    aiInstanceConfigId?: number;
    conversationId?: number;
    /** 身份信息就绪后子组件才开始发请求，避免未登录时一堆 401 弹「请登录」 */
    ready: boolean;
    /** 当前上下文词条 Id：新建对话时持久绑定到对话；词条上下文仅依据对话已绑定的值，
     *  发送消息时另附带的选区上下文来自页面选区，仅随当次请求发送，不入库 */
    currentWikiItemId?: number;
    /** 词条正文选区文本（词条页传入）：发送时随当次请求附带，不入库；✕ 清空时发出 clearSelection */
    selectedText?: string;
    /** 选区覆盖的段落序号（1 开始，与 get_wiki_para_list / get_wiki_paras 一致）：随选区一并发送 */
    selectedParaIndexes?: number[];
}>();

const emit = defineEmits<{
    /** 用户选择或新建了对话（页面可据此写路由；纯侧边栏场景可直接忽略） */
    (e: 'select', conv: AiConversation): void;
    /** 外部指定的 conversationId 找不到对应对话，页面可据此修正路由 */
    (e: 'restoreFailed'): void;
    /** 用户清空了词条选区（页面应清空对应的选区 ref） */
    (e: 'clearSelection'): void;
}>();

const api = injectApi();
const store = useAiSelectedInstanceStore();

const currentConversation = ref<AiConversation | undefined>();
const convListRef = useTemplateRef('convListRef');
const sidebarRef = useTemplateRef('sidebarRef');

// 当前生效实例：优先取当前选中对话所属实例，其次是外部指定值，最后是全局选择
const effectiveInstanceId = computed(() => {
    return currentConversation.value?.AiInstanceConfigId ?? props.aiInstanceConfigId ?? store.selectedInstanceId ?? 0;
});

// 外部指定值变化时同步面板状态：
// - 带 conversationId：恢复该对话（刷新/直接打开链接/前进后退）
// - 不带：视为跳入指定实例的聊天，清空当前对话，并同步全局选中实例使顶栏跟随
watch([() => props.aiInstanceConfigId, () => props.conversationId], ([instId, convId]) => {
    if (convId) {
        if (currentConversation.value?.Id !== convId) {
            restoreConversation(convId);
        }
        return;
    }
    currentConversation.value = undefined;
    if (instId && store.selectedInstanceId !== instId) {
        store.setSelectedInstanceId(instId);
    }
}, { immediate: true });

// 词条上下文变动时：回到“未打开任何对话”的状态，避免拿着绑定旧词条的对话去聊新词条
watch(() => props.currentWikiItemId, () => {
    currentConversation.value = undefined;
});

// 按外部指定的 conversationId 从接口找回对话（含已归档），找不到则通知外层去掉该 id
async function restoreConversation(id: number) {
    if (!props.ready) {
        await new Promise<void>(resolve => {
            const stop = watch(() => props.ready, (r) => {
                if (r) {
                    stop();
                    resolve();
                }
            });
        });
    }
    const list = await api.ai.chat.getConversations(0, true);
    const conv = list?.find(c => c.Id === id);
    if (conv) {
        currentConversation.value = conv;
        if (store.selectedInstanceId !== conv.AiInstanceConfigId) {
            store.setSelectedInstanceId(conv.AiInstanceConfigId);
        }
    } else {
        emit('restoreFailed');
    }
}

// 窄宽判断基于面板自身宽度（而非窗口宽度），使本组件既可铺满页面主区域、也可塞进侧边栏
const narrow = ref(true);
const panelOuterRef = useTemplateRef('panelOuterRef');
let resizeObserver: ResizeObserver | undefined;
onMounted(() => {
    const el = panelOuterRef.value;
    if (!el) return;
    const update = () => {
        narrow.value = el.clientWidth <= 560;
    };
    update();
    resizeObserver = new ResizeObserver(update);
    resizeObserver.observe(el);
});
onUnmounted(() => {
    resizeObserver?.disconnect();
});

function activateConversation(conv: AiConversation) {
    currentConversation.value = conv;
    // 同步全局选中实例，让顶部实例栏和后续新建对话默认到该实例
    if (store.selectedInstanceId !== conv.AiInstanceConfigId) {
        store.setSelectedInstanceId(conv.AiInstanceConfigId);
    }
    sidebarRef.value?.fold();
    emit('select', conv);
}

function onCreateClick() {
    convListRef.value?.openCreateDialog();
}

// 生成流开始（started）与发送完成（sent）时：刷新列表并从结果中同步当前对话的标题
//（用户消息落库时后端立即生成标题，started 使其立刻显示，无需等待流结束）
async function onSent() {
    const list = await convListRef.value?.loadConversations();
    const cur = currentConversation.value;
    const updated = list?.find(c => c.Id === cur?.Id);
    if (cur && updated) {
        cur.Title = updated.Title;
        cur.MessageCount = updated.MessageCount;
    }
}

function onRenamed(title: string) {
    if (currentConversation.value) {
        currentConversation.value.Title = title;
    }
    convListRef.value?.loadConversations();
}

// 消息区切换/解除绑定后回写当前对话对象，使绑定栏与后续生成使用新值
function onWikiBindingChanged(wikiItemId: number) {
    if (currentConversation.value) {
        currentConversation.value.CurrentWikiItemId = wikiItemId;
    }
    convListRef.value?.loadConversations();
}
</script>

<template>
    <div class="aiChatPanel" ref="panelOuterRef">
        <div v-if="!narrow" class="sideColumn">
            <div class="instanceBar">
                <AiInstanceSelector fixed :modelName="currentConversation?.ModelName" :ready="ready" @create="onCreateClick" />
            </div>
            <div class="convListWrap">
                <AiChatConversationList
                    ref="convListRef"
                    :aiInstanceConfigId="effectiveInstanceId"
                    :currentConversationId="currentConversation?.Id"
                    :current-wiki-item-id="currentWikiItemId"
                    :ready="ready"
                    @select="activateConversation"
                    @create="activateConversation"
                />
            </div>
        </div>
        <SideBar v-else ref="sidebarRef" shrinkWay="v-show">
            <div class="sidebarContent">
                <div class="instanceBar">
                    <AiInstanceSelector fixed :modelName="currentConversation?.ModelName" :ready="ready" @create="onCreateClick" />
                </div>
                <div class="convListWrap">
                    <AiChatConversationList
                        ref="convListRef"
                        :aiInstanceConfigId="effectiveInstanceId"
                        :currentConversationId="currentConversation?.Id"
                        :current-wiki-item-id="currentWikiItemId"
                        :ready="ready"
                        @select="activateConversation"
                        @create="activateConversation"
                    />
                </div>
            </div>
        </SideBar>
        <div class="chatMain">
            <AiChatMessageArea
                :aiInstanceConfigId="effectiveInstanceId"
                :conversationId="currentConversation?.Id"
                :conversationTitle="currentConversation?.Title ?? undefined"
                :conversation-model-name="currentConversation?.ModelName"
                :bound-wiki-item-id="currentConversation?.CurrentWikiItemId"
                :ready="ready"
                :narrow="narrow"
                :current-wiki-item-id="currentWikiItemId"
                :selected-text="selectedText"
                :selected-para-indexes="selectedParaIndexes"
                @sent="onSent"
                @started="onSent"
                @renamed="onRenamed"
                @wiki-binding-changed="onWikiBindingChanged"
                @clear-selection="emit('clearSelection')"
                @create="onCreateClick"
            >
                <template v-if="narrow" #header-left>
                    <div class="conversationEntry" @click="sidebarRef?.extend()">
                        <img :src="menuIcon"/>
                    </div>
                </template>
            </AiChatMessageArea>
        </div>
    </div>
</template>

<style lang="scss" scoped>
.aiChatPanel {
    height: 100%;
    width: 100%;
    display: flex;
}
.sideColumn {
    width: 260px;
    border-right: 1px solid #ddd;
    flex-shrink: 0;
    display: flex;
    flex-direction: column;
}
.sidebarContent {
    display: flex;
    flex-direction: column;
    height: 100%;
}
.convListWrap {
    flex: 1;
    min-height: 0;
}
.instanceBar {
    flex-shrink: 0;
}
.chatMain {
    flex: 1;
    display: flex;
    flex-direction: column;
    min-width: 0;
    .conversationEntry{
        width: 30px;
        height: 30px;
        display: flex;
        justify-content: center;
        align-items: center;
        cursor: pointer;
        flex-shrink: 0;
        &:hover{
            background-color: #eee;
            border-radius: 6px;
        }
        img{
            width: 100%;
            height: 100%;
        }
    }
}
</style>
