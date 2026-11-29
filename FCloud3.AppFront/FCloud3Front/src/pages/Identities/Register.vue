<script setup lang="ts">
import { Ref, onMounted, onUnmounted, ref } from 'vue';
import { injectApi, injectPop } from '@/provides';
import { Api } from '@/utils/com/api';
import Pop from '@/components/Pop.vue';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import Notice from '@/components/Notice.vue';
import { RouterLink } from 'vue-router';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { guideInfo } from '@/utils/guideInfo';
import { requestHumanVerification } from '@/utils/humanVerificationGate';

const { jumpToLogin } = useIdentityRoutesJump();
const userName = ref<string>("");
const password = ref<string>("");
const passwordRepeat = ref<string>("");
const inviteCode = ref<string>("");
let actionTicket = '';
let actionTicketAt = 0;
async function prepareVerification() {
    try {
        actionTicket = await requestHumanVerification('注册');
        actionTicketAt = Date.now();
    }
    catch {}
}
async function ensureActionTicket() {
    if (actionTicket && Date.now() - actionTicketAt < 4 * 60 * 1000)
        return actionTicket;
    actionTicket = await requestHumanVerification('注册');
    actionTicketAt = Date.now();
    return actionTicket;
}

async function register(){
    if(!userName.value){
        pop.value.show("用户名不能为空","failed");
        return;
    }
    if(!password.value || password.value.length <= 6){
        pop.value.show("密码过短", "failed");
        return;
    }
    if(password.value != passwordRepeat.value){
        pop.value.show("前后两次输入密码不一致", "failed");
        return;
    }
    let verificationTicket:string;
    try {
        verificationTicket = await ensureActionTicket();
    }
    catch {
        return;
    }
    actionTicket = '';
    actionTicketAt = 0;
    const res = await api.identites.user.create(userName.value, password.value, inviteCode.value.trim() || undefined, verificationTicket)
    if(res){
        jumpToLogin(false)
    }
}

let api:Api;
let pop:Ref<InstanceType<typeof Pop>>;
let applyWay = ref<string>("");
onMounted(async()=>{
    setTitleTo('注册新用户')
    api = injectApi();
    pop = injectPop();
    applyWay.value = guideInfo.applyMember || "暂不开放申请"
    void prepareVerification();
})
onUnmounted(()=>{recoverTitle()})
</script>

<template>
    <div>
        <h1>注册</h1>
    </div>
    <div>
        <table><tbody>
            <tr>
                <td>昵称</td>
                <td>
                    <input v-model="userName" type="text"/>
                </td>
            </tr>
            <tr>
                <td>密码</td>
                <td>
                    <input v-model="password" type="password" autocomplete="new-password"/>
                </td>
            </tr>
            <tr>
                <td>邀请码</td>
                <td>
                    <input v-model="inviteCode" maxlength="32" placeholder="选填"/>
                </td>
            </tr>
            <tr>
                <td>再次输入密码</td>
                <td>
                    <input v-model="passwordRepeat" type="password" autocomplete="new-password"/>
                </td>
            </tr>
        </tbody></table>
        <div class="reg">
            <button @click="register" class="confirm">注&nbsp;册</button>
            <span class="sep">|</span>
            <a class="qqLogin" href="http://hwr.whjmctshb.com/#/qq/register/" target="_blank" rel="noopener noreferrer">
                <img src="/login_qq_register_230X48.png" alt="用QQ帐号注册">
            </a>
        </div>
        <div class="login" @click="jumpToLogin()">
            已有账号?点我登录账号
        </div>
        <div class="notice">
            <Notice :type="'info'" :max-width="'300px'">
                首次使用？注册前请先查看<RouterLink :to="'/Help'" target="_blank">平台使用帮助</RouterLink>
            </Notice>
            <Notice :type="'warn'" :max-width="'300px'">
                为了确保内容合规与团队安全，未获得会员身份的新账号无权限进行实质性编辑等操作。
                编辑内容需要申请“正式成员（会员）”身份。<br/><br/>
                {{ applyWay }}
            </Notice>
        </div>
    </div>
</template>

<style scoped lang="scss">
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
.reg{
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 12px;
}
.reg .sep{
    color: #cfcfcf;
    font-size: 16px;
    line-height: 1;
}
.reg .qqLogin img{
    display: block;
    height: 36px;
    width: auto;
}
.login{
    text-align: center;
    color:gray;
    margin-top: 20px;
    font-size: 16px;
    text-decoration: underline;
    cursor: pointer;
}
.notice{
    margin-top: 50px;
    a{
        text-decoration: underline;
        font-weight: bold;
        color: white;
    }
}
</style>