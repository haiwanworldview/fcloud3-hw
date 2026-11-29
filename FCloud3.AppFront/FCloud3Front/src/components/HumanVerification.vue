<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { injectHttp, injectPop } from '@/provides';
import { completeHumanVerification, humanVerificationGate, applyHumanVerificationEnabled } from '@/utils/humanVerificationGate';

type ChallengeIcon = {
    id: number
    symbol: string
    color: string
    x: number
    y: number
};

type Challenge = {
    type: 'slider' | 'icons' | 'text'
    token: string
    instruction: string
    image?: string
    width?: number
    height?: number
    length?: number
    count?: number
    icons?: ChallengeIcon[]
};

const http = injectHttp();
const pop = injectPop();

const visible = ref(false);
const loading = ref(false);
const submitting = ref(false);
const challenge = ref<Challenge | null>(null);
const message = ref('');
const sliderPos = ref(0);
const selectedIconIds = ref<number[]>([]);
const textAnswer = ref('');

const selectedSet = computed(() => new Set(selectedIconIds.value));
const canSubmit = computed(() => {
    if (!challenge.value || submitting.value)
        return false;
    if (challenge.value.type === 'slider')
        return sliderPos.value > 0;
    if (challenge.value.type === 'icons')
        return selectedIconIds.value.length === (challenge.value.count ?? 0);
    return textAnswer.value.trim().length === (challenge.value.length ?? 0);
});

const sliderPieceLeft = computed(() => {
    if (!challenge.value)
        return '0px';
    const percent = sliderPos.value;
    return `calc(${percent}% - ${(percent * 52 / 100).toFixed(2)}px)`;
});

function resetAnswers() {
    sliderPos.value = 0;
    selectedIconIds.value = [];
    textAnswer.value = '';
    message.value = '';
}

async function checkStatus() {
    if (visible.value || submitting.value)
        return;
    const res = await http.request('/api/HumanVerification/Status', 'get', undefined, undefined, undefined, true);
    if (res.success) {
        if (typeof res.data?.enabled === 'boolean')
            applyHumanVerificationEnabled(res.data.enabled);
        if (res.data?.required)
            await openVerification();
    }
}

async function openVerification() {
    if (visible.value)
        return;
    visible.value = true;
    await loadChallenge();
}

watch(() => humanVerificationGate.request?.id, () => {
    if (!humanVerificationGate.request)
        return;
    visible.value = true;
    if (!challenge.value && !loading.value)
        loadChallenge();
}, { immediate: true });

async function loadChallenge() {
    loading.value = true;
    submitting.value = false;
    resetAnswers();
    challenge.value = null;
    const res = await http.request('/api/HumanVerification/Challenge', 'get', undefined, undefined, undefined, true);
    loading.value = false;
    if (res.success && res.data) {
        challenge.value = res.data as Challenge;
        message.value = '';
    }
    else {
        message.value = res.errmsg || '获取验证题目失败，请稍后重试';
    }
}

function currentOperation() {
    const reason = humanVerificationGate.request?.reason?.trim();
    if (reason)
        return reason;
    const hash = window.location.hash || '/';
    return `打开页面 ${hash}`;
}

function toggleIcon(id: number) {
    if (submitting.value)
        return;
    if (selectedIconIds.value.includes(id))
        selectedIconIds.value = selectedIconIds.value.filter(x => x !== id);
    else
        selectedIconIds.value = [...selectedIconIds.value, id];
    message.value = '';
}

async function submit() {
    if (!canSubmit.value || !challenge.value)
        return;
    submitting.value = true;
    message.value = '';
    const answer = challenge.value.type === 'text'
        ? textAnswer.value.trim()
        : challenge.value.type === 'slider'
            ? String(sliderPos.value)
            : undefined;
    const selected = challenge.value.type === 'icons'
        ? selectedIconIds.value.join(',')
        : undefined;
    const res = await http.request('/api/HumanVerification/Verify', 'postForm', {
        token: challenge.value.token,
        answer,
        selected,
        operation: currentOperation()
    }, undefined, true, true);

    if (res.success) {
        const ticket = res.data?.ticket as string | undefined;
        const wasActionVerification = humanVerificationGate.request !== null;
        visible.value = false;
        submitting.value = false;
        challenge.value = null;
        if (wasActionVerification)
            completeHumanVerification(ticket);
        else
            pop.value?.show('人机验证已通过', 'success');
        return;
    }

    message.value = res.errmsg || '验证未通过，请重试';
    submitting.value = false;
    window.setTimeout(() => {
        if (visible.value)
            loadChallenge();
    }, 1200);
}

function onVisibilityChange() {
    if (!document.hidden)
        checkStatus();
}

let timer: number | undefined;
onMounted(() => {
    checkStatus();
    timer = window.setInterval(checkStatus, 30000);
    document.addEventListener('visibilitychange', onVisibilityChange);
});
onUnmounted(() => {
    if (timer)
        window.clearInterval(timer);
    document.removeEventListener('visibilitychange', onVisibilityChange);
});
</script>

