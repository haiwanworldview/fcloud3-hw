<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch, computed } from 'vue';
import { useRouter } from 'vue-router';
import { injectApi, injectPop } from '@/provides';
import Loading from '@/components/Loading.vue';
import UsagePieChart from '@/components/Ai/UsageVisualize/UsagePieChart.vue';
import UsageTrendChart from '@/components/Ai/UsageVisualize/UsageTrendChart.vue';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import type { AiUsageRecordViewItem, ConfigUsageSummary } from '@/models/ai/aiUsage';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';
import { storeToRefs } from 'pinia';
import { useAiUsageVisualizationStore } from '@/utils/globalStores/aiUsageVisualization';
import { useAiRoutesJump } from './routes/routesJump';

const props = defineProps<{
    groupId?: string
    instanceId?: string
}>();

const api = injectApi();
const pop = injectPop();
const router = useRouter();
const { jumpToAiConversationHistoryRoute } = useAiRoutesJump();

type TimeRangeKey = 'today' | 'week' | 'month' | 'all';
const timeRanges: { key: TimeRangeKey, label: string, since: (() => Date) | null }[] = [
    { key: 'today', label: '今日', since: () => { const d = new Date(); d.setHours(0, 0, 0, 0); return d; } },
    { key: 'week', label: '近7天', since: () => new Date(Date.now() - 7 * 24 * 3600 * 1000) },
    { key: 'month', label: '近30天', since: () => new Date(Date.now() - 30 * 24 * 3600 * 1000) },
    { key: 'all', label: '全部', since: () => new Date(1970, 0, 1) }
];

const loadComplete = ref(false);
const instances = ref<AiInstanceConfigSummary[]>([]);
const ranking = ref<ConfigUsageSummary[]>([]);
const records = ref<AiUsageRecordViewItem[]>([]);
const timeRange = ref<TimeRangeKey>('today');
const instanceId = ref(0);
const groupIdNum = ref(0);
const instanceName = ref('');
const isInstanceView = computed(() => !!props.instanceId);
const page = ref(1);
const hasNextPage = ref(false);
const loadingRecords = ref(false);
const pageSize = 20;
const { vizType, showPie } = storeToRefs(useAiUsageVisualizationStore());
function togglePie() {
    showPie.value = !showPie.value;
}
const chartMode = computed(() => {
    const v = vizType.value;
    return v === 'none' ? null : v;
});

function currentSince(): Date {
    const range = timeRanges.find(x => x.key === timeRange.value);
    return range?.since?.() ?? new Date(1970, 0, 1);
}

async function loadRanking() {
    if (isInstanceView.value) return;
    ranking.value = await api.ai.usage.groupRanking(groupIdNum.value, currentSince());
}

async function loadRecords() {
    if (loadingRecords.value) return;
    loadingRecords.value = true;
    const batch = await api.ai.usage.groupRecords(groupIdNum.value, instanceId.value, (page.value - 1) * pageSize);
    records.value = batch;
    hasNextPage.value = batch.length === pageSize;
    loadingRecords.value = false;
}

async function reloadAll() {
    loadComplete.value = false;
    await Promise.all([loadRanking(), loadRecords()]);
    loadComplete.value = true;
}

function prevPage() {
    if (page.value > 1) page.value--;
}
function nextPage() {
    if (hasNextPage.value) page.value++;
}

