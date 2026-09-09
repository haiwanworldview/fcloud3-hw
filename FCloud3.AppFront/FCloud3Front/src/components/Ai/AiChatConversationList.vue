<script setup lang="ts">
import { ref, onMounted, computed } from 'vue';
import { injectApi, injectPop } from '@/provides';
import type { AiConversation } from '@/models/ai/aiConversation';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import { useAiModelListCacheStore } from '@/utils/globalStores/aiModelListCache';

const props = defineProps<{
    aiInstanceConfigId: number;
    currentConversationId?: number;
}>();

const emit = defineEmits<{
    (e: 'select', conversation: AiConversation): void;
    (e: 'create', conversation: AiConversation): void;
}>();

const api = injectApi();
const pop = injectPop();
const modelListCache = useAiModelListCacheStore();
const conversations = ref<AiConversation[]>([]);
const loading = ref(false);
const showArchived = ref(false);
const activeMenuId = ref<number | null>(null);

const showCreateDialog = ref(false);
const instances = ref<AiInstanceConfigSummary[]>([]);
const instancesLoading = ref(false);
const dialogInstanceId = ref<number>(0);
const dialogModel = ref<string>('');
const modelsFetching = ref(false);
const creating = ref(false);

onMounted(() => {
    loadConversations();
    loadInstances();
});

async function loadInstances() {
    instancesLoading.value = true;
    const list = await api.ai.instanceConfig.getMyAvailableInstances();
    instances.value = list || [];
    instancesLoading.value = false;
}

function instanceName(id: number): string {
    const inst = instances.value.find(x => x.Id === id);
    return inst ? (inst.InstanceName || inst.GroupName || '未命名实例') : `实例 #${id}`;
}

// 对话未指定模型时，显示其实例的默认模型名
function modelNameOf(c: AiConversation): string {
    if (c.ModelName) return c.ModelName;
    const inst = instances.value.find(x => x.Id === c.AiInstanceConfigId);
    return inst?.DefaultModelName || '未设置模型';
}

async function openCreateDialog() {
    showCreateDialog.value = true;
    dialogModel.value = '';
    if (instances.value.length === 0) {
        await loadInstances();
        // 确实无可用实例时弹窗只显示提示，不再尝试加载模型
        if (instances.value.length === 0) return;
    }
    dialogInstanceId.value = props.aiInstanceConfigId;
    dialogModel.value = dialogDefaultModel.value ?? '';
    // 缓存更新时间超过1天时自动获取一次
    if (modelListCache.isStale(dialogInstanceId.value)) {
        await fetchDialogModels();
    }
}

function closeCreateDialog() {
    showCreateDialog.value = false;
}

async function onDialogInstanceChange() {
    dialogModel.value = dialogDefaultModel.value ?? '';
    if (modelListCache.isStale(dialogInstanceId.value)) {
        await fetchDialogModels();
    }
}

async function fetchDialogModels() {
    const instanceId = dialogInstanceId.value;
    if (!instanceId || modelsFetching.value) return;
    modelsFetching.value = true;
    const res = await api.ai.instanceConfig.getAvailableModels('', '', instanceId);
    modelsFetching.value = false;
    if (res) {
        modelListCache.set(instanceId, res.Models);
        // 获取完成后，若当前选中值不在可选项中则清空
        if (dialogModel.value && !dialogModelOptions.value.includes(dialogModel.value)) {
            dialogModel.value = '';
        }
    }
}

async function loadConversations() {
    loading.value = true;
    // 传 0：加载当前用户在所有实例下的对话
    const list = await api.ai.chat.getConversations(0, showArchived.value);
    conversations.value = list || [];
    loading.value = false;
}

async function createConversation() {
    if (!dialogInstanceId.value || !dialogModel.value || creating.value) return;
    creating.value = true;
    const conv = await api.ai.chat.createConversation(
        dialogInstanceId.value,
        undefined,
        dialogModel.value || undefined,
        0
    );
    creating.value = false;
    if (conv) {
        closeCreateDialog();
        conversations.value.unshift(conv);
        emit('create', conv);
    }
}

async function deleteConversation(id: number) {
    const ok = await api.ai.chat.deleteConversation(id);
    if (ok) {
        conversations.value = conversations.value.filter(c => c.Id !== id);
    }
    activeMenuId.value = null;
}

async function togglePin(conv: AiConversation) {
    const ok = await api.ai.chat.setConversationPinned(conv.Id, !conv.IsPinned);
    if (ok) {
        conv.IsPinned = !conv.IsPinned;
        sortConversations();
    }
    activeMenuId.value = null;
}

