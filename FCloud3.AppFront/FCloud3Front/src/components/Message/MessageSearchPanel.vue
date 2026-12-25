<script setup lang="ts">
import { computed, ref } from 'vue';
import { injectApi } from '@/provides';
import { stickerPreviewText } from '@/utils/stickers';
import type { GroupChatMember } from '@/models/messages/groupChat';

const props = defineProps<{
    mode: 'private' | 'group';
    targetId: number;
    members?: GroupChatMember[];
}>();

const emit = defineEmits<{
    (e: 'close'): void;
    (e: 'jump', messageId: number): void;
}>();

const api = injectApi();

const keyword = ref('');
const date = ref('');
const type = ref<'all' | 'image' | 'file'>('all');
const senderId = ref(0);
const results = ref<SearchItem[]>([]);
const loading = ref(false);
const searched = ref(false);
const errorText = ref('');

interface SearchItem {
    Id: number;
    SenderId: number;
    SenderName: string;
    FromMe: boolean;
    Content: string;
    Time: string;
    Attachment?: { Type: number; DisplayName: string; ByteCount: number; MimeType: string } | null;
    Quote?: unknown;
}

const senderOptions = computed(() => props.members ?? []);

function previewText(item: SearchItem): string {
    if (item.Attachment) {
        return item.Attachment.Type === 2 ? `[图片] ${item.Attachment.DisplayName}` : `[文件] ${item.Attachment.DisplayName}`;
    }
    return stickerPreviewText(item.Content) || '暂无消息';
}

async function runSearch() {
    if (props.targetId <= 0)
        return;
    loading.value = true;
    errorText.value = '';
    try {
        const opt = {
            keyword: keyword.value.trim() || undefined,
            date: date.value || undefined,
            type: type.value === 'all' ? undefined : type.value,
            senderId: senderId.value || undefined
        };
        const res = props.mode === 'private'
            ? await api.messages.chat.search(props.targetId, opt)
            : await api.messages.groupChat.search(props.targetId, opt);
        if (!res) {
            results.value = [];
            return;
        }
        results.value = res.map(m => ({
            Id: m.Id,
            SenderId: 'SenderId' in m ? m.SenderId : 0,
            SenderName: 'SenderName' in m ? m.SenderName : (m.FromMe ? '我' : '对方'),
            FromMe: m.FromMe,
            Content: m.Content,
            Time: m.Time,
            Attachment: m.Attachment,
            Quote: m.Quote
        }));
        searched.value = true;
    } catch {
        errorText.value = '查找失败，请稍后重试';
        results.value = [];
    } finally {
        loading.value = false;
    }
}

function resetFilters() {
    keyword.value = '';
    date.value = '';
    type.value = 'all';
    senderId.value = 0;
    results.value = [];
    searched.value = false;
    errorText.value = '';
}

function jump(item: SearchItem) {
    emit('jump', item.Id);
}
</script>

<template>
    <aside class="searchPanel">
        <header class="panelHead">
            <strong>查找聊天记录</strong>
            <button class="closeBtn" title="关闭" @click="emit('close')">×</button>
        </header>

        <div class="panelBody">
            <div class="field">
                <label class="fieldLabel">内容关键词</label>
                <input
                    v-model="keyword"
                    type="text"
                    placeholder="按消息内容查找"
                    @keydown.enter="runSearch" />
            </div>
            <div class="fieldRow">
                <div class="field">
                    <label class="fieldLabel">日期</label>
                    <input v-model="date" type="date" />
                </div>
                <div class="field">
                    <label class="fieldLabel">类型</label>
                    <select v-model="type">
                        <option value="all">全部</option>
                        <option value="image">图片</option>
                        <option value="file">文件</option>
                    </select>
                </div>
            </div>
            <div v-if="mode === 'group'" class="field">
                <label class="fieldLabel">发送人</label>
                <select v-model="senderId">
                    <option :value="0">全部成员</option>
                    <option v-for="m in senderOptions" :key="m.Id" :value="m.Id">{{ m.Name }}</option>
                </select>
            </div>

            <div class="actions">
                <button class="searchBtn" :disabled="loading" @click="runSearch">{{ loading ? '查找中…' : '查找' }}</button>
                <button class="resetBtn" @click="resetFilters">重置</button>
            </div>

            <div v-if="errorText" class="errorText">{{ errorText }}</div>
            <div v-else-if="searched" class="resultMeta">
                共找到 {{ results.length }} 条记录
            </div>

            <div v-if="searched && results.length === 0" class="emptyHint">没有符合条件的消息</div>
            <div v-else class="resultList">
                <button v-for="item in results" :key="item.Id" class="resultItem" @click="jump(item)">
                    <div class="itemTop">
                        <span class="itemSender">{{ item.SenderName }}</span>
                        <span class="itemTime">{{ item.Time }}</span>
                    </div>
                    <div class="itemPreview">{{ previewText(item) }}</div>
                </button>
            </div>
        </div>
    </aside>
