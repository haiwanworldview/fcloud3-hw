<script setup lang="ts">
import { onMounted, onUnmounted, ref, useTemplateRef } from 'vue';
import { injectApi } from '@/provides';
import { Api } from '@/utils/com/api';
import Index, { IndexColumn } from '@/components/Index/Index.vue';
import { IndexResult } from '@/components/Index';
import { UserIndexItem, UserType, getUserIndexItemsFromIndexResult } from '@/models/identities/user';
import SideBar from '@/components/SideBar.vue';
import ToUserOperation from './ToUserOperation.vue';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';

const columns:IndexColumn[] = [
    {
        name:"Name",
        alias:"用户名",
        canSearch:true,
        canSetOrder:true,
    },{
        name:"LastOperation",
        alias:"最后操作",
        canSearch:false,
        canSetOrder:true,
    },{
        name:"Type",
        alias:"类型",
        canSearch:false,
        canSetOrder:false,
    }
]

const users = ref<UserIndexItem[]>([]);
const index = useTemplateRef('index')
function onLoadData(res:IndexResult){
    users.value = getUserIndexItemsFromIndexResult(res);
}

const selectedUser = ref<UserIndexItem>();
const toUserOperationSidebar = useTemplateRef('toUserOperationSidebar')
function selectUser(u:UserIndexItem){
    selectedUser.value = u;
    toUserOperationSidebar.value?.extend();
}

let api:Api;
const injected = ref<boolean>(false);
onMounted(async()=>{
    setTitleTo('用户列表')
    api = injectApi();
    injected.value = true;
})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
<div class="userList">
    <Index v-if="injected" :fetch-index="api.identites.user.index" :columns="columns" @reload-data="onLoadData" ref="index">
        <tr v-for="u in users" :class="{deactivatedRow: u.Deleted}" @click="selectUser(u)">
            <td>
                <div class="nameAndAvatar">
                    <img :src="u.Avatar"/>
                    <div class="unameBox">
                        <div class="uname">
                            <span :class="{deactivatedName: u.Deleted, stationMasterName: u.TypeEnum === UserType.StationMaster}">{{ u.Name }}</span>
                            <span v-if="u.Deleted" class="deactivatedBadge">已注销</span>
                        </div>
                        <div class="uid">ID: {{ u.Id }}</div>
                    </div>
                </div>
            </td>
            <td>
                {{ u.LastOperation }}
            </td>
            <td :style="{color: u.Deleted ? '#94a3b8' : u.TypeColor}">
                {{ u.Deleted ? '原' + u.Type : u.Type }}
            </td>
        </tr>
    </Index>
    <SideBar ref="toUserOperationSidebar">
        <ToUserOperation v-if="selectedUser" :user="selectedUser" @type-changed="index?.reloadData(); toUserOperationSidebar?.fold()"></ToUserOperation>
    </SideBar>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.userList{
    box-sizing: border-box;
    padding-top: 10px;
    height: globalValues.$body-height;
    position: relative;
}
.nameAndAvatar{
    display: flex;
    gap:10px;
    justify-content: left;
    align-items: center;
    img{
        height: 25px;
        width: 25px;
        border-radius: 50%;
        object-fit: contain;
    }
}
td{
    cursor: pointer;
}
.unameBox{
    display: flex;
    flex-direction: column;
    text-align: left;
    width: 220px;
    gap: 2px;
}
.uname{
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
}
.uname{
    display: flex;
    align-items: center;
    gap: 6px;
}
.deactivatedName{
    color: #94a3b8;
}
.stationMasterName{
    color: #dc2626;
    font-weight: 600;
}
.deactivatedBadge{
    color: #dc2626;
    font-size: 12px;
    border: 1px solid #fecaca;
    background-color: #fef2f2;
    border-radius: 4px;
    padding: 0 5px;
    flex-shrink: 0;
}
.uid{
    font-size: 12px;
    color: globalValues.$slate-400;
    line-height: 1.2;
}
@media screen and (max-width: 600px){
    .unameBox{
        width: 120px;
    }
}
</style>