<script setup lang="ts">
import { onMounted, onUnmounted, ref, computed } from 'vue';
import { injectApi, injectPop } from '@/provides';
import { useRouter, useRoute } from 'vue-router';
import Loading from '@/components/Loading.vue';
import type { AiInstanceConfigEditModel } from '@/models/ai/aiInstanceConfig';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';

const props = defineProps<{
    instanceId?: string
}>();

const api = injectApi();
const pop = injectPop();
const router = useRouter();
const route = useRoute();

const isCreate = computed(() => !props.instanceId || props.instanceId === '0');
const pageTitle = computed(() => isCreate.value ? '新建 AI 实例' : '编辑 AI 实例');

const loadComplete = ref(false);
const availableModels = ref<string[]>([]);
const loadingModels = ref(false);
const apiKeySet = ref(false);

const config = ref<AiInstanceConfigEditModel>({
    Id: 0,
    GroupId: 0,
    InstanceName: '',
    ApiBaseUrl: '',
    ApiKey: '',
    DefaultModelName: '',
    AvailableModels: [],
    SystemPrompt: '',
    Enabled: true,
    DefaultDirId: 0,
    MaxContextMessages: 50,
    DailyTokenLimit: 0,
    MonthlyTokenLimit: 0,
    SelectionHeadTruncateChars: 100,
    SelectionTailTruncateChars: 30
});

const apiKeyPlaceholder = computed(() =>
    isCreate.value ? 'sk-...' : (apiKeySet.value ? '已设置，留空表示不修改' : '未设置')
);

const modelOptions = computed(() => {
    const opts = new Set(config.value.AvailableModels);
    if (config.value.DefaultModelName) {
        opts.add(config.value.DefaultModelName);
    }
    return Array.from(opts);
});

// 勾选列表：供应商获取到的完整列表 ∪ 已保存的勾选结果（避免供应商下架后已选项消失）
const modelChecklist = computed(() => {
    const opts = new Set(availableModels.value);
    for (const m of config.value.AvailableModels) {
        opts.add(m);
    }
    return Array.from(opts);
});

async function load() {
    const queryGroupId = parseInt(route.query.groupId as string, 10);
    if (isCreate.value) {
        if (!queryGroupId) {
            pop.value.show('缺少团体 ID，无法新建实例', 'failed');
            return;
        }
        config.value.GroupId = queryGroupId;
        loadComplete.value = true;
        return;
    }

    const instanceId = parseInt(props.instanceId!, 10);
    if (!instanceId) {
        pop.value.show('实例 ID 无效', 'failed');
        return;
    }

    const existing = await api.ai.instanceConfig.get(instanceId);
    if (existing) {
        apiKeySet.value = existing.ApiKeySet;
        config.value = {
            ...config.value,
            Id: existing.Id,
            GroupId: existing.GroupId,
            InstanceName: existing.InstanceName || '',
            ApiBaseUrl: existing.ApiBaseUrl || '',
            ApiKey: '',
            DefaultModelName: existing.DefaultModelName || '',
            AvailableModels: existing.AvailableModels || [],
            SystemPrompt: existing.SystemPrompt || '',
            Enabled: existing.Enabled,
            DefaultDirId: existing.DefaultDirId,
            MaxContextMessages: existing.MaxContextMessages,
            DailyTokenLimit: existing.DailyTokenLimit,
            MonthlyTokenLimit: existing.MonthlyTokenLimit,
            SelectionHeadTruncateChars: existing.SelectionHeadTruncateChars,
            SelectionTailTruncateChars: existing.SelectionTailTruncateChars
        };
        await loadModels();
    }
    loadComplete.value = true;
}

async function loadModels() {
    const hasInputKey = !!config.value.ApiKey;
    if (!config.value.ApiBaseUrl) {
        pop.value.show('请先填写 API 地址', 'warning');
        return;
    }
    if (!hasInputKey && isCreate.value) {
        pop.value.show('请先填写 API Key', 'warning');
        return;
    }
    loadingModels.value = true;
    const instanceId = isCreate.value ? undefined : parseInt(props.instanceId!, 10);
    const res = await api.ai.instanceConfig.getAvailableModels(
        config.value.ApiBaseUrl,
        config.value.ApiKey ?? '',
        instanceId
    );
    loadingModels.value = false;
    if (res) {
        availableModels.value = res.Models;
        if (availableModels.value.length === 0) {
            pop.value.show('未获取到可用模型', 'warning');
        }
    } else {
        pop.value.show('获取模型列表失败', 'failed');
    }
}

async function save() {
    const head = config.value.SelectionHeadTruncateChars;
    const tail = config.value.SelectionTailTruncateChars;
    if (head < 0 || tail < 0 || (head === 0) !== (tail === 0)) {
        pop.value.show('选区头部/尾部截断字符数必须同时为 0（不截断）或同时为正数', 'warning');
        return;
    }
    const ok = await api.ai.instanceConfig.set(config.value);
    if (ok) {
        router.back();
    }
}

async function del() {
    if (!window.confirm('删除后将无法查看调用历史和统计用量，如需停用，建议仅取消“是否启用”，便于查询历史。确定要删除该实例吗？')) {
        return;
    }
    const ok = await api.ai.instanceConfig.del(parseInt(props.instanceId!, 10), config.value.GroupId);
    if (ok) {
        router.back();
    }
}

onMounted(() => {
    setTitleTo(pageTitle.value);
    load();
});
onUnmounted(() => {
    recoverTitle();
});
</script>