</template>

<style scoped lang="scss">
.searchPanel {
    position: absolute;
    top: 0;
    right: 0;
    bottom: 0;
    width: 340px;
    max-width: 86%;
    display: flex;
    flex-direction: column;
    background: #fff;
    border-left: 1px solid #e2e8f0;
    box-shadow: -8px 0 28px rgba(15, 23, 42, .08);
    z-index: 30;
}
.panelHead {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 12px 16px;
    border-bottom: 1px solid #edf2f7;
    strong {
        font-size: 15px;
        color: #0f172a;
    }
}
.closeBtn {
    width: 28px;
    height: 28px;
    border: none;
    border-radius: 8px;
    background: #f1f5f9;
    color: #64748b;
    font-size: 18px;
    line-height: 1;
    cursor: pointer;
    &:hover { background: #e2e8f0; }
}
.panelBody {
    flex: 1;
    overflow-y: auto;
    padding: 14px 16px;
}
.field {
    margin-bottom: 12px;
    flex: 1;
}
.fieldRow {
    display: flex;
    gap: 10px;
}
.fieldLabel {
    display: block;
    margin-bottom: 4px;
    color: #64748b;
    font-size: 12px;
}
input, select {
    width: 100%;
    padding: 8px 10px;
    border: 1px solid #cbd5e1;
    border-radius: 8px;
    background: #fff;
    font-size: 13px;
    color: #0f172a;
    box-sizing: border-box;
    &:focus { outline: none; border-color: #3b82f6; }
}
.actions {
    display: flex;
    gap: 10px;
    margin: 4px 0 12px;
}
.searchBtn {
    flex: 1;
    padding: 8px 14px;
    border: none;
    border-radius: 8px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    font-weight: 600;
    cursor: pointer;
    &:disabled { opacity: .6; }
}
.resetBtn {
    padding: 8px 14px;
    border: 1px solid #cbd5e1;
    border-radius: 8px;
    background: #fff;
    color: #475569;
    font-size: 13px;
    cursor: pointer;
}
.resultMeta {
    margin-bottom: 8px;
    color: #64748b;
    font-size: 12px;
}
.errorText {
    padding: 8px 10px;
    border-radius: 8px;
    background: #fef2f2;
    color: #b91c1c;
    font-size: 12px;
}
.emptyHint {
    padding: 24px 0;
    color: #94a3b8;
    font-size: 13px;
    text-align: center;
}
.resultList {
    display: flex;
    flex-direction: column;
    gap: 8px;
}
.resultItem {
    padding: 10px 12px;
    border: 1px solid #edf2f7;
    border-radius: 10px;
    background: #f8fafc;
    text-align: left;
    cursor: pointer;
    &:hover { background: #eff6ff; border-color: #bfdbfe; }
}
.itemTop {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
}
.itemSender {
    color: #0f172a;
    font-size: 13px;
    font-weight: 600;
}
.itemTime {
    color: #94a3b8;
    font-size: 11px;
}
.itemPreview {
    margin-top: 4px;
    overflow: hidden;
    color: #64748b;
    font-size: 12px;
    text-overflow: ellipsis;
    white-space: nowrap;
}
</style>
