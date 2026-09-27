<script setup lang="ts">
import { computed } from 'vue';
import {
    parseToolCallArgs, parseToolCallResultJson, asParaInfoRows,
    readString, type ToolCallComponentProps
} from './toolCallParse';

const props = defineProps<ToolCallComponentProps>();

const pathName = computed(() => readString(parseToolCallArgs(props.info.Arguments).pathName) ?? '（未知词条）');
const rows = computed(() => asParaInfoRows(parseToolCallResultJson(props.info.Result)));
</script>

<template>
    <template v-if="mode === 'summary'">查看词条 {{ pathName }} 的段落目录</template>
    <template v-else>
        <p v-if="info.Result === null || info.Result === undefined" class="empty">{{ pendingText }}</p>
        <p v-else-if="rows.length === 0" class="empty">该词条暂无段落</p>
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
        color: #666 !important;
    }
    td {
        color: #888 !important;
    }
    td, th{
        font-size: 12px !important;
    }
}
</style>
