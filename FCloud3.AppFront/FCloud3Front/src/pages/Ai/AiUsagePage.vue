<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch, nextTick, computed } from 'vue';
import { useRouter } from 'vue-router';
import { injectApi, injectPop } from '@/provides';
import Loading from '@/components/Loading.vue';
import UsageTrendChart from '@/components/Ai/UsageVisualize/UsageTrendChart.vue';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import type { AiUsageRecordViewItem, ConfigUsageSummary } from '@/models/ai/aiUsage';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';
import { useAiRoutesJump } from './routes/routesJump';
import { Chart, PieController, ArcElement, Tooltip, Legend } from 'chart.js';

Chart.register(PieController, ArcElement, Tooltip, Legend);

const props = defineProps<{
    groupId: string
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
const recordsExhausted = ref(false);
const loadingMore = ref(false);
const pageSize = 20;
type VizType = 'none' | '8h' | '24h' | '7d' | '8w';
const vizType = ref<VizType>('none');
const chartMode = computed(() => {
    const v = vizType.value;
    return v === 'none' ? null : v;
});

function currentSince(): Date {
    const range = timeRanges.find(x => x.key === timeRange.value);
    return range?.since?.() ?? new Date(1970, 0, 1);
}

async function loadRanking() {
    const gid = parseInt(props.groupId, 10);
    ranking.value = await api.ai.usage.groupRanking(gid, currentSince());
}

async function loadRecords(reset: boolean) {
    if (loadingMore.value) return;
    loadingMore.value = true;
    const gid = parseInt(props.groupId, 10);
    const skip = reset ? 0 : records.value.length;
    const batch = await api.ai.usage.groupRecords(gid, instanceId.value, skip);
    if (reset) {
        records.value = batch;
    } else {
        records.value = records.value.concat(batch);
    }
    recordsExhausted.value = batch.length < pageSize;
    loadingMore.value = false;
}

async function reloadAll() {
    loadComplete.value = false;
    await Promise.all([loadRanking(), loadRecords(true)]);
    loadComplete.value = true;
}

function onRecordsScroll(e: Event) {
    const el = e.target as HTMLElement;
    if (el.scrollTop + el.clientHeight >= el.scrollHeight - 40) {
        if (!recordsExhausted.value && !loadingMore.value) {
            loadRecords(false);
        }
    }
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
        jumpToAiConversationHistoryRoute(parseInt(props.groupId, 10), r.ConversationId)
    ).href;
    window.open(url, '_blank');
}

const pieCanvas = ref<HTMLCanvasElement | null>(null);
let pieChart: Chart | null = null;
const showPie = ref(true);

function togglePie() {
    showPie.value = !showPie.value;
    if (!showPie.value) {
        pieChart?.destroy();
        pieChart = null;
    } else {
        renderPieChart();
    }
}

const piePalette = [
    '#4e79a7', '#f28e2b', '#e15759', '#76b7b2', '#59a14f',
    '#edc948', '#b07aa1', '#ff9da7', '#9c755f', '#bab0ac'
];
function pieColor(idx: number): string {
    return piePalette[idx % piePalette.length];
}

async function renderPieChart() {
    await nextTick();
    if (!pieCanvas.value) return;
    const items = ranking.value.filter(x => x.TotalTokens > 0);
    pieChart?.destroy();
    pieChart = null;
    if (items.length === 0) return;
    pieChart = new Chart(pieCanvas.value, {
        type: 'pie',
        data: {
            labels: items.map(x => x.UserName || `用户 ${x.UserId}`),
            datasets: [{
                data: items.map(x => x.TotalTokens),
                backgroundColor: items.map((_, idx) => pieColor(idx))
            }]
        },
        options: {
            plugins: {
                tooltip: {
                    callbacks: {
                        label: (ctx) => {
                            const total = items.reduce((s, x) => s + x.TotalTokens, 0);
                            const value = ctx.parsed;
                            const pct = total > 0 ? ((value / total) * 100).toFixed(1) : '0.0';
                            return `${ctx.label}: ${value.toLocaleString()} (${pct}%)`;
                        }
                    }
                },
                legend: {
                    position: 'right'
                }
            }
        }
    });
}

watch([timeRange], () => {
    loadRanking();
});
watch([ranking, loadComplete], () => {
    renderPieChart();
}, { flush: 'post' });
watch(instanceId, () => {
    loadRecords(true);
});

onMounted(async () => {
    setTitleTo('AI 用量统计');
    const gid = parseInt(props.groupId, 10);
    if (!gid) {
        pop.value.show('团体 ID 无效', 'failed');
        return;
    }
    instances.value = await api.ai.instanceConfig.getList(gid);
    await reloadAll();
});
onUnmounted(() => {
    pieChart?.destroy();
    pieChart = null;
    recoverTitle();
});
</script>

<template>
    <div v-if="loadComplete" class="aiUsagePage">
        <h1>AI 用量统计</h1>
        <div class="toolbar">
            <div class="timeRange">
                <button v-for="r in timeRanges" :key="r.key"
                    :class="{ off: timeRange !== r.key }"
                    @click="timeRange = r.key">{{ r.label }}</button>
            </div>
            <select v-model.number="instanceId" class="instanceFilter">
                <option :value="0">全部实例</option>
                <option v-for="i in instances" :key="i.Id" :value="i.Id">{{ i.InstanceName || `实例 ${i.Id}` }}</option>
            </select>
        </div>
        <div class="rankingHeader">
            <h2>用户用量排行</h2>
            <button class="pieToggle" :class="{ off: !showPie }"
                @click="togglePie">{{ showPie ? '隐藏图' : '显示图' }}</button>
        </div>
        <div v-if="showPie && ranking.some(x => x.TotalTokens > 0)" class="pieWrap">
            <canvas ref="pieCanvas"></canvas>
        </div>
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
        <UsageTrendChart v-if="chartMode" :group-id="parseInt(props.groupId, 10)" :mode="chartMode"></UsageTrendChart>
        <div class="recordNote">输入输出 Token 统计口径可能与提供商存在一定偏差，请以供应商处为准；缓存命中仅在供应商返回用量数据时有值，流式调用下显示为 -</div>
        <div class="recordsWrap" @scroll="onRecordsScroll">
            <table><tbody>
                <tr>
                    <th>时间</th>
                    <th>用户</th>
                    <th>实例</th>
                    <th>模型</th>
                    <th>输入</th>
                    <th>缓存命中</th>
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
                    <td>{{ r.CachedInputTokens > 0 ? formatTokens(r.CachedInputTokens) : '-' }}</td>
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
                    <td colspan="12" class="empty">暂无调用明细</td>
                </tr>
            </tbody></table>
            <div v-if="loadingMore" class="loadingMore">加载中...</div>
            <div v-else-if="recordsExhausted && records.length > 0" class="loadingMore">没有更多了</div>
        </div>
    </div>
    <Loading v-else></Loading>
</template>

<style lang="scss" scoped>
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
    align-items: center;
    gap: 12px;
    margin-bottom: 12px;
    flex-wrap: wrap;
    .timeRange {
        display: flex;
        gap: 4px;
        button {
            padding: 4px 10px;
        }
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
.pieWrap {
    max-width: 640px;
    margin: 0 auto 16px;
    canvas {
        max-height: 220px;
    }
}
.recordsWrap {
    margin-bottom: 50px;
    //max-height: 480px;
    //overflow-y: auto;
}
.loadingMore {
    text-align: center;
    color: #999;
    padding: 8px;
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
