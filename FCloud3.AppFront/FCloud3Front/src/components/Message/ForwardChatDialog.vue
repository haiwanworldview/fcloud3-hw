<template>
<Teleport to="body">
    <div class="forwardMask" @click.self="close">
        <div class="forwardDialog">
            <div class="dialogHead">
                <div>
                    <div class="dialogTitle">转发聊天记录</div>
                    <div class="dialogSubtitle">{{ contextTitle }}</div>
                </div>
                <button class="dialogClose" :disabled="submitting" @click="close">×</button>
            </div>

            <div v-if="successText" class="successBody">
                <div class="successIcon">✓</div>
                <div class="successTitle">{{ successText }}</div>
                <div class="successDetail">消息上将标注：本消息转发自 {{ successFrom }}</div>
                <button class="doneBtn" @click="close">完成</button>
            </div>

            <template v-else>
                <div class="dialogBody">
                    <div class="targetTabs">
                        <button :class="{ active: tab === 'private' }" @click="selectTab('private')">
                            私聊（{{ conversations.length }}）
                        </button>
                        <button :class="{ active: tab === 'group' }" @click="selectTab('group')">
                            群聊（{{ groups.length }}）
                        </button>
                    </div>
                    <input v-model="keyword" class="targetSearch" placeholder="搜索用户或用户组名称"/>

                    <div v-if="loading" class="targetHint">正在加载可转发目标…</div>
                    <div v-else-if="tab === 'private'" class="targetList">
                        <div class="directUserBox">
                            <input v-model="directUserQuery" class="targetSearch" placeholder="输入用户ID或用户名，直接转发给未聊过的用户"
                                @keyup.enter="findDirectUser"/>
                            <button class="directUserBtn" :disabled="directLoading || !directUserQuery.trim()" @click="findDirectUser">
                                {{ directLoading ? '查找中…' : '查找' }}
                            </button>
                        </div>
                        <div v-if="directUserError" class="directUserError">{{ directUserError }}</div>
                        <button
                            v-for="c in filteredConversations"
                            :key="`p-${c.UserId}`"
                            class="targetItem"
                            :class="{ selected: isSelected(ChatForwardTargetKind.Private, c.UserId) }"
                            @click="selectTarget(ChatForwardTargetKind.Private, c.UserId, c.UserName, c.Avatar)"
                        >
                            <img class="targetAvatar" :src="c.Avatar || userDefaultAvatar" :alt="c.UserName + ' 头像'"/>
                            <span class="targetInfo">
                                <strong>{{ c.UserName }}</strong>
                                <small>{{ c.LastContent || '暂无消息' }}</small>
                            </span>
                            <span class="targetCheck">{{ isSelected(ChatForwardTargetKind.Private, c.UserId) ? '已选择' : '选择' }}</span>
                        </button>
                        <div v-if="filteredConversations.length === 0" class="targetHint">
                            {{ conversations.length === 0 ? '暂无已有私聊，请先在私聊页面发起会话' : '没有匹配的私聊对象' }}
                        </div>
                    </div>
                    <div v-else class="targetList">
                        <button
                            v-for="g in filteredGroups"
                            :key="`g-${g.GroupId}`"
                            class="targetItem"
                            :class="{ selected: isSelected(ChatForwardTargetKind.Group, g.GroupId) }"
                            @click="selectTarget(ChatForwardTargetKind.Group, g.GroupId, g.Name, g.Avatar || '')"
                        >
                            <img v-if="g.Avatar" class="targetAvatar" :src="g.Avatar" :alt="g.Name + ' 头像'"/>
                            <span v-else class="targetAvatar targetAvatarText">{{ g.Name.slice(0, 1) }}</span>
                            <span class="targetInfo">
                                <strong>{{ g.Name }}</strong>
                                <small>{{ g.MemberCount }} 名成员{{ g.LastMessage ? ` · ${g.LastMessage}` : '' }}</small>
                            </span>
                            <span class="targetCheck">{{ isSelected(ChatForwardTargetKind.Group, g.GroupId) ? '已选择' : '选择' }}</span>
                        </button>
                        <div v-if="filteredGroups.length === 0" class="targetHint">
                            {{ groups.length === 0 ? '暂无其他可转发用户组' : '没有匹配的用户组' }}
                        </div>
                    </div>

                    <div v-if="errorText" class="errorText">{{ errorText }}</div>
                </div>

                <div class="dialogFoot">
                    <div class="selectedSummary">
                        <span v-if="selectedTarget">将转发至：{{ selectedTarget.name }}</span>
                        <span v-else>请选择转发目标</span>
                    </div>
                    <button class="cancelBtn" :disabled="submitting" @click="close">取消</button>
                    <button class="submitBtn" :disabled="submitting || !selectedTarget" @click="submit">
                        {{ submitting ? '转发中…' : '确认转发' }}
                    </button>
                </div>
            </template>
        </div>
    </div>
