<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted, useTemplateRef } from 'vue';
import { useAiSelectedInstanceStore } from '@/utils/globalStores/aiSelectedInstance';
import type { AiConversation } from '@/models/ai/aiConversation';
import AiChatConversationList from '@/components/Ai/AiChatConversationList.vue';
import AiChatMessageArea from '@/components/Ai/AiChatMessageArea.vue';
import AiInstanceSelector from '@/components/Ai/AiInstanceSelector.vue';
import SideBar from '@/components/SideBar.vue';

const props = defineProps<{
    aiInstanceConfigId?: string;
}>();

const store = useAiSelectedInstanceStore();

const currentConversationId = ref<number | undefined>();
const convListRef = useTemplateRef('convListRef');
const sidebarRef = useTemplateRef('sidebarRef');

const effectiveInstanceId = computed(() => {
    const fromProp = props.aiInstanceConfigId ? parseInt(props.aiInstanceConfigId, 10) : undefined;
    return fromProp ?? store.selectedInstanceId ?? 0;
});

const hasSelectedInstance = computed(() => effectiveInstanceId.value > 0);

watch(effectiveInstanceId, (id) => {
    if (id > 0) {
        currentConversationId.value = undefined;
    }
});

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

function onSelectConversation(id: number) {
    currentConversationId.value = id;
    sidebarRef.value?.fold();
}

function onCreateConversation(conv: AiConversation) {
    currentConversationId.value = conv.Id;
    sidebarRef.value?.fold();
}

function refreshConversations() {
    convListRef.value?.loadConversations();
}
</script>

<template>
    <div class="aiChatPage">
        <AiInstanceSelector
            v-if="!hasSelectedInstance"
            :showSwitchButton="false"
        />
        <template v-else>
            <div v-if="wide" class="sideColumn">
                <div class="instanceBar">
                    <AiInstanceSelector
                        :showSwitchButton="false"
                        @selected="currentConversationId = undefined"
                    />
                </div>
                <div class="convListWrap">
                    <AiChatConversationList
                        ref="convListRef"
                        :key="effectiveInstanceId"
                        :aiInstanceConfigId="effectiveInstanceId"
                        :currentConversationId="currentConversationId"
                        @select="onSelectConversation"
                        @create="onCreateConversation"
                    />
                </div>
            </div>
            <SideBar v-else ref="sidebarRef">
                <div class="sidebarContent">
                    <div class="instanceBar">
                        <AiInstanceSelector
                            :showSwitchButton="false"
                            @selected="currentConversationId = undefined"
                        />
                    </div>
                    <div class="convListWrap">
                        <AiChatConversationList
                            ref="convListRef"
                            :key="effectiveInstanceId"
                            :aiInstanceConfigId="effectiveInstanceId"
                            :currentConversationId="currentConversationId"
                            @select="onSelectConversation"
                            @create="onCreateConversation"
                        />
                    </div>
                </div>
            </SideBar>
            <div class="chatMain">
                <AiChatMessageArea
                    :aiInstanceConfigId="effectiveInstanceId"
                    :conversationId="currentConversationId"
                    @sent="refreshConversations"
                    @renamed="refreshConversations"
                >
                    <template v-if="!wide" #header-left>
                        <button class="minor" @click="sidebarRef?.extend()">☰ 对话</button>
                    </template>
                </AiChatMessageArea>
            </div>
        </template>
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
    border-bottom: 1px solid #eee;
    flex-shrink: 0;
}
.chatMain {
    flex: 1;
    display: flex;
    flex-direction: column;
    min-width: 0;
}
</style>
