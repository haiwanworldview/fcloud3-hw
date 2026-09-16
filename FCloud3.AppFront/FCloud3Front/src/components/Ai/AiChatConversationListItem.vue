<script setup lang="ts">
import type { AiConversation } from '@/models/ai/aiConversation';

const props = defineProps<{
    conversation: AiConversation;
    active: boolean;
    menuOpen: boolean;
    instanceName: string;
    modelName: string;
}>();

const emit = defineEmits<{
    (e: 'select', conversation: AiConversation): void;
    (e: 'toggleMenu', id: number, event: Event): void;
    (e: 'togglePin', conversation: AiConversation): void;
    (e: 'toggleArchive', conversation: AiConversation): void;
    (e: 'delete', id: number): void;
}>();
</script>

<template>
    <div :class="['convItem', { active }]"
         @click="emit('select', conversation)">
        <div class="convText">
            <span class="convTitle">{{ conversation.Title || '未命名对话' }}</span>
            <span class="convMeta">{{ instanceName }} · {{ modelName }}</span>
        </div>
        <span class="convCount">({{ conversation.MessageCount }})</span>
        <button class="menuBtn" @click.stop="emit('toggleMenu', conversation.Id, $event)">
            ⋮
        </button>
        <div v-if="menuOpen" class="dropdownMenu" @click.stop>
            <button v-if="!conversation.IsArchived" class="menuItem" @click="emit('togglePin', conversation)">
                {{ conversation.IsPinned ? '取消顶置' : '顶置' }}
            </button>
            <button class="menuItem" @click="emit('toggleArchive', conversation)">
                {{ conversation.IsArchived ? '取消归档' : '归档' }}
            </button>
            <button class="menuItem del" @click="emit('delete', conversation.Id)">
                删除
            </button>
        </div>
    </div>
</template>

<style lang="scss" scoped>
.convItem {
    padding: 10px 12px;
    cursor: pointer;
    display: flex;
    align-items: center;
    gap: 4px;
    position: relative;
    min-height: 44px;
    &:hover, &.active {
        background: #f0f0f0;
    }
    .convText {
        flex: 1;
        min-width: 0;
        display: flex;
        flex-direction: column;
    }
    .convTitle {
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .convMeta {
        color: #999;
        font-size: 11px;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .convCount {
        color: #999;
        font-size: 12px;
        flex-shrink: 0;
    }
    .menuBtn {
        background: none;
        border: none;
        color: #999;
        cursor: pointer;
        padding: 4px 8px;
        font-size: 16px;
        line-height: 1;
        flex-shrink: 0;
        min-width: 32px;
        min-height: 32px;
        display: flex;
        align-items: center;
        justify-content: center;
        border-radius: 4px;
        &:hover, &:active {
            background: #e0e0e0;
            color: #333;
        }
    }
    .dropdownMenu {
        position: absolute;
        right: 8px;
        top: 36px;
        background: white;
        border: 1px solid #ddd;
        border-radius: 6px;
        box-shadow: 0 2px 8px rgba(0,0,0,0.15);
        z-index: 100;
        min-width: 120px;
        display: flex;
        flex-direction: column;
        padding: 4px 0;
    }
    .menuItem {
        background: none;
        border: none;
        padding: 8px 12px;
        text-align: left;
        cursor: pointer;
        font-size: 14px;
        color: #333;
        white-space: nowrap;
        &:hover, &:active {
            background: #f0f0f0;
        }
        &.del {
            color: #c00;
            &:hover, &:active {
                background: #ffebee;
            }
        }
    }
}

/* 移动端优化 */
@media (max-width: 768px) {
    .convItem {
        padding: 12px;
        .menuBtn {
            padding: 6px 10px;
            font-size: 18px;
        }
        .dropdownMenu {
            right: 4px;
            top: 40px;
            min-width: 140px;
        }
        .menuItem {
            padding: 10px 14px;
            font-size: 15px;
        }
    }
}
</style>
