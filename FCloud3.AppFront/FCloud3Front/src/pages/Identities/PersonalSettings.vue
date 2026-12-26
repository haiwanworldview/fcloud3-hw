<script setup lang="ts">
import { onMounted, ref,Ref, useTemplateRef, watch } from 'vue';
import Pop from '@/components/Pop.vue';
import Notice from '@/components/Notice.vue';
import {User, UserType} from '@/models/identities/user';
import { Api } from '@/utils/com/api';
import SwitchingTabs from '@/components/SwitchingTabs.vue';
import { injectApi, injectHttp, injectIdentityInfoProvider, injectPop } from '@/provides';
import { random, truncate } from 'lodash-es';
import Search from '@/components/Search.vue';
import jsfd from 'js-file-download';
import { timeReadable } from '@/utils/timeStamp';
import { useNotifCountStore } from '@/utils/globalStores/notifCount';
import { useRouter } from 'vue-router';
import { useWikiRoutesJump } from '@/pages/Wiki/routes/routesJump';
import HighRiskPassword from '@/components/HighRiskPassword.vue';
import { requestHumanVerification } from '@/utils/humanVerificationGate';

const user = ref<User>();
var api:Api;
var pop:Ref<InstanceType<typeof Pop>>
const identityInfoProvider = injectIdentityInfoProvider()
const httpClient = injectHttp()
const notifCountStore = useNotifCountStore()
const router = useRouter()
const { jumpToWikiImport } = useWikiRoutesJump()
const highRisk = useTemplateRef<InstanceType<typeof HighRiskPassword>>('highRisk')

const props = defineProps<{
    user:User
}>();
watch(props, (newVal)=>{
    user.value = newVal.user;
    emailInput.value = newVal.user.Email || '';
})

const editedNameOrPwd = ref<boolean>(false)
async function editUserInfo(){
    if(user.value){
        if(user.value.Name){
            if(user.value.Pwd){
                if(!pwdRepeat.value){
                    pop.value.show("请再次输入密码", "failed");
                    return;
                }
                if(user.value.Pwd != pwdRepeat.value){
                    pop.value.show("两次密码不一致", "failed");
                    return;
                }
            }
            let verifyPwd: string | undefined = undefined;
            if (user.value.Pwd) {
                const pwdInput = await highRisk.value?.requestPassword('更改密码');
                if (!pwdInput) return;
                verifyPwd = pwdInput;
            }
            const resp = await api.identites.user.editExe(user.value, verifyPwd);
            if(resp){
                if(editedNameOrPwd.value){
                    editedNameOrPwd.value = false
                    httpClient.clearToken();
                    identityInfoProvider.clearCache();
                    notifCountStore.enforceRefresh()
                    pop.value.show("立即重新登录", "warning");
                    router.push({name:'login'})
                }
            }
        }
        else{
            pop.value.show("请填写用户名","failed");
        }
    }
}

const emailInput = ref('')
const boundEmail = ref('')
const emailCode = ref('')
const bindingEmail = ref(false)
const sendingCode = ref(false)
const codeCooldown = ref(0)
let codeCooldownTimer: number | undefined

