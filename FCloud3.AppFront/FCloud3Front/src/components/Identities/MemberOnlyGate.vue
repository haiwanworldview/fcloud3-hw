<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { UserType } from '@/models/identities/user';

const props = withDefaults(defineProps<{
    title: string
    description?: string
}>(), {
    description: '该功能仅对会员及以上用户开放。'
})

const idenStore = useIdentityInfoStore();
const { jumpToLogin, jumpToSelfUserCenter } = useIdentityRoutesJump();
const accessChecked = ref(false);

// 身份信息异步加载，短暂等待后再展示拦截页，避免会员刷新时闪一下锁
onMounted(() => {
    window.setTimeout(() => {
        accessChecked.value = true;
    }, 800);
});

const loggedIn = computed(() => idenStore.iden.Id > 0 && idenStore.iden.LeftSeconds > 0);
const canUse = computed(() => loggedIn.value && idenStore.iden.Type >= UserType.Member);
</script>

<template>
<div v-if="!accessChecked" class="memberGatePage checking">
    <div class="memberGateCard">
        <div class="memberGateBadge">正在确认权限</div>
        <h1>{{ props.title }}</h1>
        <p>正在确认登录状态与会员身份…</p>
    </div>
</div>
<div v-else-if="!canUse" class="memberGatePage">
    <div class="memberGateCard">
        <div class="memberGateLock" aria-hidden="true">🔒</div>
        <div class="memberGateBadge">会员专属</div>
        <h1>{{ props.title }}</h1>
        <p>{{ props.description }}</p>
        <p class="memberGateReason">
            {{ loggedIn ? '你当前是游客身份，升级为会员后即可使用。' : '请先登录；登录后还需具备会员及以上身份。' }}
        </p>
        <div class="memberGateActions">
            <button v-if="!loggedIn" class="primaryBtn" @click="jumpToLogin(true)">去登录</button>
            <button v-else class="primaryBtn" @click="jumpToSelfUserCenter">查看用户中心</button>
        </div>
    </div>
</div>
<slot v-else />
</template>

<style scoped lang="scss">
.memberGatePage {
    display: flex;
    align-items: center;
    justify-content: center;
    min-height: 62vh;
    padding: 32px 20px;
    box-sizing: border-box;
}
.memberGatePage.checking {
    opacity: .78;
}
.memberGateCard {
    width: min(520px, 100%);
    padding: 40px 36px;
    border: 1px solid #dbeafe;
    border-radius: 20px;
    background: linear-gradient(180deg, #f8fbff 0%, #ffffff 100%);
    box-shadow: 0 18px 50px rgba(37, 99, 235, .12);
    text-align: center;
}
.memberGateLock {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 58px;
    height: 58px;
    margin-bottom: 12px;
    border-radius: 50%;
    background: #eff6ff;
    font-size: 30px;
}
.memberGateBadge {
    display: inline-flex;
    padding: 4px 10px;
    border-radius: 999px;
    background: #dbeafe;
    color: #1d4ed8;
    font-size: 12px;
    font-weight: 600;
}
.memberGateCard h1 {
    margin: 14px 0 8px;
    color: #0f172a;
    font-size: 24px;
}
.memberGateCard p {
    margin: 0;
    color: #64748b;
    font-size: 14px;
    line-height: 1.7;
}
.memberGateReason {
    margin-top: 10px !important;
    color: #334155 !important;
}
.memberGateActions {
    margin-top: 22px;
}
.memberGateActions .primaryBtn {
    padding: 9px 22px;
    border: 0;
    border-radius: 10px;
    background: #2563eb;
    color: #fff;
    font-size: 14px;
    cursor: pointer;
}
.memberGateActions .primaryBtn:hover {
    background: #1d4ed8;
}
</style>
