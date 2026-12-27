<script setup lang="ts">
import { computed, onUnmounted, ref } from 'vue';
import { storeToRefs } from 'pinia';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { injectApi } from '@/provides';
import { requestHumanVerification } from '@/utils/humanVerificationGate';

const api = injectApi();
const { iden } = storeToRefs(useIdentityInfoStore());

type VerifyMode = 'password' | 'email'

const visible = ref(false);
const actionLabel = ref('');
const mode = ref<VerifyMode>('password');
const pwd = ref('');
const email = ref('');
const emailInput = ref('');
const emailCode = ref('');
const sendingCode = ref(false);
const cooldown = ref(0);
const errText = ref('');
const noticeText = ref('');
const verifying = ref(false);
const verified = ref(false);
const verifiedText = ref('');
let resolver: ((v: string | null) => void) | null = null;
let cooldownTimer: number | undefined;
let verifyTimer: number | undefined;

function clearTimers() {
    if (cooldownTimer) window.clearTimeout(cooldownTimer);
    if (verifyTimer) window.clearTimeout(verifyTimer);
    cooldownTimer = undefined;
    verifyTimer = undefined;
}

function requestPassword(action: string): Promise<string | null> {
    return new Promise(resolve => {
        clearTimers();
        actionLabel.value = action;
        mode.value = 'password';
        pwd.value = '';
        emailInput.value = '';
        emailCode.value = '';
        errText.value = '';
        noticeText.value = '';
        sendingCode.value = false;
        cooldown.value = 0;
        verifying.value = false;
        verified.value = false;
        verifiedText.value = '';
        visible.value = true;
        resolver = resolve;
        void loadEmail();
    });
}

async function loadEmail() {
    const u = await api.identites.user.edit();
    email.value = (u?.Email ?? '').trim();
}

const emailBound = computed(() => !!email.value);
const maskedEmail = computed(() => maskEmail(email.value));
const emailMatches = computed(() =>
    !!email.value && emailInput.value.trim().toLowerCase() === email.value.toLowerCase()
);
const showEmailMismatch = computed(() =>
    emailBound.value && emailInput.value.trim() !== '' && !emailMatches.value
);

function maskEmail(e: string): string {
    if (!e) return '';
    const at = e.lastIndexOf('@');
    if (at <= 0) return '********';
    const local = e.slice(0, at);
    const domain = e.slice(at + 1);
    if (local.length <= 2) return '*'.repeat(Math.max(1, local.length)) + '@' + domain;
    return local.slice(0, 2) + '*'.repeat(local.length - 2) + '@' + domain;
}

function switchMode(next: VerifyMode) {
    if (verified.value || verifying.value) return;
    mode.value = next;
    errText.value = '';
    noticeText.value = '';
}

function startCooldown() {
    cooldown.value = 60;
    const tick = () => {
        cooldown.value--;
        if (cooldown.value > 0) {
            cooldownTimer = window.setTimeout(tick, 1000);
        }
    };
    cooldownTimer = window.setTimeout(tick, 1000);
}

async function sendCode() {
    if (sendingCode.value || cooldown.value > 0) return;
    if (!emailBound.value) {
        errText.value = '当前账号未绑定邮箱，请使用密码验证';
        return;
    }
    if (!emailMatches.value) {
        errText.value = '填写的邮箱与账号绑定邮箱不一致';
        return;
    }
    sendingCode.value = true;
    errText.value = '';
    noticeText.value = '';
    let ticket: string;
    try {
        ticket = await requestHumanVerification('发送高危操作验证码');
    }
    catch {
        sendingCode.value = false;
        return;
    }
    const ok = await api.identites.user.sendHighRiskActionEmailCode(ticket);
    sendingCode.value = false;
    if (ok) {
        emailCode.value = '';
        noticeText.value = `验证码已发送至 ${maskedEmail.value}，10分钟内有效`;
        startCooldown();
    } else {
        errText.value = '验证码发送失败，请稍后重试';
    }
}

