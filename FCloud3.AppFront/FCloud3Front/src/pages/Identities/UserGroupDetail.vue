<script setup lang="ts">
import { computed, inject, onMounted, ref, useTemplateRef, watch } from 'vue';
import { Api } from '@/utils/com/api';
import { UserGroup, UserGroupDetailResult } from '@/models/identities/userGroup';
import Loading from '@/components/Loading.vue';
import Search from '@/components/Search.vue';
import { useIdentityRoutesJump } from './routes/routesJump';
import { useAiRoutesJump } from '../Ai/routes/routesJump';
import LongPress from '@/components/LongPress.vue';
import HighRiskPassword from '@/components/HighRiskPassword.vue';

const props = defineProps<{
    id:number
}>()

const {jumpToUserCenter} = useIdentityRoutesJump();
const { jumpToAiInstanceList } = useAiRoutesJump();

//默认用户组 id 为 0；这里用 -1 表示「还没有选中任何用户组」
const isDefaultGroup = computed(() => props.id === 0);
const data = ref<UserGroupDetailResult>();
const meShowItsLabel = ref(false);
const info = ref<UserGroup>();
const groupAvatarInput = useTemplateRef('groupAvatarInput');
const groupAvatarFile = ref<File | null>(null);
const uploadingGroupAvatar = ref(false);
async function loadData(){
    if(props.id<0){return;}
    var timer = setTimeout(()=>{
        data.value = undefined;
    },500);
    var res = await api.identites.userGroup.getDetail(props.id);
    if(res){
        info.value = {
            Id:res.Id,
            Name:res.Name
        }
        data.value = res;
        meShowItsLabel.value = res.MeShowItsLabel;
        clearTimeout(timer);
    }
}
const inviteUserSearch = useTemplateRef('inviteUserSearch')
async function inviteUser(_name:string, userId:number){
    var res = await api.identites.userGroup.addUserToGroup(userId,props.id)
    if(res){
        inviteUserSearch.value?.clear();
        loadData();
        emit('needRefresh');
    }
}
async function leaveGroup() {
    var res = await api.identites.userGroup.leave(props.id);
    if(res){
        loadData();
        emit('needRefresh');
    }
}
async function dissolveGroup() {
    const verifyPwd = await highRisk.value?.requestPassword('解散用户组');
    if(!verifyPwd) return;
    var res = await api.identites.userGroup.dissolve(props.id, verifyPwd);
    if(res){
        emit('dissolved');
    }
}
function onGroupAvatarChange() {
    const input = groupAvatarInput.value;
    groupAvatarFile.value = input?.files?.[0] ?? null;
}
async function uploadGroupAvatar() {
    if (!groupAvatarFile.value) {
        return;
    }
    uploadingGroupAvatar.value = true;
    try {
        //素材名称最多 16 字，这里用短名前缀 + 时间尾数，避免超长被拒
        const materialId = await api.files.material.add(
            `组头像_${Date.now().toString().slice(-9)}`,
            "",
            groupAvatarFile.value
        );
        if (!materialId) {
            return;
        }
        const res = await api.identites.userGroup.replaceAvatar(props.id, materialId);
        if (res) {
            groupAvatarFile.value = null;
            if (groupAvatarInput.value) {
                groupAvatarInput.value.value = "";
            }
            await loadData();
            emit('needRefresh');
        }
    } finally {
        uploadingGroupAvatar.value = false;
    }
}
async function editInfo() {
    if(!info.value){return;}
    var res = await api.identites.userGroup.editExe(info.value)
    if(res){
        loadData();
        emit('needRefresh');
    }
}
const highRisk = useTemplateRef<InstanceType<typeof HighRiskPassword>>('highRisk');
// 两步确认，避免误点直接交出组长
const pendingTransferId = ref<number|null>(null);
async function transferOwner(member:{Id:number, Name:string}) {
    if(pendingTransferId.value !== member.Id){
        pendingTransferId.value = member.Id;
        return;
    }
    const verifyPwd = await highRisk.value?.requestPassword('转移用户组');
    pendingTransferId.value = null;
    if(!verifyPwd) return;
    const res = await api.identites.userGroup.transferOwner(props.id, member.Id, verifyPwd);
    pendingTransferId.value = null;
    if(res){
        await loadData();
        emit('needRefresh');
    }
}
async function removeUser(userId:number) {
    const res = await api.identites.userGroup.removeUserFromGroup(userId, props.id);
    if(res){
        loadData();
        emit('needRefresh');
    }
}
async function requestJoin(){
    const res = await api.identites.userGroup.requestJoin(props.id);
    if(res){
        await loadData();
    }
}
async function setShowLabel(e:MouseEvent) {
    e.preventDefault();
    const to = !meShowItsLabel.value;
    const res = await api.identites.userGroup.setShowLabel(props.id, to)
    if(!data.value)return;
    if(res){
        meShowItsLabel.value = to;
        data.value.MeShowItsLabel = to;
    }
}

