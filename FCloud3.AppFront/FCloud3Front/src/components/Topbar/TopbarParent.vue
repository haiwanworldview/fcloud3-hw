<script setup lang="ts">
import { computed, onMounted, ref, useTemplateRef } from 'vue'
import { getTopbarModel } from './topbarModel';
import itemsImg from '@/assets/items.svg';
import { TopbarModel } from './topbarModel';
import TopbarBodyVertical from './TopbarBodyVertical.vue';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { storeToRefs } from 'pinia';
import { useNotifCountStore } from '@/utils/globalStores/notifCount';
import { useChatUnreadStore } from '@/utils/globalStores/chatUnread';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { useRouter } from 'vue-router';
import { UserType } from '@/models/identities/user';
import { getTheme, toggleTheme, type ThemeName } from '@/utils/theme';

const theme = ref<ThemeName>(getTheme());
function onToggleTheme(){
    theme.value = toggleTheme();
}

const topbarModel = ref<TopbarModel>();
const visibleTopbarModel = computed<TopbarModel | undefined>(() => {
    if (!topbarModel.value)
        return undefined;
    const canUseMemberTools = (iden.value?.Id ?? 0) > 0
        && (iden.value?.Type ?? UserType.Tourist) >= UserType.Member;
    return {
        Items: topbarModel.value.Items.map(item => ({
            ...item,
            SubItems: item.SubItems?.filter(sub => !sub.MembersOnly || canUseMemberTools)
        }))
        //一个分组下的项目都被权限过滤掉时，不再显示这个空分组
        .filter(item => !item.SubItems || item.SubItems.length > 0)
    };
});
const { unreadNotifCount } = storeToRefs(useNotifCountStore())
const { unreadChatCount } = storeToRefs(useChatUnreadStore())
const { iden, isLoginValid } = storeToRefs(useIdentityInfoStore())
const { jumpToSelfUserCenter, jumpToLogin, jumpToRegister } = useIdentityRoutesJump();
const router = useRouter();
onMounted(async()=>{
    topbarModel.value = await getTopbarModel();
})

const topbarBodyVert = useTemplateRef('topbarBodyVert')
function toggleFold(){
    topbarBodyVert.value?.toggleFold();
}
</script>

<template>
<div class="topbarParent">
    <div class="logo" @click="router.push('/')">
        <img src="/hw.png" alt="fcloudLogo" />
        <div class="logoText">
            <div class="logoText1">
                海岏团队
            </div>
            <div class="logoText2">
                Haiwan VSG
            </div>
        </div>
    </div>
    <div class="right">
        <div class="notifIcon themeIcon" @click="onToggleTheme" :title="theme === 'dark' ? '切换到浅色模式' : '切换到深色模式'">
            <svg v-if="theme === 'dark'" class="msgIcon" viewBox="0 0 24 24" width="26" height="26" fill="none"
                stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <circle cx="12" cy="12" r="4"/>
                <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M4.93 19.07l1.41-1.41M17.66 6.34l1.41-1.41"/>
            </svg>
            <svg v-else class="msgIcon" viewBox="0 0 24 24" width="26" height="26" fill="none"
                stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>
            </svg>
        </div>
        <template v-if="isLoginValid && iden">
            <div v-if="(iden.Type ?? UserType.Tourist) >= UserType.Admin"
                class="notifIcon" @click="router.push('/AdminPanel')" title="管理面板">
                <svg class="msgIcon" viewBox="0 0 24 24" width="26" height="26" fill="none"
                    stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                    <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>
                    <path d="M9 12l2 2 4-4"/>
                </svg>
            </div>
            <div class="notifIcon" @click="router.push('/chatall')" title="消息">
                <img class="msgIcon chatIcon" src="/message.png"/>
                <div v-show="unreadChatCount>0" class="notifDot"></div>
            </div>
            <div class="notifIcon" @click="router.push('/notifications')" title="通知">
                <img class="msgIcon" src="/notifications.png"/>
                <div v-show="unreadNotifCount>0" class="notifDot"></div>
            </div>
            <div class="avt" @click="jumpToSelfUserCenter">
                <img :src="iden.AvtSrc"/>
                <span class="avtName">{{ iden.Name }}</span>
            </div>
        </template>
        <template v-else>
            <button class="authBtn registerBtn" @click="jumpToRegister()">注册</button>
            <button class="authBtn loginBtn" @click="jumpToLogin()">登录</button>
        </template>
        <a class="noticeBtn" href="/#/w/notice-20261025" target="_blank" rel="noopener noreferrer">重要通知</a>
        <div class="foldBtn">
            <img :src="itemsImg" @click="toggleFold"/>
            <div v-show="unreadNotifCount>0" class="notifDot"></div>
        </div>
    </div>
