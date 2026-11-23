<script setup lang="ts">
import { ref } from 'vue';
import { storeToRefs } from 'pinia';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { injectApi } from '@/provides';

const api = injectApi();
const { iden } = storeToRefs(useIdentityInfoStore());

const visible = ref(false);
const actionLabel = ref('');
const pwd = ref('');
const errText = ref('');
const verifying = ref(false);
const verified = ref(false);
let resolver: ((v: string | null) => void) | null = null;

function requestPassword(action: string): Promise<string | null> {
    return new Promise(resolve => {
        actionLabel.value = action;
        pwd.value = '';
        errText.value = '';
        verifying.value = false;
        verified.value = false;
        visible.value = true;
        resolver = resolve;
    });
}

async function submit() {
    if (verifying.value || verified.value) return;
    if (!pwd.value) {
        errText.value = '请输入密码';
        return;
    }
    verifying.value = true;
    const ok = await api.identites.user.verifyPwd(pwd.value);
    verifying.value = false;
    if (ok) {
        errText.value = '';
        verified.value = true;
        const value = pwd.value;
        setTimeout(() => close(value), 1400);
    } else {
        errText.value = '密码错误，请重输';
    }
}

function close(value: string | null) {
    visible.value = false;
    verified.value = false;
    const r = resolver;
    resolver = null;
    r?.(value);
}

function cancel() {
    close(null);
}

defineExpose({ requestPassword });
</script>

<template>
    <div v-if="visible" class="hrMask">
        <div class="hrBox">
            <h3>高危操作验证</h3>
            <p class="hrText">
                您正在执行高危操作，需要验证您是“<b>{{ iden.Name }}</b>”的账户使用者本人，请输入您的账号密码。
            </p>
            <div class="hrAction">操作：{{ actionLabel }}</div>
            <input
                class="hrInput"
                :class="{ error: errText && errText !== '请输入密码' }"
                type="password"
                v-model="pwd"
                placeholder="密码输入"
                autocomplete="off"
                @keyup.enter="submit" />
            <div v-if="errText" class="hrErr">{{ errText }}</div>
            <div v-if="verified" class="hrOk">已验证。正在执行该操作。</div>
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
    width: 420px;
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
.hrErr {
    color: #dc2626;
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
</style>
