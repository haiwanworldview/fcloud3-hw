<script setup lang="ts">
import { Ref, computed, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue';
import SideBar from '@/components/SideBar.vue';
import Personal from './PersonalSettings.vue';
import Loading from '@/components/Loading.vue';
import LatestWork from '@/components/LatestWork.vue';
import OpRecord from '@/components/Messages/OpRecord.vue';
import { User, UserType } from '@/models/identities/user';
import { Api } from '@/utils/com/api';
import SwitchingTabs from '@/components/SwitchingTabs.vue';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { injectApi, injectPop, injectIdentityInfoProvider } from '@/provides';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import Pop from '@/components/Pop.vue';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { storeToRefs } from 'pinia';
import { useFilesRoutesJump } from '../Files/routes/routesJump';
import { useWikiRoutesJump } from '../Wiki/routes/routesJump';
import { useFeVersionChecker } from '@/utils/feVersionCheck/feVersionCheck';
import LocalStyles from './LocalStyles.vue';
import NotFoundPage from '@/pages/NotFoundPage.vue';

const props = defineProps<{
    username?:string
}>();
const user = ref<User>();
var api:Api;
const editInfoSidebar = useTemplateRef('editInfoSidebar')
const localStylesSidebar = useTemplateRef('localStylesSidebar')
const ok = ref<boolean>(false);
const notFound = ref<boolean>(false);
const { jumpToLogin, jumpToGlobalAuthGrants } = useIdentityRoutesJump();
const { jumpToHomelessFiles } = useFilesRoutesJump();
const { jumpToMyWikisOverall } = useWikiRoutesJump()
const { checkAndPop } = useFeVersionChecker()


watch(props, _newVal=>{
    location.reload();
})

async function load(clearCache?:boolean){
    let nameChanged = false;
    //user.value可能被个人设置组件所更改，这里需要检查是否有改动，有改动就跳转去登录页面
    if(user.value){
        if(username != user.value.Name){
            nameChanged = true;
        }
        username = user.value.Name;
    }
    if(clearCache){
        idenProvider.clearCache();
        idenProvider.getIdentityInfo();
    }
    if(username){
        notFound.value = false;
        user.value = await api.identites.user.getInfoByName(username);
        if(user.value){
            ok.value = true;
        }else{
            ok.value = false;
            notFound.value = true;
        }
        if(nameChanged){
            pop.value.show("请立即使用新用户名登录",'warning')
            jumpToLogin();
        }
    }
}

let username:string|undefined;
const idenStore = useIdentityInfoStore()
const {iden} = storeToRefs(idenStore)
let pop: Ref<InstanceType<typeof Pop>>;
const idenProvider = injectIdentityInfoProvider();
onMounted(async()=>{
    checkAndPop()
    api = injectApi();
    pop = injectPop();
    username = props.username;
    if(username)
        setTitleTo(username)
    else
        setTitleTo('用户中心')
    if(!username){    
        if(iden.value.Id==0){
            pop.value.show("请登录","failed");
            jumpToLogin();
            return;
        }
        username = iden.value.Name
    }
    await load();
})
const isAdminViewer = computed(()=> iden.value.Type >= UserType.Admin)
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
    <NotFoundPage v-if="notFound" />
    <div v-else-if="ok && user && user.Deactivated && !isAdminViewer" class="deactivatedBox">
        <h2>该账户已注销</h2>
        <div class="deactivatedHint">该用户已注销，仅管理员可查看注销前的资料。</div>
    </div>
    <div v-else-if="ok && user" class="user">
        <div class="info">
            <img class="bigAvatar" :src="user?.AvatarSrc"/>
            <div class="username">{{ user?.Name }}</div>
            <div v-if="user?.Deactivated" class="deactivatedMark">该用户已注销</div>
            <div class="motto" v-if="!user?.Deactivated">{{ user?.Desc }}</div>
            <div class="settings">
                <button v-if="username==iden?.Name && !user.Deactivated" @click="editInfoSidebar?.extend">编辑信息</button>
                <button v-if="username==iden?.Name && !user.Deactivated" @click="jumpToGlobalAuthGrants">授权设置</button>
                <RouterLink v-if="iden?.Id > 0 && username != iden?.Name && !user.Deactivated" :to="{ path: '/chat', query: { userto: user.Id } }">
                    <button class="chatEntryBtn">点击私聊</button>
                </RouterLink>
                <button @click="jumpToMyWikisOverall(user.Id)" class="minor">所有词条</button>
                <button @click="jumpToHomelessFiles(user.Name)" class="minor">无归属文件</button>
                <button v-if="username==iden?.Name && !user.Deactivated" @click="localStylesSidebar?.extend" class="minor">样式设置</button>
            </div>
            <div class="settings" v-if="idenStore.isAdmin">
                <RouterLink :to="{name:'wikiSelectedList'}">
                    <button class="minor">本站精选词条</button>
                </RouterLink>
                <RouterLink :to="{name:'aiInstanceAll'}">
                    <button class="minor">本站AI实例</button>
                </RouterLink>
            </div>
        </div>
        <SwitchingTabs style="width: 300px;height: 400px;" :texts="['最新作品','最近动态','自荐']">
            <div><LatestWork :uid="user.Id" :noWrap="true"></LatestWork></div>
            <OpRecord :user="user.Id"></OpRecord>
            <div style="text-align:center">暂未开放</div>
        </SwitchingTabs>
    </div>
    <div v-else><Loading></Loading></div>
    <SideBar ref="editInfoSidebar">
        <Personal v-if="user" :user="user" @require-reload="()=>load(true)"></Personal>
    </SideBar>
    <SideBar ref="localStylesSidebar">
        <LocalStyles></LocalStyles>
    </SideBar>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.chatEntryBtn{
    padding: 6px 14px;
    border: 1px solid #2563eb;
    border-radius: 6px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    text-decoration: underline;
    text-underline-offset: 3px;
    cursor: pointer;
}
.chatEntryBtn:hover{
    border-color: #1d4ed8;
    background: #1d4ed8;
}
.info .settings{
    margin-top: 20px;
    display: flex;
    flex-wrap: wrap;
    gap: 2px;
    justify-content: center;
}
.info .motto{
    color:#aaa;
    max-width: 300px;
    text-align: center;
    word-break: break-all;
    white-space: pre-wrap;
}
.info .username{
    font-size: 30px;
    margin-top: 20px;
    color:#444
}
.info{
    display: flex;
    flex-direction: column;
    align-items: center;
    margin: 20px;
}

.user{
    display: flex;
    flex-direction: row;
    flex-wrap: wrap;
    justify-content: space-between;
    align-items: start;
    padding-top: 20px;
    box-sizing: border-box;
    height: globalValues.$body-height;
    overflow-y: scroll;
}
.user>*{
    flex-grow: 1;
}
.deactivatedMark{
    font-size: 12px;
    color: #b91c1c;
    background-color: #fef2f2;
    border: 1px solid #fecaca;
    border-radius: 4px;
    padding: 1px 8px;
    margin-top: 6px;
}
.pageNotFound{
    height: globalValues.$body-height;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    text-align: center;
    h1{
        font-size: 28px;
        margin: 0 0 12px;
        color: #475569;
    }
    .pageNotFoundHint{
        color: #94a3b8;
        font-size: 15px;
        margin-bottom: 14px;
    }
    .pageNotFoundLink{
        color: #409eff;
        font-size: 14px;
    }
}
.deactivatedBox{
    height: globalValues.$body-height;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    text-align: center;
    h2{
        margin: 0 0 12px;
        font-size: 26px;
        color: #475569;
    }
    .deactivatedHint{
        color: #94a3b8;
        font-size: 14px;
    }
    .deactivatedBtns{
        margin-top: 18px;
    }
}
</style>