async function submitPassword() {
    if (verifying.value || verified.value) return;
    if (!pwd.value) {
        errText.value = '请输入密码';
        return;
    }
    verifying.value = true;
    errText.value = '';
    const ok = await api.identites.user.verifyPwd(pwd.value);
    verifying.value = false;
    if (ok) {
        onVerified(pwd.value, '密码验证通过，正在执行该操作。');
    } else {
        errText.value = '密码错误，请重输';
    }
}

async function submitEmailCode() {
    if (verifying.value || verified.value) return;
    if (!emailBound.value) {
        errText.value = '当前账号未绑定邮箱，请使用密码验证';
        return;
    }
    if (!emailMatches.value) {
        errText.value = '填写的邮箱与账号绑定邮箱不一致';
        return;
    }
    if (!/^\d{6}$/.test(emailCode.value.trim())) {
        errText.value = '请输入6位数字验证码';
        return;
    }
    verifying.value = true;
    errText.value = '';
    const token = await api.identites.user.verifyHighRiskActionEmailCode(emailCode.value.trim());
    verifying.value = false;
    if (token) {
        onVerified(token, '邮箱验证通过，正在执行该操作。');
    } else {
        errText.value = '验证码错误或已失效，请重试';
    }
}

function onVerified(value: string, text: string) {
    noticeText.value = '';
    verifiedText.value = text;
    verified.value = true;
    verifyTimer = window.setTimeout(() => close(value), 1400);
}

function submit() {
    if (mode.value === 'email') {
        void submitEmailCode();
    } else {
        void submitPassword();
    }
}

function close(value: string | null) {
    clearTimers();
    visible.value = false;
    verified.value = false;
    const r = resolver;
    resolver = null;
    r?.(value);
}

function cancel() {
    close(null);
}

onUnmounted(clearTimers);

defineExpose({ requestPassword });
</script>

<template>
    <div v-if="visible" class="hrMask">
        <div class="hrBox">
            <h3>高危操作验证</h3>
            <p class="hrText">
                您正在执行高危操作，需要验证您是“<b>{{ iden.Name }}</b>”的账户使用者本人。可以使用账号密码，或通过已绑定邮箱接收验证码。
            </p>
            <div class="hrAction">操作：{{ actionLabel }}</div>
            <div class="hrTabs">
                <button :class="{ active: mode === 'password' }" :disabled="verifying || verified"
                    @click="switchMode('password')">账号密码</button>
                <button :class="{ active: mode === 'email' }" :disabled="verifying || verified"
                    @click="switchMode('email')">邮箱验证码</button>
            </div>

            <template v-if="mode === 'password'">
                <input class="hrInput" :class="{ error: errText && errText !== '请输入密码' }" type="password"
                    v-model="pwd" placeholder="密码输入" autocomplete="off" @keyup.enter="submitPassword" />
            </template>
            <template v-else>
                <div class="hrEmail" :class="{ empty: !emailBound }">
                    {{ emailBound ? `验证码将发送至：${maskedEmail}` : '当前账号未绑定邮箱，请使用密码验证' }}
                </div>
                <div v-if="emailBound" class="hrCodeLine">
                    <input class="hrInput" :class="{ error: showEmailMismatch }"
                        v-model="emailInput" type="email" maxlength="128" placeholder="请输入完整绑定邮箱"
                        autocomplete="email" @keyup.enter="sendCode" />
                </div>
                <div v-if="showEmailMismatch" class="hrMismatch">填写的邮箱与账号绑定邮箱不一致</div>
                <div class="hrCodeLine">
                    <input class="hrInput" :class="{ error: errText && errText !== '请输入6位数字验证码' && errText !== '填写的邮箱与账号绑定邮箱不一致' }"
                        v-model="emailCode" maxlength="6" inputmode="numeric" placeholder="6位邮箱验证码"
                        autocomplete="one-time-code" @keyup.enter="submitEmailCode" />
                    <button class="sendBtn" :disabled="sendingCode || cooldown > 0 || !emailMatches" @click="sendCode">
                        {{ sendingCode ? '发送中…' : (cooldown > 0 ? `重新发送(${cooldown}s)` : '发送验证码') }}
                    </button>
                </div>
            </template>

            <div v-if="errText" class="hrErr">{{ errText }}</div>
            <div v-if="noticeText" class="hrNotice">{{ noticeText }}</div>
            <div v-if="verified" class="hrOk">{{ verifiedText }}</div>
            <div class="hrBtns">
                <button class="confirm" :disabled="verifying || verified" @click="submit">
                    {{ verifying ? '验证中…' : '验证' }}
                </button>
                <button class="minor" :disabled="verifying || verified" @click="cancel">取消</button>
            </div>
        </div>
    </div>