function formatTime(iso: string) {
    const d = new Date(iso);
    if (isNaN(d.getTime())) return iso;
    const pad = (n: number) => n.toString().padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function formatTokens(n: number) {
    return n.toLocaleString();
}

function truncate(text: string | null, maxLen: number) {
    if (!text) return '-';
    return text.length > maxLen ? text.slice(0, maxLen) + '...' : text;
}

const summaryMaxLen = 20;
const expandedSummaries = ref<Set<number>>(new Set());
function toggleSummaryExpand(id: number) {
    const next = new Set(expandedSummaries.value);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    expandedSummaries.value = next;
}
function summaryCollapsed(r: AiUsageRecordViewItem) {
    return !!r.PromptSummary && r.PromptSummary.length > summaryMaxLen && !expandedSummaries.value.has(r.Id);
}

function openConversationHistory(r: AiUsageRecordViewItem) {
    if (!r.ConversationId) return;
    const url = router.resolve(
        jumpToAiConversationHistoryRoute(groupIdNum.value, r.ConversationId)
    ).href;
    window.open(url, '_blank');
}

watch([timeRange], () => {
    loadRanking();
});
watch(instanceId, () => {
    page.value = 1;
});
watch([page, instanceId], () => {
    loadRecords();
});

onMounted(async () => {
    setTitleTo('AI 用量统计');
    if (isInstanceView.value) {
        const iid = parseInt(props.instanceId ?? '', 10);
        if (!iid) {
            pop.value.show('实例 ID 无效', 'failed');
            return;
        }
        const config = await api.ai.instanceConfig.get(iid);
        if (!config) {
            pop.value.show('实例不存在或无权限', 'failed');
            return;
        }
        groupIdNum.value = config.GroupId;
        instanceName.value = config.InstanceName || `实例 ${iid}`;
        instanceId.value = iid;
        await reloadAll();
        return;
    }
    const gid = parseInt(props.groupId ?? '', 10);
    if (!gid) {
        pop.value.show('团体 ID 无效', 'failed');
        return;
    }
    groupIdNum.value = gid;
    instances.value = await api.ai.instanceConfig.getList(gid);
    await reloadAll();
});
onUnmounted(() => {
    recoverTitle();
});
</script>

<template>
    <div v-if="loadComplete" class="aiUsagePage">
        <h1>AI 用量统计<span v-if="isInstanceView"> - {{ instanceName }}</span></h1>
        <template v-if="!isInstanceView">
        <div class="rankingHeader">
            <h2>用户用量排行</h2>
            <button class="pieToggle" :class="{ off: !showPie }"
                @click="togglePie">{{ showPie ? '隐藏图' : '显示图' }}</button>
        </div>
        <div class="toolbar">
            <select v-model="timeRange">
                <option v-for="r in timeRanges" :key="r.key" :value="r.key">
                    {{ r.label }}
                </option>
            </select>
        </div>
        <UsagePieChart v-if="showPie && ranking.some(x => x.TotalTokens > 0)" :ranking="ranking"></UsagePieChart>
        <table><tbody>
            <tr>
                <th>#</th>
                <th>用户名</th>
                <th>调用次数</th>
                <th>总 Token</th>
            </tr>
            <tr v-for="(item, idx) in ranking" :key="item.UserId">
                <td>{{ idx + 1 }}</td>
                <td>{{ item.UserName || `用户 ${item.UserId}` }}</td>
                <td>{{ item.CallCount }}</td>
                <td>{{ formatTokens(item.TotalTokens) }}</td>
            </tr>
            <tr v-if="ranking.length === 0">
                <td colspan="4" class="empty">该时间范围内暂无用量记录</td>
            </tr>
        </tbody></table>
        </template>
        <div class="detailHeader">
            <h2>调用明细</h2>
            <select v-model="vizType" class="vizSelect">
                <option value="none">隐藏图</option>
                <option value="8h">8小时图</option>
                <option value="24h">24小时图</option>
                <option value="7d">7天图</option>
                <option value="8w">每周图</option>
            </select>
        </div>
        <div v-if="!isInstanceView" class="toolbar">
            <select v-model.number="instanceId" class="instanceFilter">
                <option :value="0">全部实例</option>
                <option v-for="i in instances" :key="i.Id" :value="i.Id">{{ i.InstanceName || `实例 ${i.Id}` }}</option>
            </select>
        </div>
        <UsageTrendChart v-if="chartMode" :group-id="groupIdNum" :mode="chartMode" :instance-id="instanceId"></UsageTrendChart>
        <div class="recordNote">输入输出 Token 统计口径可能与提供商存在一定偏差，请以供应商处为准</div>
        <div class="recordsWrap">
            <div class="pager">
                <button class="lite" :disabled="page <= 1 || loadingRecords" @click="prevPage">上一页</button>
                <span>第{{ page }}页</span>
                <button class="lite" :disabled="!hasNextPage || loadingRecords" @click="nextPage">下一页</button>
            </div>
            <table><tbody>
                <tr>
                    <th>时间</th>
                    <th>用户</th>
                    <th>实例</th>
                    <th>模型</th>
                    <th>输入</th>
                    <th>输出</th>
                    <th>总Token</th>
                    <th>耗时</th>
                    <th>Prompt 摘要</th>
                    <th>结果</th>
                    <th style="min-width: 30px;"></th>
                </tr>
                <tr v-for="r in records" :key="r.Id">
                    <td>{{ formatTime(r.Created) }}</td>
                    <td>{{ r.UserName || `用户 ${r.UserId}` }}</td>
                    <td>{{ r.InstanceName || '-' }}</td>
                    <td>{{ r.ModelName || '-' }}</td>
                    <td>{{ formatTokens(r.InputTokens) }}</td>
                    <td>{{ formatTokens(r.OutputTokens) }}</td>
                    <td>{{ formatTokens(r.TotalTokens) }}</td>
                    <td>{{ r.DurationMs > 0 ? (r.DurationMs / 1000).toFixed(1) + 's' : '-' }}</td>
                    <td class="summaryCell" :class="{ collapsed: summaryCollapsed(r) }"
                        :title="r.PromptSummary || ''" @click="toggleSummaryExpand(r.Id)">
                        {{ expandedSummaries.has(r.Id) ? (r.PromptSummary || '-') : truncate(r.PromptSummary, summaryMaxLen) }}
                    </td>
                    <td :class="r.Success ? 'ok' : 'fail'">{{ r.Success ? '成功' : '失败' }}</td>
                    <td>
                        <button v-if="r.ConversationId" class="lite" @click="openConversationHistory(r)">详情</button>
                    </td>
                </tr>
                <tr v-if="records.length === 0">
                    <td colspan="11" class="empty">暂无调用明细</td>
                </tr>
            </tbody></table>
            <div class="pager">
                <button class="lite" :disabled="page <= 1 || loadingRecords" @click="prevPage">上一页</button>
                <span>第{{ page }}页</span>
                <button class="lite" :disabled="!hasNextPage || loadingRecords" @click="nextPage">下一页</button>
            </div>
        </div>
    </div>
    <Loading v-else></Loading>
</template>

<style lang="scss" scoped>
h1{
    span{
        letter-spacing: normal;
        font-size: 15px;
    }
}
h2{
    margin: 6px 0px;
    font-size: 20px;
}
.rankingHeader {
    display: flex;
    align-items: center;
    justify-content: space-between;
    .pieToggle {
        font-size: 14px;
        padding: 4px 10px;
    }
}
.detailHeader {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-top: 20px;
    .vizSelect {
        font-size: 14px;
    }
}
.aiUsagePage {
    max-width: 1100px;
    margin: auto;
}
.toolbar {
    display: flex;
    justify-content: flex-end;
    align-items: center;
    gap: 8px;
    margin-bottom: 12px;
    flex-wrap: wrap;
    select{
        margin: 0px;
        font-size: 14px;
        max-width: 200px;
    }
}
table {
    width: 100%;
}
.empty {
    text-align: center;
    color: #999;
}
.recordNote{
    margin-bottom: 6px;
    font-size: 14px;
    color: #999;
}
.recordsWrap {
    margin-bottom: 50px;
    //max-height: 480px;
    //overflow-y: auto;
}
.pager {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 12px;
    padding: 8px;
    button:disabled {
        opacity: 0.5;
        cursor: default;
    }
}
.ok {
    color: #3a3;
}
.summaryCell {
    cursor: pointer;
    &.collapsed:hover {
        text-decoration: underline;
    }
}
.fail {
    color: #c33;
}
th{
    white-space: nowrap;
    padding-left: 16px;
    padding-right: 16px;
}
</style>