function checkedEmail(){
    if(!user.value) return null
    const email = emailInput.value.trim()
    if(!email){
        pop.value.show('请输入邮箱', 'failed')
        return null
    }
    if(!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email) || email.length > 128){
        pop.value.show('邮箱格式不正确', 'failed')
        return null
    }
    if(email.toLowerCase() === boundEmail.value.toLowerCase()){
        pop.value.show('该邮箱已绑定到当前账号', 'info')
        return null
    }
    return email.toLowerCase()
}
function startCodeCooldown(){
    codeCooldown.value = 60
    const tick = ()=>{
        codeCooldown.value--
        if(codeCooldown.value > 0){
            codeCooldownTimer = window.setTimeout(tick, 1000)
        }
    }
    codeCooldownTimer = window.setTimeout(tick, 1000)
}
async function sendBindCode(){
    if(sendingCode.value || codeCooldown.value > 0) return
    const email = checkedEmail()
    if(!email) return
    sendingCode.value = true
    let ticket: string
    try {
        ticket = await requestHumanVerification('发送绑定邮箱验证码')
    }
    catch {
        sendingCode.value = false
        return
    }
    const ok = await api.identites.user.sendBindEmailCode(email, ticket)
    sendingCode.value = false
    if(ok){
        emailCode.value = ''
        startCodeCooldown()
    }
}
async function bindEmail(){
    if(!user.value || bindingEmail.value) return
    const email = checkedEmail()
    if(!email) return
    if(!/^\d{6}$/.test(emailCode.value.trim())){
        pop.value.show('请输入6位数字验证码', 'failed')
        return
    }
    const verifyPwd = await highRisk.value?.requestPassword(boundEmail.value ? '更换绑定邮箱' : '绑定邮箱')
    if(!verifyPwd) return
    bindingEmail.value = true
    const ok = await api.identites.user.bindEmail(email, emailCode.value.trim(), verifyPwd)
    bindingEmail.value = false
    if(ok){
        boundEmail.value = email
        emailInput.value = email
        emailCode.value = ''
        codeCooldown.value = 0
        if(codeCooldownTimer) window.clearTimeout(codeCooldownTimer)
    }
}

const emailNotifyEnabled = ref(false)
const emailNotifyDelay = ref(30)
const emailNotifySaving = ref(false)
const emailNotifyLoaded = ref(false)

async function loadEmailNotifySetting(){
    const res = await api.identites.user.getEmailNotifySetting()
    if(!res) return
    emailNotifyEnabled.value = !!res.Enabled
    emailNotifyDelay.value = res.DelayMinutes || 30
    emailNotifyLoaded.value = true
}

function toggleEmailNotify(){
    if(!emailNotifyEnabled.value && !boundEmail.value){
        pop.value.show('请先在上方绑定邮箱，再开启邮件提醒','failed')
        return
    }
    emailNotifyEnabled.value = !emailNotifyEnabled.value
}

async function saveEmailNotifySetting(){
    if(emailNotifySaving.value) return
    if(emailNotifyEnabled.value && !boundEmail.value){
        pop.value.show('请先在上方绑定邮箱，再开启邮件提醒','failed')
        return
    }
    const delay = Math.round(Number(emailNotifyDelay.value))
    if(!delay || delay < 1 || delay > 60){
        pop.value.show('提醒时效需在1到60分钟之间','failed')
        return
    }
    emailNotifyDelay.value = delay
    emailNotifySaving.value = true
    const ok = await api.identites.user.setEmailNotifySetting(emailNotifyEnabled.value, delay)
    emailNotifySaving.value = false
    if(ok){
        await loadEmailNotifySetting()
    }
}

function logout(){
    httpClient.clearToken()
    identityInfoProvider.clearCache()
    notifCountStore.enforceRefresh()
    pop.value.show('已经成功退出登录','success')
    router.push({name:'login'})
}

const forceLogoutAllDevicesLoading = ref(false)
async function forceLogoutAllDevices(){
    if(forceLogoutAllDevicesLoading.value) return
    const verifyPwd = await highRisk.value?.requestPassword('退出全部设备')
    if(!verifyPwd) return
    forceLogoutAllDevicesLoading.value = true
    const res = await api.etc.security.forceLogout(undefined, verifyPwd)
    forceLogoutAllDevicesLoading.value = false
    if(res){
        httpClient.clearToken()
        identityInfoProvider.clearCache()
        notifCountStore.enforceRefresh()
        pop.value.show('已退出全部登录设备，请重新登录','success')
        router.push({name:'login'})
    }
}