</template>

<style scoped lang="scss">
.hrMask {
    position: fixed;
    inset: 0;
    background-color: rgba(15, 23, 42, 0.45);
    display: flex;
    align-items: center;
    justify-content: center;
    z-index: 999;
}
.hrBox {
    width: 460px;
    max-width: 92vw;
    background-color: white;
    border-radius: 10px;
    padding: 22px 24px;
    box-shadow: 0 12px 40px rgba(0, 0, 0, 0.2);
    text-align: left;
}
.hrBox h3 {
    margin: 0 0 12px;
    font-size: 18px;
    color: #b91c1c;
}
.hrText {
    font-size: 14px;
    line-height: 1.7;
    color: #334155;
    margin: 0 0 8px;
}
.hrAction {
    font-size: 13px;
    color: #64748b;
    margin-bottom: 10px;
}
.hrTabs {
    display: flex;
    gap: 6px;
    margin-bottom: 12px;
}
.hrTabs button {
    flex: 1;
    padding: 7px 10px;
    font-size: 14px;
    border: 1px solid #cbd5e1;
    background-color: #f8fafc;
    color: #475569;
    border-radius: 6px;
    cursor: pointer;
}
.hrTabs button.active {
    border-color: #2563eb;
    background-color: #eff6ff;
    color: #1d4ed8;
    font-weight: 600;
}
.hrInput {
    width: 100%;
    box-sizing: border-box;
    padding: 8px 10px;
    border: 1px solid #cbd5e1;
    border-radius: 6px;
    font-size: 14px;
    outline: none;
}
.hrInput.error {
    border-color: #dc2626;
    background-color: #fef2f2;
}
.hrEmail {
    padding: 8px 10px;
    margin-bottom: 8px;
    border-radius: 6px;
    background-color: #f1f5f9;
    color: #334155;
    font-size: 13px;
    word-break: break-all;
}
.hrEmail.empty {
    background-color: #fff7ed;
    color: #b45309;
}
.hrCodeLine {
    display: flex;
    gap: 8px;
}
.hrCodeLine + .hrCodeLine {
    margin-top: 8px;
}
.hrCodeLine .hrInput {
    flex: 1;
}
.sendBtn {
    white-space: nowrap;
    background-color: #2563eb;
    color: white;
    padding: 7px 10px;
    font-size: 13px;
}
.sendBtn:disabled {
    background-color: #9db4d4;
    cursor: not-allowed;
}
.hrMismatch {
    color: #dc2626;
    font-size: 13px;
    margin-top: 6px;
}
.hrErr {
    color: #dc2626;
    font-size: 13px;
    margin-top: 6px;
}
.hrNotice {
    color: #2563eb;
    font-size: 13px;
    margin-top: 6px;
}
.hrOk {
    color: #15803d;
    font-size: 13px;
    margin-top: 6px;
}
.hrBtns {
    margin-top: 16px;
    display: flex;
    gap: 10px;
    justify-content: flex-end;
}
@media (max-width: 520px) {
    .hrCodeLine {
        flex-wrap: wrap;
    }
    .sendBtn {
        width: 100%;
    }
}
</style>
