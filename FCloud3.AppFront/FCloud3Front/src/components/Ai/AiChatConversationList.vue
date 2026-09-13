<script setup lang="ts">
import { ref, onMounted, computed, watch } from 'vue';
import { injectApi } from '@/provides';
import type { AiConversation } from '@/models/ai/aiConversation';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import { useAiModelListCacheStore } from '@/utils/globalStores/aiModelListCache';
import AiChatConversationListItem from '@/components/Ai/AiChatConversationListItem.vue';
import foldImg from '@/assets/fold.svg';

const props = defineProps<{
    aiInstanceConfigId: number;
    currentConversationId?: number;
    ready?: boolean;
}>();

const emit = defineEmits<{
    (e: 'select', conversation: AiConversation): void;
    (e: 'create', conversation: AiConversation): void;
}>();

const api = injectApi();
const modelListCache = useAiModelListCacheStore();
// 未归档对话（含置顶和普通），置顶与否由 computed 分组
const conversations = ref<AiConversation[]>([]);
const loading = ref(false);
const activeMenuId = ref<number | null>(null);

// 分组折叠状态：置顶/对话默认展开，已归档默认收起
const pinnedExpanded = ref(true);
const normalExpanded = ref(true);
const archivedExpanded = ref(false);
// 已归档列表懒加载：首次展开时才请求
const archivedConversations = ref<AiConversation[]>([]);
const archivedLoaded = ref(false);
const archivedLoading = ref(false);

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

// 父组件确认已登录（ready 由 false 转 true）时补一次加载
watch(() => props.ready, (r) => {
    if (r) {
        loadConversations();
        loadInstances();
    }
});

async function loadInstances() {
    if (!props.ready) return;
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

async function loadConversations(): Promise<AiConversation[] | undefined> {
    if (!props.ready) return undefined;
    loading.value = true;
    // 传 0：加载当前用户在所有实例下的对话；不取归档，归档部分懒加载
    const list = await api.ai.chat.getConversations(0, false);
    conversations.value = list || [];
    loading.value = false;
    return list || undefined;
}

async function loadArchivedConversations() {
    if (!props.ready) return;
    archivedLoading.value = true;
    const list = await api.ai.chat.getArchivedConversations(0);
    archivedConversations.value = list || [];
    archivedLoaded.value = true;
    archivedLoading.value = false;
}

function toggleArchivedExpanded() {
    archivedExpanded.value = !archivedExpanded.value;
    if (archivedExpanded.value && !archivedLoaded.value && !archivedLoading.value) {
        loadArchivedConversations();
    }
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
        archivedConversations.value = archivedConversations.value.filter(c => c.Id !== id);
    }
    activeMenuId.value = null;
}

async function togglePin(conv: AiConversation) {
    const ok = await api.ai.chat.setConversationPinned(conv.Id, !conv.IsPinned);
    if (ok) {
        conv.IsPinned = !conv.IsPinned;
    }
    activeMenuId.value = null;
}