const deactivating = ref<boolean>(false)
async function deactivateAccount(){
    if(deactivating.value) return
    const verifyPwd = await highRisk.value?.requestPassword('注销账户')
    if(!verifyPwd) return
    deactivating.value = true
    const ok = await api.identites.user.deactivate(verifyPwd)
    deactivating.value = false
    if(ok){
        httpClient.clearToken()
        identityInfoProvider.clearCache()
        notifCountStore.enforceRefresh()
        pop.value.show("账户已注销，已自动退出登录","success")
        router.push({name:'login'})
    }
}

let uploadingAvatar:File|null|undefined
const avatarFileInput = useTemplateRef('avatarFileInput')
async function avatarFileInputChange(){
    if(avatarFileInput.value?.files){
        uploadingAvatar = avatarFileInput.value.files[0];
    }else{
        uploadingAvatar = undefined;
    }
}
async function uploadAvatar() {
    if(!uploadingAvatar){
        pop.value.show("请先选择文件", "failed");
        return;
    }
    if(!user.value){
        pop.value.show("请先登录", "failed");
        return;
    }
    const name = avatarMaterialName();
    if(!name){return;}
    const matId = await api.files.material.add(name, "", uploadingAvatar);
    if(matId){
        const replaceAvtResp = await api.identites.user.replaceAvatar(user.value.Id, matId);
        if(replaceAvtResp){
            emits('requireReload')
        }
    }
}
function avatarMaterialName(){
    return "头像_" + random(100000000,999999999);
}

async function setAvatarToSearchRes(_value:string, id:number) {
    if(!user.value){return;}
    const resp = await api.identites.user.replaceAvatar(user.value.Id, id);
    if(resp){
        emits('requireReload');
    }
}

const emits = defineEmits<{
    (e:'requireReload'):void
}>()

async function exportMyWikis() {
    const verifyPwd = await highRisk.value?.requestPassword('导出词条');
    if (!verifyPwd) return;
    const data = await api.split.wikiImportExport.exportMyWikis(undefined, verifyPwd)
    if(data){
        const nameTrun = truncate(user.value?.Name||'', {length:10, omission:''})
        jsfd(data, `${nameTrun}_我的词条_${timeReadable('ymdhm')}.zip`)
        pop.value.show('获取成功，已下载', 'success')
    }
}
async function exportAllWikis() {
    const verifyPwd = await highRisk.value?.requestPassword('导出词条');
    if (!verifyPwd) return;
    const data = await api.split.wikiImportExport.exportAllWikis(undefined, verifyPwd)
    if(data){
        jsfd(data, `所有词条_${timeReadable('ymdhm')}.zip`)
        pop.value.show('获取成功，已下载', 'success')
    }
}

const specifiedUrlPathNames = ref('')
async function exportSpecifiedWikis() {
    const names = specifiedUrlPathNames.value.trim()
    if(!names){
        pop.value.show('请输入要导出的词条路径名', 'warning')
        return
    }
    const verifyPwd = await highRisk.value?.requestPassword('导出词条');
    if (!verifyPwd) return;
    const data = await api.split.wikiImportExport.exportMyWikis(names, verifyPwd)
    if(data){
        const nameTrun = truncate(user.value?.Name||'', {length:10, omission:''})
        jsfd(data, `${nameTrun}_指定词条_${timeReadable('ymdhm')}.zip`)
        pop.value.show('获取成功，已下载', 'success')
    }
}
async function exportAllSpecifiedWikis() {
    const names = specifiedUrlPathNames.value.trim()
    if(!names){
        pop.value.show('请输入要导出的词条路径名', 'warning')
        return
    }
    const verifyPwd = await highRisk.value?.requestPassword('导出词条');
    if (!verifyPwd) return;
    const data = await api.split.wikiImportExport.exportAllWikis(names, verifyPwd)
    if(data){
        jsfd(data, `指定词条_${timeReadable('ymdhm')}.zip`)
        pop.value.show('获取成功，已下载', 'success')
    }
}

