<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue';
import { RouterLink } from 'vue-router';
import { injectApi } from '@/provides';
import Loading from '@/components/Loading.vue';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';
import { useAiRoutesJump } from './routes/routesJump';

const props = defineProps<{
    groupId?: string
}>();

const api = injectApi();
const { jumpToAiInstanceCreate, jumpToAiUsage, jumpToAiGuide, jumpToAiUsageRoute, jumpToAiInstanceEditRoute } = useAiRoutesJump();
const loadComplete = ref(false);
const instances = ref<AiInstanceConfigSummary[]>([]);

async function load() {
    const groupId = parseInt(props.groupId ?? '', 10);
    if (!groupId) {
        instances.value = await api.ai.instanceConfig.getListOfAll();
    } else {
        instances.value = await api.ai.instanceConfig.getList(groupId);
    }
    loadComplete.value = true;
}

function truncate(text: string | null, maxLen: number) {
    if (!text) return '-';
    return text.length > maxLen ? text.slice(0, maxLen) + '...' : text;
}

onMounted(() => {
    setTitleTo('AI 实例管理');
    load();
});
onUnmounted(() => {
    recoverTitle();
});
</script>

<template>
    <div v-if="loadComplete" class="aiInstanceListPage">
        <h1>AI 实例管理</h1>
        <div v-if="!groupId" class="groupClickableNote">
            提示：点击组名可以查看该组用量和记录
        </div>
        <div v-if="groupId" class="toolbar">
            <button @click="jumpToAiInstanceCreate(parseInt(groupId))">+ 新增实例</button>
            <button @click="jumpToAiUsage(parseInt(groupId))">用量统计</button>
            <button @click="jumpToAiGuide()">使用指引</button>
        </div>
        <table><tbody>
            <tr>
                <th style="min-width: 30px;">ID</th>
                <th v-if="!groupId">所属组</th>
                <th>实例名称</th>
                <th>默认模型名</th>
                <th>系统提示词</th>
                <th style="min-width: 36px;">启用</th>
                <th>操作</th>
            </tr>
            <tr v-for="item in instances" :key="item.Id">
                <td>{{ item.Id }}</td>
                <td v-if="!groupId">
                    <RouterLink v-if="item.GroupName" class="lite" :to="jumpToAiUsageRoute(item.GroupId)">{{ item.GroupName }}</RouterLink>
                    <template v-else>-</template>
                </td>
                <td>{{ item.InstanceName || '-' }}</td>
                <td>{{ item.DefaultModelName || '-' }}</td>
                <td :title="item.SystemPrompt || ''">{{ truncate(item.SystemPrompt, 40) }}</td>
                <td>{{ item.Enabled ? '✅ ' : '-' }}</td>
                <td>
                    <div class="btns">
                        <RouterLink class="lite" :to="jumpToAiUsageRoute(item.GroupId, item.Id)">用量</RouterLink>
                        <RouterLink class="lite" :to="jumpToAiInstanceEditRoute(item.Id)">编辑</RouterLink>
                    </div>
                </td>
            </tr>
            <tr v-if="instances.length === 0">
                <td :colspan="groupId ? 6 : 7" class="empty">暂无 AI 实例</td>
            </tr>
        </tbody></table>
    </div>
    <Loading v-else></Loading>
</template>

<style lang="scss" scoped>
.aiInstanceListPage {
    max-width: 900px;
    margin: auto;
}
.toolbar {
    margin-bottom: 12px;
}
.groupClickableNote{
    margin-bottom: 10px;
    font-size: 14px;
    color: #999;
}
table {
    width: 100%;
    th{
        min-width: 82px;
    }
}
.empty {
    text-align: center;
    color: #999;
}
.btns{
    display: flex;
    justify-content: center;
    gap: 10px;
}
</style>