</div>
<div class="topbarParentShadow"></div>
<div v-if="visibleTopbarModel" class="topbarVert">
    <TopbarBodyVertical :data="visibleTopbarModel" ref="topbarBodyVert"></TopbarBodyVertical>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.notifDot{
    position: absolute;
    top: -2px; right: -2px;
    background-color: #ef4444;
    height: 8px;
    width: 8px;
    border-radius: 1000px;
    border: 2px solid var(--bg-surface);
}
.logo{
    width: 130px;
    height: 42px;
    position: absolute;
    left: 16px;
    display: flex;
    align-items: center;
    gap: 8px;
    cursor: pointer;
    img{
        object-fit: contain;
        height: 36px;
        width: 36px;
    }
    .logoText{
        display: flex;
        flex-direction: column;
        justify-content: center;
        text-align: center;
        gap: 0px;
        color: var(--text-primary);
        .logoText1{
            font-size: 17px;
            letter-spacing: 1px;
            font-weight: 700;
        }
        .logoText2{
            font-size: 10px;
            letter-spacing: 4px;
            padding-left: 4px;
            color: var(--text-secondary);
        }
    }
}

.topbarParent{
    position: fixed;
    top: 0px;
    left: 0px;
    right: 0px;
    height: gv.$topbar-height;
    z-index: 1000;
    display: flex;
    justify-content: left;
    align-items: center;
    background-color: var(--topbar-bg);
    backdrop-filter: blur(12px);
    border-bottom: 1px solid var(--border);
    color: var(--text-primary);
}
.topbarParentShadow{
    display: none;
}

.right{
    position: absolute;
    right: 16px;
    display: flex;
    justify-content: right;
    gap: 10px;
    align-items: center;
    .noticeBtn{
        display: inline-block;
        padding: 6px 16px;
        background: rgba(28,63,109,0.72);
        border: 1px solid rgba(90,130,220,0.65);
        border-radius: 13px;
        font-size: 14px;
        line-height: 1.35;
        color: #ffffff;
        text-shadow: 0 1px 2px rgba(0,0,0,0.2);
        text-decoration: none;
        font-weight: 600;
        white-space: nowrap;
        transition: 0.3s cubic-bezier(0.25,0.46,0.45,0.94);
        box-shadow: 0 3px 10px rgba(35,60,120,0.3);
        backdrop-filter: blur(6px);
        &:hover{
            background: rgba(42,88,148,0.85);
            transform: translateY(-2px) scale(1.03);
            box-shadow: 0 5px 16px rgba(70,110,210,0.5);
            border-color: rgba(120,160,255,0.8);
        }
    }
    .notifIcon{
        position: relative;
        cursor: pointer;
        width: 36px;
        height: 36px;
        display: flex;
        align-items: center;
        justify-content: center;
        border-radius: gv.$radius-md;
        transition: 0.2s;
        &:hover{
            background-color: var(--bg-hover);
        }
        .msgIcon{
            width: 26px;
            height: 26px;
            object-fit: contain;
        }
        .chatIcon{
            width: 24px;
            height: 24px;
        }
    }
    .avt{
        display: flex;
        align-items: center;
        gap: 8px;
        cursor: pointer;
        padding: 4px 10px 4px 6px;
        border-radius: gv.$radius-xl;
        transition: 0.2s;
        &:hover{
            background-color: var(--bg-hover);
        }
        img{
            width: 32px;
            height: 32px;
            border-radius: 1000px;
            object-fit: contain;
        }
        .avtName{
            font-size: 14px;
            color: var(--text-primary);
            max-width: 100px;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
        }
    }
    .authBtn{
        font-size: 14px;
        padding: 7px 20px;
        border-radius: gv.$radius-xl;
        cursor: pointer;
        transition: 0.25s ease;
        line-height: 1.4;
        font-weight: 500;
    }
    .loginBtn{
        background-color: gv.$blue-500;
        color: gv.$white;
        &:hover{
            background-color: gv.$blue-600;
            box-shadow: 0 4px 12px rgba(59,130,246,0.3);
        }
    }
    .registerBtn{
        background-color: transparent;
        color: var(--primary);
        border: 1.5px solid var(--primary);
        &:hover{
            background-color: var(--bg-hover);
            border-color: var(--primary-hover);
        }
    }
    .foldBtn{
        height: 36px;
        width: 36px;
        display: flex;
        align-items: center;
        justify-content: center;
        border-radius: gv.$radius-md;
        cursor: pointer;
        position: relative;
        transition: 0.2s;
        &:hover{
            background-color: var(--bg-surface-2);
        }
        img{
            width: 22px;
            height: 22px;
            object-fit: contain;
        }
    }
}

@media screen and (max-width: 599px){
    .right{
        gap: 6px;
        .noticeBtn{
            padding: 8px 14px;
            font-size: 13px;
            border-radius: 14px;
        }
    }
}
</style>
