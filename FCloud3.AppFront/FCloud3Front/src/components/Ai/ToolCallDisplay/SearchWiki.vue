<script setup lang="ts">
import { computed } from 'vue';
import {
    parseToolCallArgs, parseToolCallResultJson, asWikiSearchRows,
    readString, readBool, type ToolCallComponentProps
} from './toolCallParse';

const props = defineProps<ToolCallComponentProps>();

const args = computed(() => parseToolCallArgs(props.info.Arguments));
const keyword = computed(() => readString(args.value.keyword) ?? '（无关键词）');
const vague = computed(() => readBool(args.value.vague) === true);
const rows = computed(() => asWikiSearchRows(parseToolCallResultJson(props.info.Result)));
</script>

<template>
    <template v-if="mode === 'summary'">搜索词条 "{{ keyword }}" {{ vague ? '（模糊搜索）' : '' }}</template>
    <template v-else>
        <p v-if="info.Result === null || info.Result === undefined" class="empty">{{ pendingText }}</p>
        <p v-else-if="rows.length === 0" class="empty">没有找到相关词条</p>
        <table v-else>
            <thead>
                <tr><th>标题</th><th>路径名</th><th>段落数</th><th>文本量</th></tr>
            </thead>
            <tbody>
                <tr v-for="r in rows" :key="r.UrlPathName ?? r.Title ?? ''">
                    <td>{{ r.Title ?? '（无标题）' }}</td>
                    <td>{{ r.UrlPathName ?? '—' }}</td>
                    <td>{{ r.ParaCount }}</td>
                    <td>{{ r.TotalTextLength }}</td>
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
    border-collapse: collapse;
    th, td {
        border: 1px solid #ddd;
        padding: 2px 8px;
        text-align: left;
    }
    th {
        background: #f5f5f5;
    }
}
</style>