<template>
    <div v-if="loadComplete" class="aiInstanceEditPage">
        <h1>{{ pageTitle }}</h1>
        <div style="overflow-x: auto;">
        <table><tbody>
            <tr>
                <td style="min-width: 160px;">实例名称</td>
                <td style="min-width: 260px;"><input v-model="config.InstanceName" placeholder="如：GPT-4o 生产环境"/></td>
            </tr>
            <tr>
                <td>API 地址</td>
                <td><input v-model="config.ApiBaseUrl" placeholder="https://api.example.com/v1"/></td>
            </tr>
            <tr>
                <td>
                    API Key
                    <div class="small-desc">本系统对其安全加密存储<br/>为防止泄露，设置后将无法再获取</div>
                </td>
                <td><input v-model="config.ApiKey" :placeholder="apiKeyPlaceholder"/></td>
            </tr>
            <tr>
                <td>
                    可用模型
                    <div class="small-desc">获取供应商完整列表后<br/>勾选允许使用的模型</div>
                </td>
                <td>
                    <button class="lite" :disabled="loadingModels" @click="loadModels">
                        {{ loadingModels ? '获取中...' : '获取模型列表' }}
                    </button>
                    <div v-if="modelChecklist.length > 0" class="modelChecklist">
                        <label v-for="m in modelChecklist" :key="m">
                            <input type="checkbox" :value="m" v-model="config.AvailableModels"/>
                            {{ m }}
                        </label>
                    </div>
                    <div v-else class="small-desc">尚未获取模型列表</div>
                </td>
            </tr>
            <tr>
                <td>
                    默认模型名
                    <div class="small-desc">新建对话时下拉框默认值<br/>只能从勾选的可用模型中选择</div>
                </td>
                <td>
                    <select v-model="config.DefaultModelName">
                        <option value="" disabled>请选择模型</option>
                        <option v-for="m in modelOptions" :key="m" :value="m">{{ m }}</option>
                    </select>
                </td>
            </tr>
            <tr>
                <td>
                    初始提示词
                    <div class="small-desc">将拼接到系统提示词后（可选）</div>
                </td>
                <td><textarea v-model="config.SystemPrompt" rows="6" placeholder="向 AI 描述回答要求..."></textarea></td>
            </tr>
            <!--<tr>
                <td>默认目录 ID</td>
                <td><input v-model.number="config.DefaultDirId" type="number"/></td>
            </tr>-->
            <tr>
                <td>
                    最大上下文消息数
                    <div class="small-desc">设 0 表示不限</div>
                </td>
                <td><input v-model.number="config.MaxContextMessages" type="number"/></td>
            </tr>
            <tr>
                <td>
                    每日 Token 限额
                    <div class="small-desc">设 0 表示不限</div>
                </td>
                <td><input v-model.number="config.DailyTokenLimit" type="number"/></td>
            </tr>
            <tr>
                <td>
                    每月 Token 限额
                    <div class="small-desc">设 0 表示不限</div>
                </td>
                <td><input v-model.number="config.MonthlyTokenLimit" type="number"/></td>
            </tr>
            <tr>
                <td>
                    选区头部截断字符数
                    <div class="small-desc">用户可在词条中选中文本，再向 AI 提问。此处的设置用于避免选区过长引起过多费用，选区超长则取头部指定数量字符，中间以「...」连接尾部片段</div>
                </td>
                <td><input v-model.number="config.SelectionHeadTruncateChars" type="number" min="0"/></td>
            </tr>
            <tr>
                <td>
                    选区尾部截断字符数
                    <div class="small-desc">须与头部同时为 0（不截断）或同时为正数，最终提供给 AI 的是“&lt;头部字符数&gt;...&lt;尾部字符数&gt;”</div>
                </td>
                <td><input v-model.number="config.SelectionTailTruncateChars" type="number" min="0"/></td>
            </tr>
            <tr>
                <td>是否启用</td>
                <td><input type="checkbox" v-model="config.Enabled"/></td>
            </tr>
            <tr>
                <td colspan="2">
                    <button @click="save">保存</button>
                </td>
            </tr>
            <tr v-if="!isCreate" class="deleteRow">
                <td colspan="2">
                    <button class="lite" @click="del">删除实例</button>
                </td>
            </tr>
        </tbody></table></div>
    </div>
    <Loading v-else></Loading>
</template>

<style lang="scss" scoped>
.aiInstanceEditPage {
    max-width: 700px;
    margin: auto;
}
h1 {
    font-size: 20px;
    margin-bottom: 12px;
}
table {
    width: 100%;
    margin-bottom: 100px;
}
.deleteRow td {
    padding: 30px;
}
input, textarea, select {
    margin-left: 0px;
    margin-right: 0px;
    width: 100%;
    box-sizing: border-box;
    resize: none;
    padding: 3px;
}
.modelChecklist {
    margin-top: 6px;
    max-height: 200px;
    overflow-y: auto;
    border: 1px solid #ddd;
    border-radius: 4px;
    padding: 4px 8px;
    display: flex;
    flex-direction: column;
    label {
        display: flex;
        align-items: center;
        gap: 6px;
        padding: 2px 0;
        font-size: 13px;
        word-break: break-all;
    }
    input[type="checkbox"] {
        width: auto;
        flex-shrink: 0;
    }
}
button {
    width: 100%;
}
.small-desc{
    margin-top: 3px;
    font-size: 12px;
    color: #999
}
</style>
