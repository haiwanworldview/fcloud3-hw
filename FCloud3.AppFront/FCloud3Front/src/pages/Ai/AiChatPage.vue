<script setup lang="ts">
import { computed } from 'vue';
import { useRouter } from 'vue-router';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import AiChatPanel from '@/components/Ai/AiChatPanel.vue';
import type { AiConversation } from '@/models/ai/aiConversation';

const props = defineProps<{
    aiInstanceConfigId?: string;
    conversationId?: string;
}>();

const router = useRouter();
const idenStore = useIdentityInfoStore();

// 确认已登录（身份信息读缓存/接口）后子组件才开始发请求，避免未登录时一堆 401 弹「请登录」
const ready = computed(() => idenStore.isLoginValid);

const fromProp = computed(() => {
    return props.aiInstanceConfigId ? parseInt(props.aiInstanceConfigId, 10) : undefined;
});
const convIdFromProp = computed(() => {
    return props.conversationId ? parseInt(props.conversationId, 10) : undefined;
});

// 对话 id 写入路由，刷新/前进后退后仍能回到同一对话
function onSelectConversation(conv: AiConversation) {
    router.push({
        name: 'aiChat',
        params: {
            aiInstanceConfigId: conv.AiInstanceConfigId.toString(),
            conversationId: conv.Id.toString()
        }
    });
}

// 路由中的对话 id 找不到对应对话（如对话被删除）：去掉路由中的对话 id
function onRestoreFailed() {
    router.replace({ name: 'aiChat', params: { aiInstanceConfigId: props.aiInstanceConfigId } });
}
</script>

<template>
    <div class="aiChatPage">
        <AiChatPanel
            :aiInstanceConfigId="fromProp"
            :conversationId="convIdFromProp"
            :ready="ready"
            @select="onSelectConversation"
            @restore-failed="onRestoreFailed"
        />
    </div>
</template>

<style lang="scss" scoped>
@use '@/styles/globalValues';

.aiChatPage {
    height: calc(100vh - globalValues.$topbar-height - 17px);
    padding: 8px;
    display: flex;
}
</style>