const emit = defineEmits<{
    (e:'needRefresh'):void
    (e:'dissolved'):void
}>()
defineExpose({loadData})

var api:Api
onMounted(async()=>{
    api = inject('api') as Api;
    loadData();
})
watch(props,async ()=>{
    await loadData();
})
</script>

<template>
    <div v-if="props.id>=0" class="userGroupDetail">
        <div v-if="data" class="items">
            <div class="info">
                <div class="groupIdentity">
                    <div class="groupAvatarBig">
                        <img v-if="data.Avatar" :src="data.Avatar" :alt="data.Name + ' 头像'"/>
                        <span v-else>{{ data.Name.slice(0, 1) }}</span>
                    </div>
                    <div class="groupIdentityText">
                        <div class="name">{{ data.Name }}</div>
                        <div>组长: <RouterLink :to="`/u/${data.Owner}`">{{ data.Owner }}</RouterLink></div>
                        <div>人数: {{ data.FormalMembers.length }}</div>
                        <div v-if="data.CanEdit && !isDefaultGroup" class="groupAvatarEdit">
                            <input ref="groupAvatarInput" type="file" accept="image/*" @change="onGroupAvatarChange"/>
                            <button :disabled="!groupAvatarFile || uploadingGroupAvatar" @click="uploadGroupAvatar">
                                {{ uploadingGroupAvatar ? '上传中…' : '更换组头像' }}
                            </button>
                        </div>
                    </div>
                </div>
                <div v-if="isDefaultGroup" class="defaultGroupTip">
                    本站默认用户组：会员及以上的成员自动加入，等级低于会员自动退出；组长固定为站长，不能转让、移出成员、退出或解散。
                </div>
                <RouterLink v-if="data.IsMember" class="groupChatBtn" :to="`/GroupChat/${data.Id}`">进入组内群发</RouterLink>
                <div v-if="data.IsMember" class="showLabel">
                    <input type="checkbox" v-model="meShowItsLabel" @click="setShowLabel"> 词条中显示本组名称为头衔(词条拥有者小绿标)
                </div>
            </div>
            <div v-if="data.CanInvite" class="search">
                <Search ref="inviteUserSearch" :source="api.etc.quickSearch.userName" :allow-free-input="false" 
                    :no-result-notice="'未找到该用户'" :placeholder="'邀请用户加入'" @done="inviteUser"></Search>
            </div>
            <table><tbody>
                <tr v-if="data.Inviting && data.Inviting.length>0">
                    <td class="typeHead" :colspan="data.CanEdit?2:1">已邀请用户</td>
                </tr>
                <tr v-for="i in data.Inviting">
                    <td class="memberName" @click="jumpToUserCenter(i.Name)">{{ i.Name }}</td>
                    <td v-if="data.CanEdit"></td>
                </tr>
                <tr>
                    <td class="typeHead" :colspan="data.CanEdit?2:1">成员列表</td>
                </tr>
                <tr v-for="m in data.FormalMembers">
                    <td class="memberName" @click="jumpToUserCenter(m.Name)">
                        {{ m.Name }}
                        <span v-if="m.Id===data.OwnerId" class="ownerTag">组长</span>
                    </td>
                    <td v-if="data.CanEdit" class="toMemberOpTd">
                        <button v-if="m.Id!==data.OwnerId" class="lite" :class="{danger: pendingTransferId===m.Id}" @click="transferOwner(m)">
                            {{ pendingTransferId===m.Id ? '确认转让' : '设为组长' }}
                        </button>
                        <button v-if="m.Id!==data.OwnerId" class="lite" @click="removeUser(m.Id)">    移出本组</button>
                    </td> 
                </tr>
            </tbody></table>
            <table v-if="info && data.CanEdit">
            <thead>
                <tr><th colspan="2">编辑信息</th></tr>
            </thead>
            <tbody>
                <tr>
                    <td>名称</td>
                    <td><input v-model="info.Name"/></td>
                </tr>
                <tr>
                    <td colspan="2"><button @click="editInfo">保存</button></td>
                </tr>
                <tr>
                    <td colspan="2"><button class="minor" @click="jumpToAiInstanceList(props.id)">AI 实例配置</button></td>
                </tr>
            </tbody></table>
            <LongPress v-if="data.CanEdit && !isDefaultGroup" :reached="dissolveGroup" class="cancel">长按解散本组（需验证密码）</LongPress>
            <LongPress v-if="data.IsMember && !isDefaultGroup" :reached="leaveGroup" class="cancel">长按退出本组</LongPress>
            <div v-else-if="!data.IsMember && isDefaultGroup" class="joinHint">
                <div class="joinTip">升级为会员后会自动加入本组，无需申请</div>
            </div>
            <div v-else-if="!data.IsMember" class="joinHint">
                <div v-if="data.JoinPending" class="joinPending">已提交入组申请，请等待组长处理</div>
                <template v-else>
                    <button class="joinBtn" @click="requestJoin">申请加入本组</button>
                    <div class="joinTip">也可以联系组长直接邀请你</div>
                </template>
            </div>
        </div>
        <Loading v-else></Loading>
    </div>
    <div v-else class="userGroupDetail" style="color:#999;text-align: center;">
        请点击用户组名称查看详情
    </div>