async function toggleArchive(conv: AiConversation) {
    const ok = await api.ai.chat.setConversationArchived(conv.Id, !conv.IsArchived);
    if (ok) {
        if (!conv.IsArchived) {
            // 正在归档 → 移出普通列表，若归档已加载则加入归档列表；归档自动取消置顶（与后端一致）
            conversations.value = conversations.value.filter(c => c.Id !== conv.Id);
            conv.IsArchived = true;
            conv.IsPinned = false;
            if (archivedLoaded.value) {
                archivedConversations.value.unshift(conv);
            }
        } else {
            // 正在取消归档 → 移出归档列表，回到普通列表
            archivedConversations.value = archivedConversations.value.filter(c => c.Id !== conv.Id);
            conv.IsArchived = false;
            conversations.value.unshift(conv);
        }
    }
    activeMenuId.value = null;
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

const pinnedConversations = computed(() => conversations.value.filter(c => c.IsPinned));
const normalConversations = computed(() => conversations.value.filter(c => !c.IsPinned));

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

defineExpose({ loadConversations, openCreateDialog });
</script>

<template>
    <div class="aiChatConversationList" @click="closeMenu">
        <div v-if="loading" class="loading">加载中...</div>
        <div v-else class="convGroups">
            <section v-if="pinnedConversations.length > 0" class="convGroup">
                <h4 class="groupTitle" @click="pinnedExpanded = !pinnedExpanded">
                    <img class="arrow" :class="{ expanded: pinnedExpanded }" :src="foldImg" />
                    已置顶<span class="groupCount">{{ pinnedConversations.length }}</span>
                </h4>
                <div v-if="pinnedExpanded" class="groupItems">
                    <AiChatConversationListItem
                        v-for="c in pinnedConversations" :key="c.Id"
                        :conversation="c"
                        :active="c.Id === currentConversationId"
                        :menuOpen="activeMenuId === c.Id"
                        :instanceName="instanceName(c.AiInstanceConfigId)"
                        :modelName="modelNameOf(c)"
                        @select="selectConversation"
                        @toggleMenu="toggleMenu"
                        @togglePin="togglePin"
                        @toggleArchive="toggleArchive"
                        @delete="deleteConversation"
                    />
                </div>
            </section>
            <section class="convGroup">
                <h4 class="groupTitle" @click="normalExpanded = !normalExpanded">
                    <img class="arrow" :class="{ expanded: normalExpanded }" :src="foldImg" />
                    对话<span class="groupCount">{{ normalConversations.length }}</span>
                </h4>
                <div v-if="normalExpanded" class="groupItems">
                    <AiChatConversationListItem
                        v-for="c in normalConversations" :key="c.Id"
                        :conversation="c"
                        :active="c.Id === currentConversationId"
                        :menuOpen="activeMenuId === c.Id"
                        :instanceName="instanceName(c.AiInstanceConfigId)"
                        :modelName="modelNameOf(c)"
                        @select="selectConversation"
                        @toggleMenu="toggleMenu"
                        @togglePin="togglePin"
                        @toggleArchive="toggleArchive"
                        @delete="deleteConversation"
                    />
                </div>
            </section>
            <section class="convGroup">
                <h4 class="groupTitle" @click="toggleArchivedExpanded">
                    <img class="arrow" :class="{ expanded: archivedExpanded }" :src="foldImg" />
                    已归档<span v-if="archivedLoaded" class="groupCount">{{ archivedConversations.length }}</span>
                    <span v-if="archivedLoading" class="groupLoading">加载中...</span>
                </h4>
                <div v-if="archivedExpanded" class="groupItems">
                    <AiChatConversationListItem
                        v-for="c in archivedConversations" :key="c.Id"
                        :conversation="c"
                        :active="c.Id === currentConversationId"
                        :menuOpen="activeMenuId === c.Id"
                        :instanceName="instanceName(c.AiInstanceConfigId)"
                        :modelName="modelNameOf(c)"
                        @select="selectConversation"
                        @toggleMenu="toggleMenu"
                        @togglePin="togglePin"
                        @toggleArchive="toggleArchive"
                        @delete="deleteConversation"
                    />
                    <div v-if="archivedLoaded && archivedConversations.length === 0" class="empty">
                        暂无归档对话
                    </div>
                </div>
            </section>
            <div v-if="conversations.length === 0 && !instancesLoading && instances.length === 0" class="empty">
                你暂无可用的 AI 实例，无法创建对话，请联系管理员
            </div>
            <div v-else-if="conversations.length === 0" class="empty">
                暂无对话，点击上方实例栏右侧的「新建对话」图标开始
            </div>
        </div>
        <Teleport to="body">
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
        </Teleport>
    </div>
</template>

<style lang="scss" scoped>
.aiChatConversationList {
    display: flex;
    flex-direction: column;
    height: 100%;
    position: relative;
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
.convGroups {
    flex: 1;
    overflow-y: auto;
}
.convGroup {
    border-top: 1px solid #eee;
    .groupTitle {
        margin: 0;
        padding: 8px 12px;
        font-size: 14px;
        font-weight: normal;
        color: #999;
        cursor: pointer;
        user-select: none;
        display: flex;
        align-items: center;
        gap: 4px;
        position: sticky;
        top: 0;
        background: #fff;
        z-index: 1;
        &:hover {
            color: #333;
        }
        .arrow {
            height: 12px;
            transform: rotate(-90deg);
            transition: 0.3s;
            &.expanded {
                transform: rotate(0deg);
            }
        }
        .groupCount {
            color: #999;
            &::before {
                content: '（';
            }
            &::after {
                content: '）';
            }
        }
        .groupLoading {
            color: #999;
            margin-left: auto;
            font-size: 11px;
        }
    }
}
.loading, .empty {
    padding: 16px;
    text-align: center;
    color: #999;
    font-size: 14px;
}
</style>
