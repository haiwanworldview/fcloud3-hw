<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch, nextTick } from 'vue';
import { storeToRefs } from 'pinia';
import type { ConfigUsageSummary } from '@/models/ai/aiUsage';
import { useAiUsageVisualizationStore } from '@/utils/globalStores/aiUsageVisualization';
import { Chart, PieController, ArcElement, Tooltip, Legend } from 'chart.js';

Chart.register(PieController, ArcElement, Tooltip, Legend);

const props = defineProps<{
    ranking: ConfigUsageSummary[]
}>();

const pieCanvas = ref<HTMLCanvasElement | null>(null);
let pieChart: Chart | null = null;
const { showPie } = storeToRefs(useAiUsageVisualizationStore());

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
    const items = props.ranking.filter(x => x.TotalTokens > 0);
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

function togglePie() {
    showPie.value = !showPie.value;
    if (!showPie.value) {
        pieChart?.destroy();
        pieChart = null;
    } else {
        renderPieChart();
    }
}

watch(() => props.ranking, () => renderPieChart(), { flush: 'post' });
onMounted(renderPieChart);
onUnmounted(() => {
    pieChart?.destroy();
    pieChart = null;
});
</script>

<template>
    <div class="rankingHeader">
        <h2>用户用量排行</h2>
        <button class="pieToggle" :class="{ off: !showPie }"
            @click="togglePie">{{ showPie ? '隐藏图' : '显示图' }}</button>
    </div>
    <div v-if="showPie && ranking.some(x => x.TotalTokens > 0)" class="pieWrap">
        <canvas ref="pieCanvas"></canvas>
    </div>
</template>

<style lang="scss" scoped>
.rankingHeader {
    display: flex;
    align-items: center;
    justify-content: space-between;
    h2 {
        margin: 6px 0px;
    }
    .pieToggle {
        font-size: 14px;
        padding: 4px 10px;
    }
}
.pieWrap {
    max-width: 640px;
    margin: 0 auto 16px;
    canvas {
        max-height: 220px;
    }
}
</style>
