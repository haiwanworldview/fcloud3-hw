<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch, nextTick } from 'vue';
import { injectApi } from '@/provides';
import type { UsageTrendBucket } from '@/models/ai/aiUsage';
import { Chart, BarController, BarElement, LinearScale, CategoryScale, Tooltip, Legend } from 'chart.js';

Chart.register(BarController, BarElement, LinearScale, CategoryScale, Tooltip, Legend);

const props = defineProps<{
    groupId: number,
    mode: '8h' | '24h' | '7d' | '8w',
    instanceId: number
}>();

const api = injectApi();
const canvas = ref<HTMLCanvasElement | null>(null);
let chart: Chart | null = null;
const points = ref<UsageTrendBucket[]>([]);

async function loadAndRender() {
    points.value = await api.ai.usage.groupUsageTrend(props.groupId, props.mode, props.instanceId);
    await nextTick();
    render();
}

function render() {
    if (!canvas.value) return;
    chart?.destroy();
    chart = null;
    if (points.value.length === 0) return;
    chart = new Chart(canvas.value, {
        type: 'bar',
        data: {
            labels: points.value.map(x => x.Label),
            datasets: [{
                label: '总 Token',
                data: points.value.map(x => x.TotalTokens),
                backgroundColor: '#4e79a7'
            }]
        },
        options: {
            scales: {
                y: { beginAtZero: true }
            },
            plugins: {
                tooltip: {
                    callbacks: {
                        title: (items) => {
                            const p = points.value[items[0].dataIndex];
                            return p.Range;
                        },
                        label: (ctx) => {
                            const p = points.value[ctx.dataIndex];
                            return `Token: ${p.TotalTokens.toLocaleString()}，调用 ${p.CallCount} 次`;
                        }
                    }
                },
                legend: {
                    display: false
                }
            }
        }
    });
}

onMounted(loadAndRender);
watch([() => props.mode, () => props.instanceId], () => loadAndRender());
onUnmounted(() => {
    chart?.destroy();
    chart = null;
});
</script>

<template>
    <div class="usageTrendChart">
        <canvas ref="canvas"></canvas>
    </div>
</template>

<style lang="scss" scoped>
.usageTrendChart {
    max-width: 640px;
    margin: 0 auto 16px;
    canvas {
        max-height: 320px;
    }
}
</style>
