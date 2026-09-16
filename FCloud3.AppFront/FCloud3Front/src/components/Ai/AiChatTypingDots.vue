<script setup lang="ts">
import { ref, onMounted, onUnmounted } from 'vue';

// 6 个句点的流水动画：每帧 100ms，先逐个点亮（灰→黑），再逐个熄灭（黑→灰），循环往复
const dotCount = 6;
const frameCount = dotCount * 2;
const frameIntervalMs = 100;

const frame = ref(0);
let timer: number | undefined;

// index 为 0 基；前半周期逐个点亮，后半周期从左侧逐个熄灭
function isBlack(index: number): boolean {
    const f = frame.value;
    if (f <= dotCount) {
        return index < f;
    }
    return index >= f - dotCount;
}

onMounted(() => {
    timer = window.setInterval(() => {
        frame.value = (frame.value + 1) % frameCount;
    }, frameIntervalMs);
});

onUnmounted(() => {
    if (timer !== undefined) {
        clearInterval(timer);
    }
});
</script>

<template>
    <span class="typingDots" aria-hidden="true">
        <span v-for="i in dotCount" :key="i" :class="['dot', { black: isBlack(i - 1) }]">.</span>
    </span>
</template>

<style lang="scss" scoped>
.typingDots {
    display: inline-block;
    font-weight: bold;
    letter-spacing: 2px;
    line-height: 1;
    .dot {
        color: #bbb;
        &.black {
            color: #333;
        }
    }
}
</style>