</Teleport>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { injectApi } from '@/provides';
import { ChatConversation } from '@/models/messages/chat';
import { GroupChatGroupItem } from '@/models/messages/groupChat';
import { ChatForwardTargetKind } from '@/models/messages/chatForward';
import { userDefaultAvatar } from '@/models/files/material';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';

const props = defineProps<{
    sourceKind:number
    sourceMessageId:number
    contextTitle:string
    excludeUserId?:number
    excludeGroupId?:number
}>()
const emit = defineEmits<{
    (e:'close'):void
}>()
const api = injectApi()
const idenStore = useIdentityInfoStore()

const tab = ref<'private' | 'group'>('private')
const keyword = ref('')
const loading = ref(false)
const submitting = ref(false)
const conversations = ref<ChatConversation[]>([])
const groups = ref<GroupChatGroupItem[]>([])
const errorText = ref('')
const successText = ref('')
const successFrom = ref('')
const selectedTarget = ref<{ kind:number; id:number; name:string; avatar:string } | null>(null)
const directUserQuery = ref('')
const directUserError = ref('')
const directLoading = ref(false)

const filteredConversations = computed(() => {
    const key = keyword.value.trim().toLowerCase()
    return conversations.value
        .filter(x => x.UserId !== props.excludeUserId)
        .filter(x => !key || x.UserName.toLowerCase().includes(key))
})
const filteredGroups = computed(() => {
    const key = keyword.value.trim().toLowerCase()
    return groups.value
        .filter(x => x.GroupId !== props.excludeGroupId)
        .filter(x => !key || x.Name.toLowerCase().includes(key))
})

function selectTab(value:'private' | 'group') {
    tab.value = value
    selectedTarget.value = null
}
function selectTarget(kind:number, id:number, name:string, avatar:string) {
    selectedTarget.value = { kind, id, name, avatar }
}
function isSelected(kind:number, id:number) {
    return selectedTarget.value?.kind === kind && selectedTarget.value?.id === id
}
async function findDirectUser() {
    const raw = directUserQuery.value.trim()
    if(!raw || directLoading.value)
        return
    directLoading.value = true
    directUserError.value = ''
    const isId = /^\d+$/.test(raw)
    const user = isId
        ? await api.identites.user.getInfo(Number(raw))
        : await api.identites.user.getInfoByName(raw)
    directLoading.value = false
    if(!user || user.Deactivated) {
        directUserError.value = '未找到可接收消息的用户'
        return
    }
    if(user.Id === idenStore.iden.Id) {
        directUserError.value = '不能转发给自己'
        return
    }
    if(user.Id === props.excludeUserId) {
        directUserError.value = '不能转发到当前私聊会话'
        return
    }
    if(!conversations.value.some(x => x.UserId === user.Id)) {
        conversations.value.unshift({
            UserId: user.Id,
            UserName: user.Name,
            LastContent: '',
            LastTime: '',
            UnreadCount: 0,
            Pinned: false,
            Muted: false,
            Avatar: user.AvatarSrc || userDefaultAvatar
        })
    }
    keyword.value = ''
    selectTarget(ChatForwardTargetKind.Private, user.Id, user.Name, user.AvatarSrc || userDefaultAvatar)
}

async function loadTargets() {
    loading.value = true
    errorText.value = ''
    const [convRes, groupRes] = await Promise.all([
        api.messages.chat.conversations(),
        api.messages.groupChat.groups()
    ])
    conversations.value = convRes ?? []
    groups.value = groupRes ?? []
    loading.value = false
    if (filteredConversations.value.length === 0 && filteredGroups.value.length > 0)
        tab.value = 'group'
}
async function submit() {
    if (submitting.value || !selectedTarget.value)
        return
    submitting.value = true
    errorText.value = ''
    const target = selectedTarget.value
    const res = await api.messages.chatForward.forward(
        props.sourceKind, props.sourceMessageId, target.kind, target.id
    )
    submitting.value = false
    if (res) {
        successFrom.value = res.ForwardFrom
        successText.value = `已转发至 ${res.TargetName}`
        return
    }
    errorText.value = '转发失败，请稍后再试'
}
function close() {
    if (submitting.value)
        return
    emit('close')
}

onMounted(loadTargets)
</script>