const pwdRepeat = ref<string>();
const myType = ref<UserType>(UserType.Tourist)
const memberApplying = ref(false)
const applyingMember = ref(false)
async function applyMember(){
    if(applyingMember.value) return
    applyingMember.value = true
    const res = await api.identites.user.requestMember()
    applyingMember.value = false
    if(res){
        memberApplying.value = true
    }
}
const isSuperAdmin = ref(false)
const allowExportAll = import.meta.env.VITE_AllowExportAllWikis === 'true'
onMounted(async()=>{
    pop = injectPop();
    api = injectApi();
    user.value = props.user
    const self = await api.identites.user.edit()
    if(self){
        boundEmail.value = self.Email || ''
        emailInput.value = boundEmail.value
    }
    await loadEmailNotifySetting()
    const info = await identityInfoProvider.getIdentityInfo()
    const type = info.Type ?? UserType.Tourist
    myType.value = type
    isSuperAdmin.value = type >= UserType.SuperAdmin
    if(type < UserType.Member){
        const state = await api.identites.user.memberApplyState()
        memberApplying.value = !!state?.Pending
    }
})
</script>

<template>
    <div v-if="user">
        <h1>编辑个人信息</h1>
        <div class="section">
            <table><tbody>
                <tr>
                    <td>昵称</td>
                    <td>
                        <input v-model="user.Name" @input="editedNameOrPwd=true"/>
                    </td>
                </tr>
                <tr>
                    <td>密码</td>
                    <td>
                        <input v-model="user.Pwd" @input="editedNameOrPwd=true" type="password" autocomplete="new-password"/>
                    </td>
                </tr>
                <tr v-if="user.Pwd">
                    <td>再次<br/>输入</td>
                    <td>
                        <input v-model="pwdRepeat" type="password" autocomplete="new-password"/>
                    </td>
                </tr>
                <tr>
                    <td>个人<br/>简介</td>
                    <td>
                        <textarea class="infoEditTextarea" v-model="user.Desc" rows="3"></textarea>
                    </td>
                </tr>
                <tr class="noneBackground">
                    <td colspan="2">
                        <button @click="editUserInfo">保存</button>
                    </td>
                </tr>
            </tbody></table>
        </div>
        <h1>邮箱绑定</h1>
        <div class="section emailSection">
            <p class="emailCurrent">当前邮箱：<b>{{ boundEmail || '未绑定' }}</b></p>
            <div class="emailRow">
                <input class="emailInput" v-model="emailInput" type="email" maxlength="128"
                    placeholder="name@example.com" autocomplete="email"/>
                <button :disabled="sendingCode || codeCooldown > 0" @click="sendBindCode">
                    {{ sendingCode ? '发送中…' : (codeCooldown > 0 ? `重新发送(${codeCooldown}s)` : '发送验证码') }}
                </button>
            </div>
            <div class="emailCodeRow">
                <input class="codeInput" v-model="emailCode" maxlength="6" inputmode="numeric"
                    placeholder="6位验证码" autocomplete="one-time-code" @keyup.enter="bindEmail"/>
                <button :disabled="bindingEmail" @click="bindEmail">{{ bindingEmail ? '保存中…' : '保存邮箱' }}</button>
            </div>
            <p class="emailHint">验证码会发送至填写的邮箱，10分钟内有效；绑定或更换邮箱还需要验证当前账号密码。邮箱不会在公开资料中显示。</p>
        </div>
        <h1>邮箱订阅消息提醒</h1>
        <div class="section emailNotifySection">
            <div class="emailNotifyRow">
                <span class="emailNotifyLabel">消息提醒</span>
                <button class="notifySwitch" :class="{ on: emailNotifyEnabled, off: !emailNotifyEnabled }"
                    :disabled="!boundEmail" @click="toggleEmailNotify">
                    {{ emailNotifyEnabled ? '已开启' : '已关闭' }}
                </button>
                <span class="emailNotifyState">{{ boundEmail ? `发送至 ${boundEmail}` : '尚未绑定邮箱，无法开启' }}</span>
            </div>
            <div class="emailNotifyRow">
                <span class="emailNotifyLabel">提醒时效</span>
                <input class="delayInput" type="number" min="1" max="60" step="1"
                    v-model.number="emailNotifyDelay" :disabled="!emailNotifyEnabled"/>
                <span class="delayUnit">分钟</span>
            </div>
            <p class="emailHint">新消息发出后超过设定的时间仍未被读取，就向绑定邮箱发送一封未读提醒邮件；同一批未读只提醒一次。时效最长 1 小时。</p>
            <button class="notifySaveBtn" :disabled="emailNotifySaving || !emailNotifyLoaded" @click="saveEmailNotifySetting">
                {{ emailNotifySaving ? '保存中…' : '保存设置' }}
            </button>
        </div>
        <h1>设置头像</h1>
        <div class="section">
            <div class="currentAvatar">
                <img :src="user.AvatarSrc"/>
            </div>
            <SwitchingTabs :texts="['上传图片','选择素材']">
                <div style="text-align: center;">
                    <input type="file" ref="avatarFileInput" @change="avatarFileInputChange"/>
                    <button @click="uploadAvatar">确定</button>
                </div>
                <div>
                    <Search :source="api.etc.quickSearch.material" @done="setAvatarToSearchRes"></Search>
                </div>
            </SwitchingTabs>
        </div>
        <h1>导出所有词条</h1>
        <div class="section">
            <button @click="exportMyWikis" class="wikiExportBtn">导出本账号所有词条</button>
        </div>
        <div class="section" v-if="isSuperAdmin && allowExportAll">
            <button @click="exportAllWikis" class="wikiExportBtn">导出本站所有词条（仅限超管）</button>
        </div>
        <h1>导出指定词条</h1>
        <div class="section specifiedExportSection">
            <input v-model="specifiedUrlPathNames" class="wikiExportInput" placeholder="多个路径名用逗号分隔"/>
            <button @click="exportSpecifiedWikis" class="wikiExportBtn">导出本账号指定词条</button>
            <button v-if="isSuperAdmin && allowExportAll" @click="exportAllSpecifiedWikis" class="wikiExportBtn">导出本站指定词条</button>
        </div>
        <Notice :type="'info'">
            请输入词条<b>路径名</b>而非词条标题，逗号为英文逗号
        </Notice>
        <h1>导入词条</h1>
        <div class="section" v-if="isSuperAdmin">
            <button @click="jumpToWikiImport" class="wikiExportBtn">前往词条导入页面</button>
        </div>
        <div class="section" v-else>
            <Notice type="info">导入词条尚未对全体成员开放，如有需要请联系本站超管</Notice>
        </div>
        <h1 v-if="myType < UserType.Member">会员身份</h1>
        <div class="section memberApplySection" v-if="myType < UserType.Member">
            <p class="memberApplyHint">你当前是游客身份。申请成为会员后可使用更多功能（如导入词条等）。申请会发送给所有管理/超管，由超管审核。</p>
            <div v-if="memberApplying" class="memberApplying">申请已提交，等待超管审核</div>
            <button v-else :disabled="applyingMember" @click="applyMember">{{ applyingMember ? '提交中…' : '申请成为会员' }}</button>
        </div>
        <h1>退出登录</h1>
        <div class="section logoutSection">
            <p class="logoutHint">退出当前账号并返回登录页。退出不会影响你的词条、设置或已绑定邮箱。</p>
            <button class="logoutBtn" @click="logout">退出登录</button>
        </div>
        <h1>退出全部设备</h1>
        <div class="section logoutSection">
            <p class="logoutHint">退出本账号在所有设备上的登录态（包括当前设备），其他设备下次访问需重新登录。属于账号安全操作，需要验证当前密码。</p>
            <button class="logoutBtn" :disabled="forceLogoutAllDevicesLoading" @click="forceLogoutAllDevices">{{ forceLogoutAllDevicesLoading ? '处理中…' : '退出全部设备' }}</button>
        </div>
        <h1 class="dangerTitle">注销账户</h1>
        <div class="section dangerSection" v-if="myType < UserType.StationMaster">
            <p class="dangerHint">注销后将无法再登录，用户ID会被保留且不会被其他人占用；你的全部词条将自动隐藏，拥有者显示为“该用户已注销”。此操作不可恢复。</p>
            <button class="dangerBtn" :disabled="deactivating" @click="deactivateAccount">{{ deactivating?'注销中…':'注销账户' }}</button>
        </div>
        <div class="section dangerSection" v-else>
            <p class="dangerHint">站长账号固定为 admin，不能注销。</p>
        </div>
        <HighRiskPassword ref="highRisk"></HighRiskPassword>
    </div>
