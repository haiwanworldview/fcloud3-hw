<script setup lang="ts">
import { ref, onMounted, computed, watch } from 'vue';
import { injectApi } from '@/provides';
import { useAiSelectedInstanceStore } from '@/utils/globalStores/aiSelectedInstance';
import type { AiInstanceConfigSummary } from '@/models/ai/aiInstanceConfig';
import newChatIcon from '@/assets/newChat.svg';

const props = defineProps<{
    fixed?: boolean;
    modelName?: string | null;
    ready?: boolean;
}>();

const emit = defineEmits<{
    (e: 'selected', instanceId: number): void;
    (e: 'create'): void;
}>();

const api = injectApi();
const store = useAiSelectedInstanceStore();

const instances = ref<AiInstanceConfigSummary[]>([]);
const loading = ref(true);
const showSelector = ref(false);

const selectedInstance = computed(() => {
    return instances.value.find(x => x.Id === store.selectedInstanceId)
});

const displayName = computed(() => {
    if (selectedInstance.value) {
        return selectedInstance.value.InstanceName || selectedInstance.value.GroupName || '未命名实例';
    }
    return '';
});

// 无选中实例时的状态文案：实例列表为空（含持久化的选中已失效）→ 无可用实例；否则 → 未选中实例
const statusText = computed(() => {
    if (loading.value) return '加载中...';
    return instances.value.length === 0 ? '无可用实例' : '未选中实例';
});

// 优先展示对话实际使用的模型，其次实例默认模型
const displayModel = computed(() => {
    return props.modelName || selectedInstance.value?.DefaultModelName || '未设置模型';
});

onMounted(() => {
    loadInstances();
});

// 父组件确认已登录（ready 由 false 转 true）时补一次加载
watch(() => props.ready, (r) => {
    if (r) {
        loadInstances();
    }
});

async function loadInstances() {
    if (!props.ready) {
        // 未确认登录时不发请求，同时把 loading 复位，让顶栏显示“无可用实例”而不是一直“加载中...”
        loading.value = false;
        return;
    }
    loading.value = true;
    const list = await api.ai.instanceConfig.getMyAvailableInstances();
    instances.value = list || [];
    loading.value = false;

    // 持久化的实例不在可用列表中时不再清除选择，顶栏显示“无可用实例”/“未选中实例”

    // 如果只有一个可用实例，自动选中
    if (instances.value.length === 1 && !store.selectedInstanceId) {
        selectInstance(instances.value[0].Id);
    }
}

function selectInstance(id: number) {
    store.setSelectedInstanceId(id);
    showSelector.value = false;
    emit('selected', id);
}

function openSelector() {
    if (props.fixed) return;
    loadInstances();
    showSelector.value = true;
}

function closeSelector() {
    showSelector.value = false;
}

defineExpose({ openSelector, loadInstances });
</script>

<template>
    <div :class="['aiInstanceSelector', { fixed: props.fixed }]" @click="openSelector">
        <div v-if="selectedInstance" class="selectedBar">
            <div class="selectedInfo">
                <span class="groupName">{{ displayName }}</span>
                <span class="modelName">{{ displayModel }}</span>
            </div>
            <button class="newChatBtn" title="新建对话" @click.stop="emit('create')">
                <img :src="newChatIcon" alt="新建对话" />
                <div>新对话</div>
            </button>
        </div>
        <div v-else class="noSelected">
            <p>{{ statusText }}</p>
            <button v-if="!props.fixed && instances.length > 0" class="ok" @click.stop="openSelector">选择 AI 实例</button>
        </div>

        <div v-if="showSelector" class="selectorModal" @click.stop="closeSelector">
            <div class="selectorContent" @click.stop>
                <div class="selectorHeader">
                    <h3>选择 AI 实例</h3>
                    <button class="minor" @click="closeSelector">关闭</button>
                </div>
                <div v-if="loading" class="loading">加载中...</div>
                <div v-else class="instanceList">
                    <div v-if="instances.length === 0" class="empty">
                        你暂无可用的 AI 实例
                    </div>
                    <div v-for="inst in instances" :key="inst.Id"
                         :class="['instanceItem', { active: inst.Id === store.selectedInstanceId }]"
                         @click="selectInstance(inst.Id)">
                        <div class="instanceName">{{ inst.InstanceName || inst.GroupName || '未命名实例' }}</div>
                        <div class="instanceMeta">
                            <span>默认模型：{{ inst.DefaultModelName || '未设置' }}</span>
                        </div>
                        <div v-if="inst.SystemPrompt" class="systemPrompt">
                            {{ inst.SystemPrompt }}
                        </div>
                    </div>
                </div>
            </div>
        </div>
    </div>
</template>

<style lang="scss" scoped>
.aiInstanceSelector {
    padding: 12px;
    cursor: pointer;
    &.fixed {
        cursor: default;
    }
}
.selectedBar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    padding: 10px 12px;
    background: #f5f5f5;
    border-radius: 4px;
    .selectedInfo {
        display: flex;
        flex-direction: column;
        gap: 4px;
        .groupName {
            font-weight: bold;
        }
        .modelName {
            font-size: 12px;
            color: #666;
        }
    }
    .newChatBtn {
        background: none;
        border: none;
        padding: 4px;
        cursor: pointer;
        flex-shrink: 0;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        border-radius: 4px;
        img {
            width: 28px;
            height: 28px;
            display: block;
        }
        &:hover, &:active {
            filter: brightness(0.9);
        }
        div{
            font-size: 10px;
            color: #999;
            line-height: 1em;
        }
    }
}
.noSelected {
    text-align: center;
    padding: 24px;
    color: #999;
    p {
        margin-bottom: 12px;
    }
}
.selectorModal {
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
.selectorContent {
    background: white;
    border-radius: 8px;
    width: 90%;
    max-width: 500px;
    max-height: 80vh;
    display: flex;
    flex-direction: column;
}
.selectorHeader {
    padding: 16px;
    border-bottom: 1px solid #eee;
    display: flex;
    justify-content: space-between;
    align-items: center;
    h3 {
        margin: 0;
    }
}
.instanceList {
    overflow-y: auto;
    padding: 8px;
}
.instanceItem {
    padding: 12px;
    border: 1px solid #eee;
    border-radius: 4px;
    margin-bottom: 8px;
    cursor: pointer;
    &:hover, &.active {
        background: #f0f8ff;
        border-color: #4a90e2;
    }
    .instanceName {
        font-weight: bold;
        margin-bottom: 4px;
    }
    .instanceMeta {
        font-size: 12px;
        color: #666;
    }
    .systemPrompt {
        margin-top: 8px;
        font-size: 12px;
        color: #999;
        overflow: hidden;
        text-overflow: ellipsis;
        display: -webkit-box;
        -webkit-line-clamp: 2;
        line-clamp: 2;
        -webkit-box-orient: vertical;
    }
}
.loading, .empty {
    padding: 24px;
    text-align: center;
    color: #999;
}
</style>
