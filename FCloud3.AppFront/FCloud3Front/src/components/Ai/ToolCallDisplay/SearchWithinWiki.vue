<script setup lang="ts">
import { computed } from 'vue';
import {
    parseToolCallArgs, parseToolCallResultJson, asParaInfoRows,
    readString, readBool, type ToolCallComponentProps
} from './toolCallParse';

const props = defineProps<ToolCallComponentProps>();

const args = computed(() => parseToolCallArgs(props.info.Arguments));
const pathName = computed(() => readString(args.value.pathName) ?? '（未知词条）');
const keyword = computed(() => readString(args.value.keyword) ?? '（无关键词）');
const vague = computed(() => readBool(args.value.vague) === true);
const rows = computed(() => asParaInfoRows(parseToolCallResultJson(props.info.Result)));
</script>

<template>
    <template v-if="mode === 'summary'">在词条 {{ pathName }} 中搜索 "{{ keyword }}" {{ vague ? '（模糊搜索）' : '' }}</template>
    <template v-else>
        <p v-if="info.Result === null || info.Result === undefined" class="empty">{{ pendingText }}</p>
        <p v-else-if="rows.length === 0" class="empty">没有命中任何段落</p>
        <table v-else>
            <thead>
                <tr><th>序号</th><th>名称</th><th>类型</th><th>文本长度</th></tr>
            </thead>
            <tbody>
                <tr v-for="r in rows" :key="r.Index">
                    <td>{{ r.Index }}</td>
                    <td>{{ r.Name }}</td>
                    <td>{{ r.Type }}</td>
                    <td>{{ r.TextLength ?? '—' }}</td>
                </tr>
            </tbody>
        </table>
    </template>
</template>

<style lang="scss" scoped>
.empty {
    color: #999;
    margin: 0;
}
table {
    th {
        background: #f5f5f5;
        color: #333 !important;
    }
    td {
        color: #666 !important;
    }
    td, th{
        font-size: 12px !important;
    }
}
</style>