<template>
<div v-if="visible" class="hvOverlay">
    <div class="hvCard" role="dialog" aria-modal="true" aria-label="人机验证">
        <header class="hvHead">
            <div class="hvShield">
                <svg viewBox="0 0 24 24" aria-hidden="true">
                    <path d="M12 3 5 6v5.2c0 4.5 2.9 8.7 7 9.8 4.1-1.1 7-5.3 7-9.8V6l-7-3Z"/>
                    <path d="m9 12 2.1 2.1L15.4 9.8" class="check"/>
                </svg>
            </div>
            <div class="hvHeadText">
                <h2>安全验证</h2>
            </div>
            <span class="hvBadge">人机验证</span>
        </header>

        <div v-if="loading" class="hvLoading">
            <span class="hvSpinner"></span>
            正在生成验证题目…
        </div>

        <div v-else-if="challenge" class="hvBody">
            <div class="hvPrompt">{{ challenge.instruction }}</div>

            <div v-if="challenge.type === 'slider'" class="hvSliderArea">
                <div class="hvImageStage hvSliderStage" :style="{ height: (challenge.height ?? 130) + 'px' }">
                    <img :src="challenge.image" alt="滑块验证背景" draggable="false">
                    <div class="hvPiece" :style="{ left: sliderPieceLeft, top: ((challenge.height ?? 140) - 52) / 2 + 'px' }">
                        <span></span>
                    </div>
                </div>
                <div class="hvRangeWrap">
                    <input v-model.number="sliderPos" class="hvRange" type="range" min="0" max="100" step="1" aria-label="拖动滑块完成拼图">
                    <div class="hvRangeHint">
                        <span>拖动滑块</span>
                        <span>拼块对齐缺口</span>
                    </div>
                </div>
            </div>

            <div v-else-if="challenge.type === 'icons'" class="hvIconArea">
                <div class="hvIconStage">
                    <button
                        v-for="icon in challenge.icons"
                        :key="icon.id"
                        type="button"
                        class="hvIconBtn"
                        :class="{ selected: selectedSet.has(icon.id) }"
                        :style="{ left: icon.x + '%', top: icon.y + '%', color: icon.color }"
                        :aria-label="'图标 ' + icon.symbol"
                        @click="toggleIcon(icon.id)"
                    >
                        <span>{{ icon.symbol }}</span>
                        <i v-if="selectedSet.has(icon.id)" class="hvIconCheck">✓</i>
                    </button>
                </div>
                <div class="hvIconCounter">已选 {{ selectedIconIds.length }} / {{ challenge.count }}</div>
            </div>

            <div v-else class="hvTextArea">
                <div class="hvImageStage hvTextStage" :style="{ height: (challenge.height ?? 110) + 'px' }">
                    <img :src="challenge.image" alt="字符验证图片" draggable="false">
                </div>
                <input
                    v-model="textAnswer"
                    class="hvTextInput"
                    type="text"
                    :maxlength="challenge.length"
                    autocomplete="off"
                    autocorrect="off"
                    autocapitalize="characters"
                    spellcheck="false"
                    placeholder="输入图片中的字符"
                    @keyup.enter="submit"
                >
            </div>

            <div v-if="message" class="hvMessage">{{ message }}</div>

            <button class="hvSubmit" type="button" :disabled="!canSubmit" @click="submit">
                {{ submitting ? '验证中…' : '验证' }}
            </button>
            <button v-if="message && !challenge" class="hvSubmit hvRetry" type="button" @click="loadChallenge">重新获取题目</button>
        </div>

        <div v-else class="hvErrorState">
            <p>{{ message || '验证题目加载失败' }}</p>
            <button class="hvSubmit" type="button" @click="loadChallenge">重新获取题目</button>
        </div>
    </div>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.hvOverlay {
    position: fixed;
    inset: 0;
    z-index: 1000001;
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 18px;
    background:
        radial-gradient(circle at 50% 12%, rgba(99, 102, 241, .2), transparent 38%),
        rgba(15, 23, 42, .72);
    backdrop-filter: blur(8px);
}
.hvCard {
    width: min(420px, 100%);
    box-sizing: border-box;
    padding: 22px 22px 18px;
    border: 1px solid rgba(199, 210, 254, .28);
    border-radius: 20px;
    background: linear-gradient(160deg, #ffffff 0%, #f5f7ff 100%);
    box-shadow: 0 24px 70px rgba(2, 6, 23, .42);
}
.hvHead {
    display: flex;
    align-items: center;
    gap: 11px;
}
.hvShield {
    display: flex;
    width: 40px;
    height: 40px;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    border-radius: 50%;
    background: #eef2ff;
    color: #4f46e5;
    svg { width: 24px; height: 24px; fill: currentColor; }
    .check { fill: none; stroke: #fff; stroke-width: 2.2; stroke-linecap: round; stroke-linejoin: round; }
}
.hvHeadText { min-width: 0; flex: 1; }
.hvHeadText h2 { margin: 0 0 3px; color: #111827; font-size: 20px; }
.hvHeadText p { margin: 0; color: #6b7280; font-size: 11px; line-height: 1.4; }
.hvBadge {
    flex: 0 0 auto;
    padding: 3px 8px;
    border-radius: 999px;
    background: #eef2ff;
    color: #4f46e5;
    font-size: 10px;
    font-weight: 600;
}
.hvBody { margin-top: 20px; }
.hvPrompt {
    margin-bottom: 12px;
    color: #334155;
    font-size: 14px;
    font-weight: 600;
    line-height: 1.5;
}
.hvImageStage {
    position: relative;
    width: 320px;
    max-width: 100%;
    margin: 0 auto;
    overflow: hidden;
    border-radius: 12px;
    background: #0f172a;
    line-height: 0;
    img { display: block; width: 100%; height: 100%; object-fit: cover; user-select: none; }
}
.hvSliderStage { height: 130px; }
.hvPiece {
    position: absolute;
    width: 52px;
    height: 52px;
    border: 1.5px solid rgba(255, 255, 255, .85);
    border-radius: 10px;
    background: linear-gradient(135deg, #38bdf8, #6366f1 55%, #a855f7);
    box-shadow: 0 0 18px rgba(99, 102, 241, .65), inset 0 0 0 2px rgba(255, 255, 255, .16);
    transition: left .02s linear;
    span {
        position: absolute;
        inset: 7px;
        border: 1px solid rgba(255, 255, 255, .45);
        border-radius: 6px;
    }
}
.hvRangeWrap { width: 320px; max-width: 100%; margin: 14px auto 0; }
.hvRange {
    width: 100%;
    height: 4px;
    margin: 0;
    border-radius: 999px;
    outline: none;
    background: #dbe3ff;
    accent-color: #4f46e5;
    cursor: pointer;
}
.hvRangeHint {
    display: flex;
    justify-content: space-between;
    margin-top: 7px;
    color: #94a3b8;
    font-size: 10px;
}
.hvIconStage {
    position: relative;
    width: 320px;
    max-width: 100%;
    height: 178px;
    margin: 0 auto;
    border: 1px solid #e0e7ff;
    border-radius: 12px;
    background:
        radial-gradient(circle at 20% 15%, #eef2ff 0, transparent 38%),
        linear-gradient(145deg, #f8fafc, #eef2ff);
}
.hvIconBtn {
    position: absolute;
    display: flex;
    width: 36px;
    height: 36px;
    align-items: center;
    justify-content: center;
    padding: 0;
    border: 1px solid transparent;
    border-radius: 10px;
    background: transparent;
    font-size: 26px;
    line-height: 1;
    cursor: pointer;
    transform: translate(-50%, -50%);
    transition: .15s;
    &:hover { background: rgba(255, 255, 255, .8); }
    &.selected {
        border-color: #6366f1;
        background: rgba(99, 102, 241, .1);
        box-shadow: 0 0 0 3px rgba(99, 102, 241, .12);
    }
}
.hvIconCheck {
    position: absolute;
    top: -5px;
    right: -5px;
    display: flex;
    width: 15px;
    height: 15px;
    align-items: center;
    justify-content: center;
    border-radius: 50%;
    background: #4f46e5;
    color: #fff;
    font-size: 9px;
    font-style: normal;
}
.hvIconCounter { margin-top: 8px; text-align: center; color: #64748b; font-size: 11px; }
.hvTextStage { height: 110px; border: 1px solid #dbe3ff; }
.hvTextInput {
    display: block;
    width: 320px;
    max-width: 100%;
    box-sizing: border-box;
    margin: 14px auto 0;
    padding: 11px 14px;
    border: 1px solid #cbd5e1;
    border-radius: 10px;
    outline: none;
    color: #111827;
    font-size: 18px;
    font-weight: 700;
    letter-spacing: .14em;
    text-align: center;
    text-transform: uppercase;
    &:focus { border-color: #6366f1; box-shadow: 0 0 0 3px rgba(99, 102, 241, .13); }
}
.hvMessage {
    margin-top: 12px;
    padding: 8px 10px;
    border-radius: 8px;
    background: #fef2f2;
    color: #b91c1c;
    font-size: 12px;
}
.hvSubmit {
    display: block;
    width: 100%;
    margin-top: 16px;
    padding: 11px 16px;
    border: none;
    border-radius: 10px;
    background: linear-gradient(100deg, #4f46e5, #6366f1 55%, #7c3aed);
    color: #fff;
    font-size: 14px;
    font-weight: 600;
    cursor: pointer;
    box-shadow: 0 8px 18px rgba(79, 70, 229, .22);
    &:disabled { opacity: .55; cursor: not-allowed; box-shadow: none; }
}
.hvRetry { background: #64748b; box-shadow: none; }
.hvLoading,
.hvErrorState {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 12px;
    padding: 36px 0 16px;
    color: #64748b;
    font-size: 13px;
}
.hvSpinner {
    width: 20px;
    height: 20px;
    border: 2px solid #c7d2fe;
    border-top-color: #4f46e5;
    border-radius: 50%;
    animation: hvSpin .8s linear infinite;
}
.hvErrorState p { margin: 0; }
@keyframes hvSpin { to { transform: rotate(360deg); } }
</style>
