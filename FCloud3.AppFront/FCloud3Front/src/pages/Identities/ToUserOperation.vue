<script setup lang="ts">
import { computed, onMounted, ref, useTemplateRef } from 'vue';
import { Api } from '@/utils/com/api';
import { UserIndexItem, UserType } from '@/models/identities/user';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { storeToRefs } from 'pinia';
import { useIdentityRoutesJump } from './routes/routesJump';
import IdentityCheckBox from '@/components/Identities/IdentityCheckBox.vue';

const props = defineProps<{
    user:UserIndexItem
}>();

const {iden} = storeToRefs(useIdentityInfoStore())
const selectedType = ref<UserType>(props.user.TypeEnum);
const isStationMaster = computed(()=> (iden.value.Type ?? 0) >= UserType.StationMaster)
const isAdmin = computed(()=> (iden.value.Type ?? 0) >= UserType.Admin)
const targetIsStationMaster = computed(()=> props.user.TypeEnum >= UserType.StationMaster)
const targetIsLockedReset = computed(()=> props.user.TypeEnum >= UserType.SuperAdmin)
const isSelf = computed(()=> props.user.Id === iden.value.Id)
const canChangeType = computed(()=> iden.value.Type >= UserType.Admin && !props.user.Deleted
    && !(isStationMaster.value && isSelf.value)
    && (isStationMaster.value || !targetIsStationMaster.value))
const identityCheckBox = useTemplateRef<InstanceType<typeof IdentityCheckBox>>('identityCheckBox')
async function checkUser(){
    const detail = await api.etc.adminQuery.user(props.user.Id)
    if(detail){
        identityCheckBox.value?.check(detail.Id, detail.Type, {
            name: detail.Name,
            levelText: detail.Level
        })
    }else{
        identityCheckBox.value?.check(props.user.Id, props.user.TypeEnum, {
            name: props.user.Name
        })
    }
}
async function setType(){
    const resp = await api.identites.user.setUserType(props.user.Id, selectedType.value);
    if(resp){
        await checkUser();
        emits('typeChanged')
    }
}

const resetPwdTo = ref("")
async function resetPwd() {
    await api.identites.user.resetPwd(props.user.Id, resetPwdTo.value);
}

let api:Api;
const ready = ref<boolean>(false);
const { jumpToUserCenter } = useIdentityRoutesJump();
onMounted(async()=>{
    api = injectApi();
    ready.value = true;
})

const emits = defineEmits<{
    (e:'typeChanged'):void
}>();
</script>

<template>
    <div v-if="ready" class="outer">
        <div>
            <img class="bigAvatar" :src="user?.Avatar"/>
            <div class="username">{{ user.Name }}</div>
            <button @click="jumpToUserCenter(user.Name)">查看其个人页面</button>
        </div>
        <div v-if="user.Deleted" class="deactivatedTip">该账户已注销，仅可查看其个人页面</div>
        <div v-if="canChangeType" style="text-align: center;">
            <select v-model="selectedType">
                <option :value="UserType.Tourist">游客</option>
                <option :value="UserType.Member">会员</option>
                <option :value="UserType.Admin">管理</option>
                <option :value="UserType.SuperAdmin">超管</option>
            </select>
            <button @click="setType">确定</button>
            <button class="checkBtn" @click="checkUser">检验等级</button>
        </div>
        <div v-else-if="isStationMaster && isSelf && !user.Deleted" class="deactivatedTip">站长不能更改自己的等级</div>
        <div v-else-if="targetIsStationMaster && !user.Deleted" class="deactivatedTip">站长等级固定为 admin，不能调整</div>
        <div v-if="isAdmin && !user.Deleted && !targetIsLockedReset">
            <input v-model="resetPwdTo" placeholder="新密码" type="password" autocomplete="new-password"/><br/>
            <button @click="resetPwd">确认重置密码</button>
        </div>
        <div v-else-if="isAdmin && targetIsLockedReset" class="deactivatedTip">超管和站长的密码不能由他人重置</div>
        <div v-if="!isSelf && !user.Deleted">
            <RouterLink :to="{ path: '/chat', query: { userto: user.Id } }">
                <button class="chatBtn">点击私聊</button>
            </RouterLink>
        </div>
    </div>
    <IdentityCheckBox ref="identityCheckBox"></IdentityCheckBox>
</template>

<style scoped>
.username{
    font-size: 20px;
    margin: 8px;
}
.outer{
    display: flex;
    flex-direction: column;
    gap:30px;
}
.outer div{
    text-align: center;
}
.deactivatedTip{
    font-size: 13px;
    color: #dc2626;
    background-color: #fef2f2;
    border: 1px solid #fecaca;
    border-radius: 4px;
    padding: 6px 8px;
    line-height: 1.4;
}
select{
    width: 150px;
}
.checkBtn{
    margin-left: 8px;
    padding: 7px 16px;
    border: 1px solid #cbd5e1;
    background-color: #f1f5f9;
    color: #334155;
    border-radius: 7px;
    font-size: 13px;
    cursor: pointer;
}
.checkBtn:hover{
    background-color: #e2e8f0;
}
.chatBtn{
    padding: 8px 18px;
    border: 1px solid #2563eb;
    border-radius: 8px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    text-decoration: underline;
    text-underline-offset: 3px;
    cursor: pointer;
}
.chatBtn:hover{
    border-color: #1d4ed8;
    background: #1d4ed8;
}
</style>