async function toggleArchive(conv: AiConversation) {
    const ok = await api.ai.chat.setConversationArchived(conv.Id, !conv.IsArchived);
    if (ok) {
        pop.value.show(conv.IsArchived ? '已取消归档' : '已归档', 'success');
        if (!showArchived.value && !conv.IsArchived) {
            // 正在归档且未显示归档列表 → 从列表移除
            conversations.value = conversations.value.filter(c => c.Id !== conv.Id);
        } else {
            conv.IsArchived = !conv.IsArchived;
            sortConversations();
        }
    }
    activeMenuId.value = null;
}

function sortConversations() {
    conversations.value.sort((a, b) => {
        if (a.IsPinned !== b.IsPinned) return a.IsPinned ? -1 : 1;
        return new Date(b.Updated).getTime() - new Date(a.Updated).getTime();
    });
}

function selectConversation(conv: AiConversation) {
    emit('select', conv);
}

function toggleMenu(id: number, e: Event) {
    e.stopPropagation();
    activeMenuId.value = activeMenuId.value === id ? null : id;
}

function closeMenu() {
    activeMenuId.value = null;
}

const displayConversations = computed(() => {
    if (showArchived.value) return conversations.value;
    return conversations.value.filter(c => !c.IsArchived);
});

// 弹窗当前选中实例的默认模型名
const dialogDefaultModel = computed(() => {
    const inst = instances.value.find(x => x.Id === dialogInstanceId.value);
    return inst?.DefaultModelName || null;
});

// 弹窗当前选中实例的模型列表缓存
const dialogModelCache = computed(() => modelListCache.get(dialogInstanceId.value));

const cachedDialogModels = computed(() => dialogModelCache.value?.models ?? []);