<style scoped>
.forwardMask{position:fixed;left:0;right:0;top:0;bottom:0;background:#0008;z-index:2000;display:flex;align-items:center;justify-content:center;padding:18px}
.forwardDialog{width:min(560px,94vw);background:#fff;border-radius:14px;box-shadow:0 20px 50px #0003;overflow:hidden;display:flex;flex-direction:column;max-height:min(720px,92vh)}
.dialogHead{display:flex;align-items:flex-start;justify-content:space-between;gap:12px;padding:16px 20px;border-bottom:1px solid #eee}
.dialogTitle{font-size:17px;font-weight:700;color:#222}
.dialogSubtitle{margin-top:4px;color:#7b8494;font-size:12px;line-height:1.5}
.dialogClose{border:0;background:transparent;font-size:24px;line-height:1;color:#888;cursor:pointer}
.dialogBody{padding:16px 20px 8px;display:flex;flex-direction:column;gap:10px;min-height:360px}
.targetTabs{display:flex;gap:8px}
.targetTabs button{border:1px solid #dbe3ef;border-radius:999px;background:#fff;color:#475569;padding:7px 13px;font-size:13px;cursor:pointer}
.targetTabs button.active{border-color:#93c5fd;background:#eff6ff;color:#1d4ed8;font-weight:600}
.targetSearch{box-sizing:border-box;width:100%;border:1px solid #d9e0e9;border-radius:9px;padding:9px 11px;font-size:13px;outline:none}
.targetSearch:focus{border-color:#4f8cff;box-shadow:0 0 0 3px #4f8cff1a}
.targetList{display:flex;flex-direction:column;gap:6px;overflow:auto;max-height:380px;padding-right:2px}
.directUserBox{display:flex;gap:8px;padding:2px 0 4px}
.directUserBox .targetSearch{flex:1}
.directUserBtn{flex:0 0 auto;border:1px solid #bfdbfe;border-radius:9px;background:#eff6ff;color:#1d4ed8;padding:0 14px;font-size:13px;cursor:pointer}
.directUserBtn:disabled{opacity:.55;cursor:not-allowed}
.directUserError{color:#c4382f;font-size:12px;padding:2px 0 4px}
.targetItem{display:flex;align-items:center;gap:11px;width:100%;padding:9px 10px;border:1px solid transparent;border-radius:10px;background:#f8fafc;color:inherit;text-align:left;cursor:pointer}
.targetItem:hover{background:#f1f5f9}
.targetItem.selected{border-color:#93c5fd;background:#eff6ff}
.targetAvatar{flex:0 0 auto;width:38px;height:38px;border-radius:50%;object-fit:cover;background:#e2e8f0}
.targetAvatarText{display:flex;align-items:center;justify-content:center;color:#1d4ed8;font-weight:700}
.targetInfo{display:flex;flex:1;min-width:0;flex-direction:column;gap:2px}
.targetInfo strong{overflow:hidden;color:#1e293b;font-size:14px;text-overflow:ellipsis;white-space:nowrap}
.targetInfo small{overflow:hidden;color:#94a3b8;font-size:12px;text-overflow:ellipsis;white-space:nowrap}
.targetCheck{flex:0 0 auto;color:#64748b;font-size:12px}
.targetItem.selected .targetCheck{color:#1d4ed8;font-weight:600}
.targetHint{padding:28px 12px;color:#94a3b8;font-size:13px;text-align:center}
.errorText{background:#fff1f0;border:1px solid #ffd7d0;color:#c4382f;border-radius:8px;padding:8px 10px;font-size:12px}
.dialogFoot{display:flex;align-items:center;gap:10px;padding:12px 20px 16px;border-top:1px solid #f1f5f9}
.selectedSummary{flex:1;min-width:0;overflow:hidden;color:#64748b;font-size:12px;text-overflow:ellipsis;white-space:nowrap}
.cancelBtn,.submitBtn{border:0;border-radius:8px;padding:9px 18px;font-size:13px;cursor:pointer}
.cancelBtn{background:#f0f2f5;color:#555}
.submitBtn{background:#2563eb;color:#fff}
.cancelBtn:disabled,.submitBtn:disabled{opacity:.55;cursor:not-allowed}
.successBody{display:flex;align-items:center;flex-direction:column;gap:10px;padding:38px 24px 32px;text-align:center}
.successIcon{display:flex;align-items:center;justify-content:center;width:52px;height:52px;border-radius:50%;background:#ecfdf5;color:#15803d;font-size:26px;font-weight:700}
.successTitle{color:#0f172a;font-size:17px;font-weight:700}
.successDetail{color:#64748b;font-size:13px;line-height:1.6}
.doneBtn{border:0;border-radius:8px;background:#2563eb;color:#fff;padding:9px 24px;font-size:13px;cursor:pointer}
@media (max-width: 560px){
    .dialogFoot{flex-wrap:wrap}
    .selectedSummary{width:100%;flex-basis:100%}
    .targetList{max-height:44vh}
}
</style>