<HighRiskPassword ref="highRisk"></HighRiskPassword>
</template>

<style scoped>
.groupIdentity{
    display: flex;
    align-items: center;
    gap: 14px;
    margin-bottom: 10px;
}
.groupAvatarBig{
    flex: 0 0 auto;
    width: 76px;
    height: 76px;
    border-radius: 50%;
    overflow: hidden;
    display: flex;
    align-items: center;
    justify-content: center;
    background: linear-gradient(135deg, #dbeafe, #bfdbfe);
    color: #1d4ed8;
    font-size: 30px;
    font-weight: 700;
    box-shadow: 0 6px 16px rgba(37, 99, 235, .14);
}
.groupAvatarBig img{
    width: 100%;
    height: 100%;
    object-fit: cover;
    display: block;
}
.groupIdentityText{
    min-width: 0;
}
.groupAvatarEdit{
    display: flex;
    align-items: center;
    gap: 8px;
    flex-wrap: wrap;
    margin-top: 8px;
    font-size: 12px;
}
.groupAvatarEdit input[type=file]{
    max-width: 210px;
    font-size: 12px;
}
.groupAvatarEdit button{
    padding: 4px 10px;
    font-size: 12px;
}
.defaultGroupTip{
    margin-top: 8px;
    font-size: 12px;
    line-height: 1.6;
    color: #64748b;
}
.groupChatBtn{
    display: inline-block;
    margin-top: 8px;
    padding: 5px 12px;
    border: 1px solid #bfdbfe;
    border-radius: 8px;
    background: #eff6ff;
    color: #1d4ed8;
    font-size: 13px;
    text-decoration: none;
}
.groupChatBtn:hover{
    border-color: #60a5fa;
    background: #dbeafe;
}
.joinHint{
    text-align: center;
    font-size: 14px;
    color: #666;
}
.joinBtn{
    padding: 4px 16px;
    border-radius: 4px;
    border: 1px solid #93c5fd;
    background-color: #eff6ff;
    color: #1d4ed8;
    cursor: pointer;
}
.joinBtn:hover{
    background-color: #dbeafe;
}
.joinPending{
    color: #b45309;
}
.joinTip{
    margin-top: 6px;
    font-size: 12px;
    color: #999;
}
.toMemberOpTd{
    width: 50px;
    white-space: nowrap;
}
.toMemberOpTd button{
    margin: 1px 0;
}
.ownerTag{
    display: inline-block;
    margin-left: 6px;
    padding: 0 6px;
    border-radius: 3px;
    background-color: #f0b429;
    color: #fff;
    font-size: 12px;
    vertical-align: middle;
}
.showLabel{
    color: #666;
    display: flex;
    align-items: center;
    justify-content: center;
}
a{
    color:black
}
.memberName{
    width: 200px;
    cursor: pointer;
    word-break: break-all;
}
.memberName:hover{
    background-color: #ccc;
    text-decoration: underline;
}
.memberName a{
    color:black;
}
.typeHead{
    background-color: #999;
    color:white;
}
.userGroupDetail{
    flex-basis: 250px;
    flex-grow: 1;
}
.items{
    display: flex;
    flex-direction: column;
    gap:10px;
    align-items: stretch;
}
.ops{
    display: flex;
    flex-direction: column;
    align-items: center;
}
.info{
    background-color: #eee;
    color:black;
    padding: 5px;
    border-radius: 5px;
}
.info>div{
    margin-bottom: 5px;
    margin-left: 10px;
}
.name{
    font-size: 20px;
    font-weight: bold;
}
</style>