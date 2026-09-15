<script setup lang="ts">
import { computed, ref } from 'vue';
import type { AiToolCallInfo } from '@/models/ai/aiConversation';
import SearchWiki from './SearchWiki.vue';
import GetWikiContent from './GetWikiContent.vue';
import GetWikiParaList from './GetWikiParaList.vue';
import SearchWithinWiki from './SearchWithinWiki.vue';
import GetWikiParas from './GetWikiParas.vue';
import UnknownTool from './UnknownTool.vue';

const props = defineProps<{
    info: AiToolCallInfo;
    /** 是否为该消息最后一个"正在使用"的工具（流式期间为 true） */
    inUse?: boolean;
    /** 工具调用是否来自已持久化的历史消息：历史数据可能缺少结果记录 */
    persisted?: boolean;
}>();

const expanded = ref(false);

const pendingText = computed(() =>
    props.persisted ? '工具调用结果无法长期存储' : '调用中...');

const subComponents: Record<string, object> = {
    search_wiki: SearchWiki,
    get_wiki_content: GetWikiContent,
    get_wiki_para_list: GetWikiParaList,
    search_within_wiki: SearchWithinWiki,
    get_wiki_paras: GetWikiParas
};

const sub = computed(() => subComponents[props.info.Name] ?? UnknownTool);
</script>

<template>
    <div class="toolCall" :class="{ expanded }">
        <div class="head" @click="expanded = !expanded">
            <component :is="sub" :info="info" mode="summary" class="summary" />
            <span v-if="inUse" class="status">正在使用...</span>
        </div>
        <div v-if="expanded" class="detail">
            <component :is="sub" :info="info" mode="detail" :pending-text="pendingText" />
        </div>
    </div>
</template>

<style lang="scss" scoped>
.toolCall {
    border: 1px solid #ccc;
    border-radius: 10px;
    padding: 4px 10px;
    margin: 8px 0;
    .head {
        display: flex;
        align-items: center;
        gap: 6px;
        cursor: pointer;
        font-size: 13px;
        color: #888;
        .summary {
            flex: 1;
            min-width: 0;
        }
        .status {
            color: #ef6c00;
            font-size: 12px;
            white-space: nowrap;
        }
    }
    .detail {
        margin-top: 6px;
        padding-top: 6px;
        border-top: 1px solid #eee;
        max-height: 40vh;
        overflow-y: auto;
        font-size: 12px;
        color: #888;
    }
}
</style>
