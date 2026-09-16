<script setup lang="ts">
import { computed } from 'vue';
import { parseToolCallArgs, readString, formatIntList, type ToolCallComponentProps } from './toolCallParse';

const props = defineProps<ToolCallComponentProps>();

const args = computed(() => parseToolCallArgs(props.info.Arguments));
const pathName = computed(() => readString(args.value.pathName) ?? '（未知词条）');
const paraIndexes = computed(() => formatIntList(args.value.paraIndexes));
</script>

<template>
    <template v-if="mode === 'summary'">获取词条 {{ pathName }} 的第 {{ paraIndexes || '?' }} 段</template>
    <template v-else>
        <p v-if="info.Result === null || info.Result === undefined" class="empty">{{ pendingText }}</p>
        <div v-else class="raw">{{ info.Result }}</div>
    </template>
</template>

<style lang="scss" scoped>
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
