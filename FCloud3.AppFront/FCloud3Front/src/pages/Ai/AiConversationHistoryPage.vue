<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { injectApi, injectPop } from '@/provides';
import Loading from '@/components/Loading.vue';
import { AiMessageRole, AiMessageStatus, type AiMessage } from '@/models/ai/aiConversation';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';

const props = defineProps<{
    conversationId: string
}>();

const api = injectApi();
const pop = injectPop();
const route = useRoute();

const loadComplete = ref(false);
const loadFailed = ref(false);
const messages = ref<AiMessage[]>([]);
const instanceInfo = ref<{ InstanceId: number, InstanceName: string | null }>();

function roleLabel(role: AiMessageRole) {
    switch (role) {
        case AiMessageRole.System: return '系统';
        case AiMessageRole.User: return '用户';
        case AiMessageRole.Assistant: return 'AI';
        case AiMessageRole.Tool: return '工具';
        default: return '未知';
    }
}

function formatTime(iso: string) {
    const d = new Date(iso);
    if (isNaN(d.getTime())) return iso;
    const pad = (n: number) => n.toString().padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

onMounted(async () => {
    setTitleTo('对话历史');
    const cid = parseInt(props.conversationId, 10);
    const gidRaw = route.query.groupId;
    const gid = parseInt(typeof gidRaw === 'string' ? gidRaw : '', 10);
    if (!cid || !gid) {
        pop.value.show('参数无效', 'failed');
        loadFailed.value = true;
        return;
    }
    api.ai.usage.conversationInstanceInfo(gid, cid).then(info => {
        instanceInfo.value = info;
    });
    const res = await api.ai.usage.conversationMessages(gid, cid);
    if (res === undefined) {
        loadFailed.value = true;
        return;
    }
    messages.value = res;
    loadComplete.value = true;
});
onUnmounted(() => {
    recoverTitle();
});
</script>

<template>
    <div v-if="loadComplete" class="aiConversationHistoryPage">
        <h1>对话历史 #{{ conversationId }}</h1>
        <div v-if="instanceInfo" class="instanceInfo">
            实例：{{ instanceInfo.InstanceName ? ' ' + instanceInfo.InstanceName : '' }}（ID：{{ instanceInfo.InstanceId }}）
        </div>
        <div v-for="m in messages" :key="m.Id" class="msg" :class="'role' + m.Role">
            <div class="msgHead">
                <span class="role">{{ roleLabel(m.Role) }}</span>
                <span class="time">{{ formatTime(m.Created) }}</span>
                <span v-if="m.ModelName && m.Role == AiMessageRole.Assistant" class="model">{{ m.ModelName }}</span>
                <span v-if="m.Status === AiMessageStatus.Failed" class="failed">失败</span>
            </div>
            <div v-if="m.Content" class="content">{{ m.Content }}</div>
            <div v-if="m.ErrorMessage" class="errmsg">{{ m.ErrorMessage }}</div>
        </div>
        <div v-if="messages.length === 0" class="empty">该对话暂无已持久化的消息</div>
    </div>
    <div v-else-if="loadFailed" class="aiConversationHistoryPage">
        <h1>对话历史</h1>
        <div class="empty">加载失败</div>
    </div>
    <Loading v-else></Loading>
</template>

<style lang="scss" scoped>
.aiConversationHistoryPage {
    max-width: 800px;
    margin: auto;
}
.instanceInfo {
    color: #666;
    font-size: 14px;
    margin-bottom: 12px;
}
.msg {
    border: 1px solid #ddd;
    border-radius: 6px;
    padding: 8px 12px;
    margin-bottom: 10px;
    .msgHead {
        display: flex;
        align-items: center;
        gap: 10px;
        margin-bottom: 4px;
        .role {
            font-weight: bold;
        }
        .time {
            color: #999;
            font-size: 13px;
        }
        .model {
            color: #999;
            font-size: 13px;
        }
        .failed {
            color: #c33;
            font-size: 13px;
        }
    }
    .content {
        white-space: pre-wrap;
        word-break: break-word;
    }
    .errmsg {
        color: #c33;
        font-size: 13px;
        margin-top: 4px;
    }
}
.role1 {
    background-color: #f7f9ff;
}
.role2 {
    background-color: #f6fff6;
}
.empty {
    text-align: center;
    color: #999;
    padding: 20px;
}
</style>
