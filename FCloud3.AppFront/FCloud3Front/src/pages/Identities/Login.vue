<script setup lang="ts">
import { computed, inject, onMounted, onUnmounted, ref,Ref } from 'vue';
import { HttpClient} from '@/utils/com/httpClient';
import { IdentityInfoProvider, useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { userTypeText } from '@/models/identities/user';
import Pop from '@/components/Pop.vue'
import { Api } from '@/utils/com/api';
import { injectIdentityInfoProvider } from '@/provides';
import { useRouter } from 'vue-router';
import { useIdentityRoutesJump } from './routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { storeToRefs } from 'pinia';
import { saveLocalConfig, readLocalConfig } from '@/utils/localConfig/localConfig';
import { useNotifCountStore } from '@/utils/globalStores/notifCount';
import { authConfigDefault, AuthLocalConfig } from '@/utils/localConfig/models/auth';
import { guideInfo } from '@/utils/guideInfo';
import { useFeVersionChecker } from '@/utils/feVersionCheck/feVersionCheck';
import { requestHumanVerification } from '@/utils/humanVerificationGate';

const props = defineProps<{
    backAfterSuccess:string
}>();
const { checkAndPop } = useFeVersionChecker()

const userName = ref<string>("")
const password = ref<string>("")
const useAltLogin = ref<boolean>(false)
const needExpire = ref<number>(72);
const setExpire = ref<boolean>(false);
const failedGuide = ref<string>();
var identityInfoProvider:IdentityInfoProvider;
const {iden} = storeToRefs(useIdentityInfoStore())
var httpClient:HttpClient;
var api:Api;
var pop:Ref<InstanceType<typeof Pop>>
const router = useRouter();
const { jumpToRegister } = useIdentityRoutesJump();
const notifCountStore = useNotifCountStore()
let actionTicket = '';
let actionTicketAt = 0;
async function prepareVerification() {
    try {
        actionTicket = await requestHumanVerification('登录');
        actionTicketAt = Date.now();
    }
    catch {}
}
async function ensureActionTicket() {
    if (actionTicket && Date.now() - actionTicketAt < 4 * 60 * 1000)
        return actionTicket;
    actionTicket = await requestHumanVerification('登录');
    actionTicketAt = Date.now();
    return actionTicket;
}

function resolveBackPath(raw?:string):string|undefined {
    if(!raw)
        return undefined;
    const path = raw.trim();
    if(!path.startsWith('/') || path.startsWith('//'))
        return undefined;
    try {
        const resolved = router.resolve(path);
        if(resolved.name === 'login' || resolved.matched.length === 0)
            return undefined;
    } catch {
        return undefined;
    }
    return path;
}

async function Login(){
    const identifier = userName.value.trim()
    if(!identifier){
        pop.value.show('请输入用户名、用户ID或邮箱', 'failed')
        return
    }
    if(useAltLogin.value && !/^\d+$/.test(identifier) && !identifier.includes('@')){
        pop.value.show('已勾选ID/邮箱登录，请输入用户ID或邮箱', 'failed')
        return
    }
    authLocalConfig.expireHours = needExpire.value;
    saveLocalConfig(authLocalConfig);
    let verificationTicket:string;
    try {
        verificationTicket = await ensureActionTicket();
    }
    catch {
        return;
    }
    actionTicket = '';
    actionTicketAt = 0;
    const token = await api.identites.auth.login({
        userName:identifier,
        password:password.value,
        expHours:needExpire.value,
        humanVerificationTicket:verificationTicket
    })
    if (token) {
        httpClient.setToken(token);
        identityInfoProvider.clearCache();
        await identityInfoProvider.getIdentityInfo(true);
        notifCountStore.enforceRefresh();//立即重新获取消息个数
        const backPath = resolveBackPath(props.backAfterSuccess);
        router.push(backPath ?? "/")
    }else{
        const way = guideInfo.resetPassword || "请联系管理员重置"
        failedGuide.value = "如果忘记密码，" + way
    }
};
async function Logout() {
    httpClient.clearToken();
    identityInfoProvider.clearCache();
    pop.value.show("已经成功退出登录","success");
    notifCountStore.enforceRefresh()
}

const leftTimeDisplay = computed<string>(()=>{
    if(!iden){
        return '0小时';
    }
    const hours = iden.value.LeftHours;
    if(hours>72){
        return Math.round(hours/24)+'天';
    }
    return hours+'小时';
})

function handlePwdKeyDown(e:KeyboardEvent){
    if(e.key=="Enter"){
        Login()
    }
}

let authLocalConfig:AuthLocalConfig = authConfigDefault();
onMounted(async()=>{
    checkAndPop()
    setTitleTo('登录')
    pop = inject('pop') as Ref<InstanceType<typeof Pop>>
    httpClient = inject('http') as HttpClient;
    api = inject('api') as Api;
    identityInfoProvider = injectIdentityInfoProvider();
    authLocalConfig = (readLocalConfig('auth') || authConfigDefault()) as AuthLocalConfig;
    needExpire.value = authLocalConfig.expireHours || 72;
    await identityInfoProvider.getIdentityInfo(true);
    void prepareVerification();
})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
    <div>
        <h1>登录</h1>
    </div>
    <div>
        <table><tbody>
            <tr class="altModeRow">
                <td><input id="altLogin" v-model="useAltLogin" type="checkbox"/></td>
                <td><label for="altLogin">使用用户ID或邮箱登录</label></td>
            </tr>
            <tr>
                <td>{{ useAltLogin ? '账号' : '昵称' }}</td>
                <td>
                    <input v-model="userName" type="text" :placeholder="useAltLogin ? '用户ID或邮箱' : '用户名'"/>
                </td>
            </tr>
            <tr>
                <td>密码</td>
                <td>
                    <input v-model="password" type="password" @keydown="handlePwdKeyDown"/>
                </td>
            </tr>
        </tbody></table>
        <div class="login">
            <button @click="Login" class="confirm">登&nbsp;录</button>
            <span class="sep">|</span>
            <a class="qqLogin" href="http://hwr.whjmctshb.com/#/qq/login/" target="_blank" rel="noopener noreferrer">
                <img src="/login_230X48.png" alt="QQ登录">
            </a>
        </div>
        <div class="forgotRow">
            <button class="forgotBtn" @click="router.push('/ForgotPassword')">忘记密码?</button>
        </div>
        <div class="needExpire">
            <div @click="setExpire=!setExpire" style="cursor: pointer;">选择记住本次登录的时限</div>
            <select v-show="setExpire" v-model="needExpire">
                <option :value="0.5">30分钟</option>
                <option :value="1">1小时</option>
                <option :value="2">2小时</option>
                <option :value="3">3小时</option>
                <option :value="6">6小时</option>
                <option :value="12">12小时</option>
                <option :value="24">1天</option>
                <option :value="72">3天</option>
                <option :value="168">7天</option>
                <option :value="720">1月</option>
                <option :value="8760">1年</option>
            </select>
            <div v-show="setExpire" style="color:blue">选择特定登录时间</div>
        </div>
        <div class="register" @click="jumpToRegister">
            没有账号?点我注册账号
        </div>
        <div class="guide" style="color:red" v-if="failedGuide">{{ failedGuide }}</div>
        <div class="guide" style="color:#aaa" v-else>请在较新设备上使用新版edge或chrome系浏览器以正常使用编辑功能</div>
    </div>
    <div class="loginInfo" v-if="iden">
        当前登录：
        [{{ userTypeText(iden.Type).type }}]{{ iden?.Name }}<br/>
        登录有效期：{{ leftTimeDisplay }}<br/>
        <button @click="Logout" class="logout">退出登录</button>
    </div>
    <div class="footer">
    </div>
</template>

<style scoped>
.guide{
    margin: 10px;
    text-align: center;
    border-radius: 5px;
}
table{
    margin:auto;
    background-color: transparent;
    font-size: large;
    color:gray
}
td{
    background-color: transparent;
}
input{
    background-color: #eee;
}
#altLogin{
    width: 16px;
    height: 16px;
    vertical-align: middle;
    cursor: pointer;
}
.altModeRow td:first-child{
    text-align: right;
    padding-right: 6px;
}
.altModeRow td:last-child{
    text-align: left;
    padding-left: 6px;
}
.altModeRow label{
    cursor: pointer;
    font-size: 15px;
    color: #666;
}
.needExpire{
    text-align: center;
    height: 60px;
    margin-top: 20px;
    font-size: small;
    color: #999;
    display: flex;
    justify-content: center;
    align-items: center;
    white-space: nowrap;
    flex-wrap: wrap;
}
.needExpire select{
    padding: 2px;
    margin: 2px;
    margin-left: 10px;
}
.login{
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 12px;
}
.login .sep{
    color: #cfcfcf;
    font-size: 16px;
    line-height: 1;
}
.login .qqLogin img{
    display: block;
    height: 36px;
    width: auto;
}
.forgotRow{
    text-align: center;
    margin-top: 10px;
}
.forgotBtn{
    background-color: transparent;
    color: #2563eb;
    padding: 4px 8px;
    font-size: 14px;
    cursor: pointer;
}
.forgotBtn:hover{
    text-decoration: underline;
}
button.logout{
    background-color: gray;
    color:white;
    padding: 2px;
}
.footer{
    position: fixed;
    bottom: 0px;
    left: 0px;
    right: 0px;
}
.loginInfo{
    color:gray;
    font-size:small;
    text-align: center;
    position: fixed;
    margin: 0px;
    left:20px;
    bottom: 35px;
}
.register{
    text-align: center;
    color:gray;
    margin-top: 20px;
    font-size: 16px;
    text-decoration: underline;
    cursor: pointer;
}
</style>