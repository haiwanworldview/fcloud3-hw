<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted, useTemplateRef } from 'vue';
import { useAiSelectedInstanceStore } from '@/utils/globalStores/aiSelectedInstance';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import type { AiConversation } from '@/models/ai/aiConversation';
import AiChatConversationList from '@/components/Ai/AiChatConversationList.vue';
import AiChatMessageArea from '@/components/Ai/AiChatMessageArea.vue';
import AiInstanceSelector from '@/components/Ai/AiInstanceSelector.vue';
import SideBar from '@/components/SideBar.vue';
import menuIcon from '@/assets/menu.svg';

const props = defineProps<{
    aiInstanceConfigId?: string;
}>();

const store = useAiSelectedInstanceStore();
const idenStore = useIdentityInfoStore();

// 确认已登录（身份信息读缓存/接口）后子组件才开始发请求，避免未登录时一堆 401 弹「请登录」
const ready = computed(() => idenStore.isLoginValid);

const currentConversation = ref<AiConversation | undefined>();
const convListRef = useTemplateRef('convListRef');
const sidebarRef = useTemplateRef('sidebarRef');

const fromProp = computed(() => {
    return props.aiInstanceConfigId ? parseInt(props.aiInstanceConfigId, 10) : undefined;
});

// 当前生效实例：优先取当前选中对话所属实例，其次是路由参数，最后是全局选择
const effectiveInstanceId = computed(() => {
    return currentConversation.value?.AiInstanceConfigId ?? fromProp.value ?? store.selectedInstanceId ?? 0;
});

// 路由参数变化（从别处跳入指定实例的聊天页）时清空当前对话，并同步全局选中实例使顶栏跟随
watch(fromProp, (id) => {
    currentConversation.value = undefined;
    if (id && store.selectedInstanceId !== id) {
        store.setSelectedInstanceId(id);
    }
}, { immediate: true });

const windowWidth = ref<number>(600);
function getWidth() {
    windowWidth.value = window.innerWidth;
}
const wide = computed(() => windowWidth.value > 800);
onMounted(() => {
    getWidth();
    window.addEventListener('resize', getWidth);
});
onUnmounted(() => {
    window.removeEventListener('resize', getWidth);
});

function activateConversation(conv: AiConversation) {
    currentConversation.value = conv;
    // 同步全局选中实例，让顶部实例栏和后续新建对话默认到该实例
    if (store.selectedInstanceId !== conv.AiInstanceConfigId) {
        store.setSelectedInstanceId(conv.AiInstanceConfigId);
    }
    sidebarRef.value?.fold();
}

function onSelectConversation(conv: AiConversation) {
    activateConversation(conv);
}

function onCreateConversation(conv: AiConversation) {
    activateConversation(conv);
}

function onCreateClick() {
    convListRef.value?.openCreateDialog();
}

function refreshConversations() {
    convListRef.value?.loadConversations();
}

// 发送完成后：刷新列表并从结果中同步当前对话的标题（首次发送后后端自动生成标题）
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
    refreshConversations();
}
</script>

<template>
    <div class="aiChatPage">
        <div v-if="wide" class="sideColumn">
            <div class="instanceBar">
                <AiInstanceSelector fixed :modelName="currentConversation?.ModelName" :ready="ready" @create="onCreateClick" />
            </div>
            <div class="convListWrap">
                <AiChatConversationList
                    ref="convListRef"
                    :aiInstanceConfigId="effectiveInstanceId"
                    :currentConversationId="currentConversation?.Id"
                    :ready="ready"
                    @select="onSelectConversation"
                    @create="onCreateConversation"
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
                        :ready="ready"
                        @select="onSelectConversation"
                        @create="onCreateConversation"
                    />
                </div>
            </div>
        </SideBar>
        <div class="chatMain">
            <AiChatMessageArea
                :aiInstanceConfigId="effectiveInstanceId"
                :conversationId="currentConversation?.Id"
                :conversationTitle="currentConversation?.Title ?? undefined"
                :ready="ready"
                @sent="onSent"
                @renamed="onRenamed"
                @create="onCreateClick"
            >
                <template v-if="!wide" #header-left>
                    <div class="conversationEntry" @click="sidebarRef?.extend()">
                        <img :src="menuIcon"/>
                    </div>
                </template>
            </AiChatMessageArea>
        </div>
    </div>
</template>

<style lang="scss" scoped>
@use '@/styles/globalValues';

.aiChatPage {
    height: calc(100vh - globalValues.$topbar-height - 17px);
    padding: 8px;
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