// 缓存更新时间显示，如 09/09 22:38；无缓存时为空
const dialogModelsUpdatedText = computed(() => {
    const updatedAt = dialogModelCache.value?.updatedAt;
    if (!updatedAt) return '';
    const d = new Date(updatedAt);
    const pad = (n: number) => n.toString().padStart(2, '0');
    return `更新于 ${pad(d.getMonth() + 1)}/${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
});

// 模型下拉选项：默认模型排在第一个
const dialogModelOptions = computed(() => {
    const def = dialogDefaultModel.value;
    const rest = cachedDialogModels.value.filter(m => m !== def);
    return def ? [def, ...rest] : rest;
});

// 当前实例不在可用列表中时，补一个占位项让下拉框能显示当前实例
const dialogInstanceOptions = computed(() => {
    if (props.aiInstanceConfigId <= 0 ||
        instances.value.some(x => x.Id === props.aiInstanceConfigId)) {
        return instances.value;
    }
    const fallback: AiInstanceConfigSummary = {
        Id: props.aiInstanceConfigId,
        GroupId: 0,
        GroupName: null,
        InstanceName: '当前实例',
        DefaultModelName: null,
        SystemPrompt: null,
        Enabled: true
    };
    return [fallback, ...instances.value];
});

defineExpose({ loadConversations });
</script>

<template>
    <div class="aiChatConversationList" @click="closeMenu">
        <div class="convHeader">
            <button class="minor" @click="openCreateDialog">+ 新建对话</button>
            <label class="showArchived">
                <input type="checkbox" v-model="showArchived" @change="loadConversations" />
                显示归档
            </label>
        </div>
        <div v-if="loading" class="loading">加载中...</div>
        <div v-else class="convItems">
            <div v-for="c in displayConversations" :key="c.Id"
                 :class="['convItem', { active: c.Id === currentConversationId, pinned: c.IsPinned, archived: c.IsArchived }]"
                 @click="selectConversation(c)">
                <span class="pinIndicator" v-if="c.IsPinned">📌</span>
                <div class="convText">
                    <span class="convTitle">{{ c.Title || '未命名对话' }}</span>
                    <span class="convMeta">{{ instanceName(c.AiInstanceConfigId) }} · {{ modelNameOf(c) }}</span>
                </div>
                <span class="convCount">({{ c.MessageCount }})</span>
                <button class="menuBtn" @click.stop="toggleMenu(c.Id, $event)">
                    ⋮
                </button>
                <div v-if="activeMenuId === c.Id" class="dropdownMenu" @click.stop>
                    <button class="menuItem" @click="togglePin(c)">
                        {{ c.IsPinned ? '↓ 取消顶置' : '↑ 顶置' }}
                    </button>
                    <button class="menuItem" @click="toggleArchive(c)">
                        {{ c.IsArchived ? '▣ 取消归档' : '▢ 归档' }}
                    </button>
                    <button class="menuItem del" @click="deleteConversation(c.Id)">
                        × 删除
                    </button>
                </div>
            </div>
            <div v-if="displayConversations.length === 0" class="empty">
                <template v-if="!instancesLoading && instances.length === 0">
                    你暂无可用的 AI 实例，无法创建对话，请联系管理员
                </template>
                <template v-else-if="showArchived">
                    暂无对话，点击上方「+ 新建对话」开始
                </template>
                <template v-else>
                    暂无未归档对话，点击上方「+ 新建对话」开始
                </template>
            </div>
        </div>
        <div v-if="showCreateDialog" class="createModal" @click="closeCreateDialog">
            <div class="createContent" @click.stop>
                <p v-if="instancesLoading" class="noInstanceHint">加载中...</p>
                <p v-else-if="instances.length === 0" class="noInstanceHint">无可用实例，请联系管理员</p>
                <template v-else>
                    <div class="createField">
                        <label class="formLabel">AI 实例</label>
                        <select v-model.number="dialogInstanceId"
                                :disabled="instancesLoading" @change="onDialogInstanceChange">
                            <option v-for="inst in dialogInstanceOptions" :key="inst.Id" :value="inst.Id">
                                {{ inst.InstanceName || inst.GroupName || '未命名实例' }}
                            </option>
                        </select>
                    </div>
                    <div class="createField">
                        <label class="formLabel">模型</label>
                        <select v-model="dialogModel">
                            <option value="">请选择</option>
                            <option v-for="m in dialogModelOptions" :key="m" :value="m">{{ m }}</option>
                        </select>
                        <div class="modelsMeta">
                            <span class="updatedAt">{{ dialogModelsUpdatedText }}</span>
                            <span v-if="modelsFetching" class="fetchLink fetching">获取中...</span>
                            <span v-else class="fetchLink" @click="fetchDialogModels">获取模型列表</span>
                        </div>
                    </div>
                    <button class="ok" :class="{ off: !dialogModel }" :disabled="creating || !dialogInstanceId || !dialogModel" @click="createConversation">
                        {{ creating ? '创建中...' : '新建对话' }}
                    </button>
                </template>
            </div>
        </div>
    </div>
</template>

<style lang="scss" scoped>
.aiChatConversationList {
    display: flex;
    flex-direction: column;
    height: 100%;
    position: relative;
}
.convHeader {
    padding: 8px;
    border-bottom: 1px solid #eee;
    display: flex;
    flex-direction: column;
    gap: 8px;
    button {
        width: 100%;
    }
    .showArchived {
        font-size: 12px;
        color: #666;
        display: flex;
        align-items: center;
        gap: 4px;
        cursor: pointer;
        input {
            margin: 0;
        }
    }
}
.createModal {
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    bottom: 0;
    background: rgba(0, 0, 0, 0.3);
    display: flex;
    align-items: center;
    justify-content: center;
    z-index: 2000;
}
.createContent {
    background: white;
    border-radius: 8px;
    width: 300px;
    padding: 20px 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 20px;
    select {
        width: 200px;
    }
    button {
        width: 100px;
    }
}
.createField {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 4px;
    .formLabel {
        font-size: 13px;
        color: #666;
    }
    .modelsMeta {
        width: 200px;
        display: flex;
        justify-content: space-between;
        align-items: center;
        font-size: 12px;
        color: #999;
        .updatedAt:empty {
            visibility: hidden;
        }
        .fetchLink {
            color: #4a90d9;
            cursor: pointer;
            text-decoration: underline;
            &.fetching {
                color: #999;
                cursor: default;
                text-decoration: none;
            }
        }
    }
    button.off {
        background-color: #999;
        transition: 0.2s;
        &:hover {
            background-color: #666;
        }
    }
}
.noInstanceHint {
    margin: 0;
    padding: 0 20px;
    color: #999;
    font-size: 14px;
}
.convItems {
    flex: 1;
    overflow-y: auto;
}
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
    &.pinned {
        background: #fff8e1;
        .convTitle {
            font-weight: bold;
        }
    }
    &.archived {
        opacity: 0.6;
    }
    .pinIndicator {
        font-size: 12px;
        flex-shrink: 0;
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
.loading, .empty {
    padding: 16px;
    text-align: center;
    color: #999;
    font-size: 14px;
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
