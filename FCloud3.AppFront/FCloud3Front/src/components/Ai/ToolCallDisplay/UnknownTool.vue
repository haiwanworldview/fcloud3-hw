<script setup lang="ts">
import type { ToolCallComponentProps } from './toolCallParse';

defineProps<ToolCallComponentProps>();
</script>

<template>
    <template v-if="mode === 'summary'">调用工具 {{ info.Name }}</template>
    <template v-else>
        <h4>参数</h4>
        <div class="raw">{{ info.Arguments || '（无参数）' }}</div>
        <h4>结果</h4>
        <p v-if="info.Result === null || info.Result === undefined" class="empty">{{ pendingText }}</p>
        <div v-else class="raw">{{ info.Result }}</div>
    </template>
</template>

<style lang="scss" scoped>
h4 {
    margin: 6px 0 2px 0;
    font-size: 12px;
    &:first-child {
        margin-top: 0;
    }
}
.empty {
    color: #999;
    margin: 0;
}
.raw {
    white-space: pre-wrap;
    word-break: break-word;
    margin: 0;
}
</style>
