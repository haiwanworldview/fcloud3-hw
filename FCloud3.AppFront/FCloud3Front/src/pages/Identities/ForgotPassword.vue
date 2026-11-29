<script setup lang="ts">
import { onMounted, onUnmounted, ref, Ref } from 'vue';
import { useRouter } from 'vue-router';
import Pop from '@/components/Pop.vue';
import { injectApi, injectPop } from '@/provides';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { requestHumanVerification } from '@/utils/humanVerificationGate';

const api = injectApi();
const pop: Ref<InstanceType<typeof Pop>> = injectPop();
const router = useRouter();

const userName = ref('')
const email = ref('')
const code = ref('')
const newPwd = ref('')
const sendingCode = ref(false)
const submitting = ref(false)
const cooldown = ref(0)
let cooldownTimer: number | undefined

function startCooldown() {
    cooldown.value = 60
    const tick = () => {
        cooldown.value--
        if (cooldown.value > 0) {
            cooldownTimer = window.setTimeout(tick, 1000)
        }
    }
    cooldownTimer = window.setTimeout(tick, 1000)
}

function checkNameAndEmail() {
    if (!userName.value.trim()) {
        pop.value.show('请输入用户名', 'failed')
        return false
    }
    const mail = email.value.trim()
    if (!mail || !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(mail) || mail.length > 128) {
        pop.value.show('请输入正确的绑定邮箱', 'failed')
        return false
    }
    return true
}

async function sendCode() {
    if (sendingCode.value || cooldown.value > 0) return
    if (!checkNameAndEmail()) return
    sendingCode.value = true
    let ticket: string
    try {
        ticket = await requestHumanVerification('发送密码重置验证码')
    }
    catch {
        sendingCode.value = false
        return
    }
    const ok = await api.identites.auth.sendPasswordResetCode(userName.value.trim(), email.value.trim(), ticket)
    sendingCode.value = false
    if (ok) {
        code.value = ''
        startCooldown()
    }
}

async function saveAndGoLogin() {
    if (submitting.value) return
    if (!checkNameAndEmail()) return
    const codeText = code.value.trim()
    if (!/^\d{6}$/.test(codeText)) {
        pop.value.show('请输入6位数字验证码', 'failed')
        return
    }
    const pwd = newPwd.value.trim()
    if (!/^[a-zA-Z]\w{5,17}$/.test(pwd)) {
        pop.value.show('新密码以字母开头，长度6~18位，只能包含字母、数字和下划线', 'failed')
        return
    }
    submitting.value = true
    const ok = await api.identites.auth.resetPasswordByEmail(
        userName.value.trim(), email.value.trim(), codeText, pwd)
    submitting.value = false
    if (ok) {
        router.push('/Login')
    }
}

onMounted(() => {
    setTitleTo('自助重置密码')
})
onUnmounted(() => {
    if (cooldownTimer) window.clearTimeout(cooldownTimer)
    recoverTitle()
})
</script>

<template>
    <div>
        <h1>自助重置密码</h1>
    </div>
    <div class="resetForm">
        <table><tbody>
            <tr>
                <td>用户名</td>
                <td><input v-model="userName" type="text" placeholder="请输入用户名" autocomplete="username"/></td>
            </tr>
            <tr>
                <td>绑定的<br/>邮箱</td>
                <td>
                    <div class="emailLine">
                        <input v-model="email" type="email" placeholder="请输入绑定邮箱" autocomplete="email"/>
                        <button class="sendCodeBtn" :disabled="sendingCode || cooldown > 0" @click="sendCode">
                            {{ sendingCode ? '发送中…' : (cooldown > 0 ? `重新发送(${cooldown}s)` : '发送验证码') }}
                        </button>
                    </div>
                </td>
            </tr>
            <tr>
                <td>邮箱<br/>验证码</td>
                <td><input v-model="code" maxlength="6" inputmode="numeric" placeholder="6位验证码" autocomplete="one-time-code"/></td>
            </tr>
            <tr>
                <td>新密码</td>
                <td><input v-model="newPwd" type="password" placeholder="字母开头，6~18位" autocomplete="new-password"/></td>
            </tr>
        </tbody></table>
        <div class="submitRow">
            <button class="confirm" :disabled="submitting" @click="saveAndGoLogin">
                {{ submitting ? '提交中…' : '保存，去登录' }}
            </button>
        </div>
        <p class="resetHint">仅在本站绑定过邮箱的用户才能自助重置密码，未绑定邮箱，请联系本站管理重置密码。</p>
    </div>
</template>

<style scoped lang="scss">
.resetForm{
    width: 620px;
    max-width: 92vw;
    margin: 30px auto 0;
}
table{
    margin: auto;
    background-color: transparent;
    font-size: large;
    color: gray;
    width: 100%;
}
td{
    background-color: transparent;
    padding: 7px 6px;
}
td:first-child{
    width: 96px;
    text-align: right;
    white-space: nowrap;
    line-height: 1.4;
}
input{
    width: 320px;
    max-width: 100%;
    background-color: #eee;
    box-sizing: border-box;
}
.emailLine{
    display: flex;
    align-items: center;
    gap: 8px;
}
.emailLine input{
    width: 210px;
}
.sendCodeBtn{
    white-space: nowrap;
    background-color: #2563eb;
    color: white;
}
.submitRow{
    margin-top: 24px;
    text-align: center;
}
.submitRow button{
    min-width: 180px;
    padding: 9px 22px;
    font-size: 16px;
}
.resetHint{
    margin: 22px auto 0;
    max-width: 620px;
    color: #b45309;
    font-size: 14px;
    line-height: 1.7;
    text-align: center;
}
@media (max-width: 640px){
    .resetForm{
        width: 100%;
    }
    td:first-child{
        width: 74px;
        font-size: 14px;
    }
    table{
        font-size: 16px;
    }
    input{
        width: 100%;
    }
    .emailLine{
        flex-wrap: wrap;
    }
    .emailLine input{
        width: 100%;
    }
}
</style>
