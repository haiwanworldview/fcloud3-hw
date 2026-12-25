<script setup lang="ts">
import { ref } from 'vue';
import { UserType, userTypeText } from '@/models/identities/user';

const visible = ref(false);
const userId = ref(0);
const level = ref(0);
const userName = ref('');
const levelText = ref('');

interface CheckOptions {
    name?: string;
    levelText?: string;
}

/** 打开身份等级检验黑框，输出格式 user-id:XX,user-level:XX */
function check(id: number, userLevel: number, opts?: CheckOptions) {
    userId.value = id;
    level.value = userLevel;
    userName.value = opts?.name ?? '';
    levelText.value = opts?.levelText ?? userTypeText(userLevel as UserType).type;
    visible.value = true;
}

function close() {
    visible.value = false;
}

defineExpose({ check });
</script>

<template>
    <div v-if="visible" class="mask" @mousedown.self="close">
        <div class="blackBox">
            <div class="boxTitle">身份等级检验</div>
            <div v-if="userName" class="boxUser">用户：{{ userName }}</div>
            <div class="console">
                <span class="line">user-id:{{ userId }},user-level:{{ level }}</span>
            </div>
            <div class="boxLevel">等级：{{ levelText }}</div>
            <div class="boxBtns">
                <button class="closeBtn" @click="close">关闭</button>
            </div>
        </div>
    </div>
</template>

<style scoped lang="scss">
.mask {
    position: fixed;
    inset: 0;
    background-color: rgba(15, 23, 42, 0.5);
    display: flex;
    align-items: center;
    justify-content: center;
    z-index: 1200;
}
.blackBox {
    width: 380px;
    max-width: 92vw;
    background-color: #0b0f14;
    border: 1px solid #1f2937;
    border-radius: 12px;
    padding: 18px 20px;
    box-shadow: 0 14px 44px rgba(0, 0, 0, 0.45);
    text-align: center;
}
.boxTitle {
    font-size: 16px;
    color: #e5e7eb;
    font-weight: 600;
    margin-bottom: 8px;
}
.boxUser {
    font-size: 13px;
    color: #9ca3af;
    margin-bottom: 10px;
}
.console {
    background-color: #000;
    border: 1px solid #111827;
    border-radius: 8px;
    padding: 12px 10px;
    margin-bottom: 10px;
}
.line {
    font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
    font-size: 15px;
    color: #4ade80;
    word-break: break-all;
    white-space: pre-wrap;
}
.boxLevel {
    font-size: 13px;
    color: #cbd5e1;
    margin-bottom: 14px;
}
.boxBtns {
    display: flex;
    justify-content: flex-end;
}
.closeBtn {
    padding: 7px 16px;
    border: 1px solid #374151;
    background-color: #1f2937;
    color: #e5e7eb;
    border-radius: 7px;
    font-size: 13px;
    cursor: pointer;
}
.closeBtn:hover {
    background-color: #374151;
}
</style>