</template>

<style scoped lang="scss">
.logoutHint{
    color: #64748b;
    margin: 0 0 12px;
    line-height: 1.7;
}
.logoutBtn{
    background-color: #f8fafc;
    color: #1d4ed8;
    border: 1px solid #93c5fd;
}
.currentAvatar{
    display: flex;
    justify-content: center;
    align-items: center;
    margin: 10px 0px 10px 0px;
    img{
        width: 100px;
        height: 100px;
        object-fit: contain;
        border-radius: 50%;
        border: 2px solid #eee
    }
}
.emailCurrent{
    margin: 0 0 10px;
    color: #475569;
}
.emailRow{
    display: flex;
    gap: 8px;
    align-items: center;
    flex-wrap: wrap;
}
.emailInput{
    width: 260px !important;
    max-width: 100%;
}
.emailCodeRow{
    display: flex;
    gap: 8px;
    align-items: center;
    margin-top: 8px;
    flex-wrap: wrap;
}
.codeInput{
    width: 120px !important;
    max-width: 100%;
    letter-spacing: 2px;
}
.emailHint{
    margin: 10px 0 0;
    color: #64748b;
    font-size: 13px;
    line-height: 1.5;
}
.emailNotifyRow{
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 8px;
    flex-wrap: wrap;
}
.emailNotifyLabel{
    color: #475569;
    min-width: 64px;
}
.emailNotifyState{
    color: #64748b;
    font-size: 13px;
}
.notifySwitch{
    min-width: 82px;
    border-radius: 999px;
    border: 1px solid #cbd5e1;
    background: #f8fafc;
    color: #475569;
    &.on{
        background: #dcfce7;
        border-color: #86efac;
        color: #15803d;
        font-weight: 600;
    }
    &:disabled{
        opacity: .6;
        cursor: default;
    }
}
.delayInput{
    width: 90px !important;
}
.delayUnit{
    color: #475569;
}
.notifySaveBtn{
    margin-top: 4px;
}
.wikiExportBtn{
    display: block;
    margin: auto;
}
.wikiExportInput{
    display: block;
    margin: auto;
}
.specifiedExportSection .wikiExportBtn{
    margin-top: 10px;
}
input, textarea{
    width: 180px;
}
.memberApplyHint{
    color: #666;
    font-size: 13px;
    line-height: 1.5;
    margin-bottom: 8px;
}
.memberApplying{
    color: #b45309;
    font-size: 14px;
}
.dangerTitle{
    color: #b91c1c;
}
.dangerSection{
    border: 1px solid #fecaca;
    background-color: #fff7f7;
    padding: 12px;
}
.dangerHint{
    color: #7f1d1d;
    font-size: 13px;
    line-height: 1.6;
    margin: 0 0 10px;
}
.dangerBtn{
    background-color: #dc2626;
    color: white;
    border: none;
    border-radius: 6px;
    padding: 6px 14px;
    cursor: pointer;
    &:hover{ background-color: #b91c1c; }
    &:disabled{ background-color: #fca5a5; cursor: default; }
}
.dangerConfirm{
    display: flex;
    align-items: center;
    gap: 8px;
    flex-wrap: wrap;
}
</style>