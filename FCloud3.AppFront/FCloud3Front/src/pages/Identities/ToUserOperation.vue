<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { Api } from '@/utils/com/api';
import { UserIndexItem, UserType } from '@/models/identities/user';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { storeToRefs } from 'pinia';
import { useIdentityRoutesJump } from './routes/routesJump';

const props = defineProps<{
    user:UserIndexItem
}>();

const {iden} = storeToRefs(useIdentityInfoStore())
const selectedType = ref<UserType>(props.user.TypeEnum);
const isSuperAdmin = computed(()=> (iden.value.Type ?? 0) >= UserType.SuperAdmin)
const isStationMaster = computed(()=> (iden.value.Type ?? 0) >= UserType.StationMaster)
const targetIsStationMaster = computed(()=> props.user.TypeEnum >= UserType.StationMaster)
const isSelf = computed(()=> props.user.Id === iden.value.Id)
const canChangeType = computed(()=> iden.value.Type >= UserType.Admin && !props.user.Deleted
    && !(isStationMaster.value && isSelf.value)
    && (isStationMaster.value || !targetIsStationMaster.value))
async function setType(){
    const resp = await api.identites.user.setUserType(props.user.Id, selectedType.value);
    if(resp){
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
                <option v-if="isStationMaster" :value="UserType.StationMaster">站长</option>
            </select>
            <button @click="setType">确定</button>
        </div>
        <div v-else-if="isStationMaster && isSelf && !user.Deleted" class="deactivatedTip">站长不能更改自己的等级</div>
        <div v-else-if="targetIsStationMaster && !user.Deleted" class="deactivatedTip">站长等级只能由站长调整</div>
        <div v-if="isSuperAdmin && !user.Deleted && !targetIsStationMaster">
            <input v-model="resetPwdTo" placeholder="新密码" type="password" autocomplete="new-password"/><br/>
            <button @click="resetPwd">确认重置密码</button>
        </div>
        <div v-else-if="isSuperAdmin && targetIsStationMaster" class="deactivatedTip">站长的密码已锁定，不能更改</div>
        <div>
            私聊功能暂未开发，若有需要请在其任意作品评论区留下qq号等联系方式
        </div>
    </div>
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
</style>