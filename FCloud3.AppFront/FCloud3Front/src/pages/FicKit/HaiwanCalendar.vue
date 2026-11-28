<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { useMainDivDisplayStore } from '@/utils/globalStores/mainDivDisplay';
import { storeToRefs } from 'pinia';

const YEARS_TO_ADD = 1647;
const weekdays = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];

const { restrictContentMaxWidth } = storeToRefs(useMainDivDisplayStore());
const now = ref(new Date());
const gregorianInput = ref('');
const haiwanInput = ref('');
let timer: number | undefined;

function pad(value: number) {
    return String(value).padStart(2, '0');
}

function toInputValue(date: Date) {
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

function parseInput(value: string): Date | null {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
    if (!match)
        return null;
    const year = Number.parseInt(match[1], 10);
    const month = Number.parseInt(match[2], 10);
    const day = Number.parseInt(match[3], 10);
    const date = new Date(year, month - 1, day, 12, 0, 0, 0);
    if (date.getFullYear() !== year || date.getMonth() !== month - 1 || date.getDate() !== day)
        return null;
    return date;
}

function shiftYears(date: Date, years: number) {
    const shifted = new Date(date);
    shifted.setFullYear(shifted.getFullYear() + years);
    return shifted;
}

function formatDate(date: Date) {
    return `${date.getFullYear()} 年 ${date.getMonth() + 1} 月 ${date.getDate()} 日`;
}

function formatDateTime(date: Date) {
    return `${formatDate(date)} ${weekdays[date.getDay()]} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`;
}

const gregorianNow = computed(() => formatDateTime(now.value));
const haiwanNow = computed(() => formatDateTime(shiftYears(now.value, YEARS_TO_ADD)));

const gregorianToHaiwan = computed(() => {
    const date = parseInput(gregorianInput.value);
    if (!date)
        return null;
    return shiftYears(date, YEARS_TO_ADD);
});

const haiwanToGregorian = computed(() => {
    const date = parseInput(haiwanInput.value);
    if (!date)
        return null;
    const result = shiftYears(date, -YEARS_TO_ADD);
    if (result.getFullYear() < 1)
        return null;
    return result;
});

function resetGregorianToday() {
    gregorianInput.value = toInputValue(now.value);
}

function resetHaiwanToday() {
    haiwanInput.value = toInputValue(shiftYears(now.value, YEARS_TO_ADD));
}

onMounted(() => {
    setTitleTo('海岏历换算');
    restrictContentMaxWidth.value = false;
    resetGregorianToday();
    resetHaiwanToday();
    timer = window.setInterval(() => {
        now.value = new Date();
    }, 1000);
});

onUnmounted(() => {
    if (timer)
        window.clearInterval(timer);
    recoverTitle();
    restrictContentMaxWidth.value = true;
});
</script>

<template>
    <div class="calendarPage">
        <div class="pageGlow pageGlowTop"></div>
        <div class="pageGlow pageGlowBottom"></div>

        <header class="pageHead">
            <div class="headIcon">历</div>
            <div>
                <h1>海岏历换算</h1>
                <p>公元纪年法 ⇄ 海岏纪年法，沿用公历月日与星期，仅年份相差 1647 年</p>
            </div>
        </header>

        <section class="livePanel">
            <div class="liveCard">
                <div class="cardLabel"><span class="dot green"></span>公元纪年法时间</div>
                <div class="liveDate">{{ gregorianNow.split(' ').slice(0, 6).join(' ') }}</div>
                <div class="liveClock">{{ gregorianNow.split(' ').slice(6).join(' ') }}</div>
            </div>
            <div class="liveArrow">↓ <span>+1647 年</span></div>
            <div class="liveCard future">
                <div class="cardLabel"><span class="dot purple"></span>海岏纪年法时间</div>
                <div class="liveDate">{{ haiwanNow.split(' ').slice(0, 6).join(' ') }}</div>
                <div class="liveClock">{{ haiwanNow.split(' ').slice(6).join(' ') }}</div>
            </div>
        </section>

        <section class="converterGrid">
            <div class="converterCard">
                <div class="converterHead">
                    <div>
                        <span class="tag greenTag">公元 → 海岏</span>
                        <h2>公历日期换算</h2>
                    </div>
                    <button class="todayBtn" @click="resetGregorianToday">回到今天</button>
                </div>
                <label class="fieldLabel" for="gregorianDate">公元纪年法日期</label>
                <input id="gregorianDate" v-model="gregorianInput" class="dateInput" type="date" min="0001-01-01" max="9999-12-31">
                <div v-if="gregorianToHaiwan" class="resultBox">
                    <div class="resultYear">{{ gregorianToHaiwan.getFullYear() }} <span>年</span></div>
                    <div class="resultDetail">{{ formatDate(gregorianToHaiwan) }} · {{ weekdays[gregorianToHaiwan.getDay()] }}</div>
                </div>
                <div v-else class="resultBox empty">请输入有效的公元日期</div>
            </div>

            <div class="swapBadge">⇄</div>

            <div class="converterCard futureCard">
                <div class="converterHead">
                    <div>
                        <span class="tag purpleTag">海岏 → 公元</span>
                        <h2>海岏日期反算</h2>
                    </div>
                    <button class="todayBtn" @click="resetHaiwanToday">回到海岏今天</button>
                </div>
                <label class="fieldLabel" for="haiwanDate">海岏纪年法日期</label>
                <input id="haiwanDate" v-model="haiwanInput" class="dateInput" type="date" min="1648-01-01" max="9999-12-31">
                <div v-if="haiwanToGregorian" class="resultBox">
                    <div class="resultYear">{{ haiwanToGregorian.getFullYear() }} <span>年</span></div>
                    <div class="resultDetail">{{ formatDate(haiwanToGregorian) }} · {{ weekdays[haiwanToGregorian.getDay()] }}</div>
                </div>
                <div v-else class="resultBox empty">请输入有效的海岏日期（不早于 1648 年）</div>
            </div>
        </section>

        <footer class="pageFoot">
            海岏历 海岏纪年法换算器 · 原工具规则由 chip127 提供 · 已合并进本站
        </footer>
    </div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.calendarPage {
    position: relative;
    box-sizing: border-box;
    min-height: gv.$body-height;
    padding: 34px clamp(20px, 4vw, 56px) 46px;
    overflow: hidden auto;
    color: #eef2ff;
    background:
        radial-gradient(circle at 12% -10%, rgba(99, 102, 241, .34), transparent 34%),
        radial-gradient(circle at 92% 8%, rgba(168, 85, 247, .2), transparent 30%),
        linear-gradient(135deg, #0f172a 0%, #1e1b4b 50%, #312e81 100%);
}
.pageGlow {
    position: absolute;
    width: 320px;
    height: 320px;
    border-radius: 50%;
    filter: blur(90px);
    pointer-events: none;
    opacity: .55;
}
.pageGlowTop { top: -180px; right: -80px; background: rgba(99, 102, 241, .5); }
.pageGlowBottom { bottom: -200px; left: -120px; background: rgba(59, 130, 246, .32); }
.pageHead {
    position: relative;
    z-index: 1;
    display: flex;
    gap: 16px;
    align-items: center;
    width: min(1080px, 100%);
    margin: 0 auto 22px;
}
.headIcon {
    display: flex;
    width: 52px;
    height: 52px;
    flex: 0 0 auto;
    align-items: center;
    justify-content: center;
    border: 1px solid rgba(165, 180, 252, .4);
    border-radius: 50%;
    background: rgba(99, 102, 241, .2);
    color: #c7d2fe;
    font-size: 22px;
    font-weight: 700;
}
.pageHead h1 {
    margin: 0 0 5px;
    font-size: 30px;
    letter-spacing: .02em;
    background: linear-gradient(90deg, #dbeafe, #e9d5ff 55%, #fbcfe8);
    -webkit-background-clip: text;
    background-clip: text;
    color: transparent;
}
.pageHead p {
    margin: 0;
    color: rgba(199, 210, 254, .72);
    font-size: 13px;
}
.livePanel {
    position: relative;
    z-index: 1;
    display: grid;
    grid-template-columns: 1fr 54px 1fr;
    gap: 12px;
    align-items: center;
    width: min(1080px, 100%);
    margin: 0 auto 22px;
}
.liveCard {
    box-sizing: border-box;
    padding: 20px 22px;
    border: 1px solid rgba(255, 255, 255, .12);
    border-left: 4px solid rgba(52, 211, 153, .6);
    border-radius: 18px;
    background: rgba(255, 255, 255, .055);
    box-shadow: 0 14px 38px rgba(2, 6, 23, .28);
    backdrop-filter: blur(16px);
}
.liveCard.future {
    border-left-color: rgba(192, 132, 252, .65);
    background: linear-gradient(135deg, rgba(88, 28, 135, .26), rgba(49, 46, 129, .2));
}
.cardLabel {
    display: flex;
    align-items: center;
    gap: 8px;
    color: rgba(238, 242, 255, .8);
    font-size: 13px;
    font-weight: 600;
}
.dot { width: 7px; height: 7px; border-radius: 50%; }
.dot.green { background: #34d399; box-shadow: 0 0 10px rgba(52, 211, 153, .8); }
.dot.purple { background: #c084fc; box-shadow: 0 0 10px rgba(192, 132, 252, .8); }
.liveDate {
    margin-top: 12px;
    color: #f8fafc;
    font-size: 23px;
    font-weight: 700;
    letter-spacing: .01em;
}
.liveClock {
    margin-top: 4px;
    color: rgba(224, 231, 255, .76);
    font-size: 13px;
    font-variant-numeric: tabular-nums;
}
.liveArrow {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 3px;
    color: #a5b4fc;
    font-size: 20px;
}
.liveArrow span { color: rgba(165, 180, 252, .58); font-size: 10px; white-space: nowrap; }
.converterGrid {
    position: relative;
    z-index: 1;
    display: grid;
    grid-template-columns: 1fr 36px 1fr;
    gap: 12px;
    align-items: stretch;
    width: min(1080px, 100%);
    margin: 0 auto;
}
.converterCard {
    box-sizing: border-box;
    padding: 22px;
    border: 1px solid rgba(255, 255, 255, .12);
    border-radius: 20px;
    background: rgba(255, 255, 255, .055);
    box-shadow: 0 16px 44px rgba(2, 6, 23, .3);
    backdrop-filter: blur(16px);
}
.converterCard.futureCard {
    background: linear-gradient(145deg, rgba(88, 28, 135, .2), rgba(255, 255, 255, .04));
}
.converterHead {
    display: flex;
    align-items: flex-start;
    justify-content: space-between;
    gap: 12px;
    margin-bottom: 20px;
}
.tag {
    display: inline-block;
    padding: 3px 9px;
    border-radius: 999px;
    font-size: 11px;
    font-weight: 600;
}
.greenTag { background: rgba(16, 185, 129, .16); color: #6ee7b7; }
.purpleTag { background: rgba(168, 85, 247, .18); color: #e9d5ff; }
.converterHead h2 {
    margin: 9px 0 0;
    color: #f8fafc;
    font-size: 18px;
}
.todayBtn {
    flex: 0 0 auto;
    padding: 5px 10px;
    border: 1px solid rgba(199, 210, 254, .25);
    border-radius: 8px;
    background: rgba(255, 255, 255, .05);
    color: #c7d2fe;
    font-size: 11px;
    cursor: pointer;
}
.todayBtn:hover {
    border-color: rgba(199, 210, 254, .5);
    background: rgba(255, 255, 255, .1);
}
.fieldLabel {
    display: block;
    margin-bottom: 7px;
    color: rgba(224, 231, 255, .7);
    font-size: 12px;
}
.dateInput {
    width: 100%;
    box-sizing: border-box;
    padding: 11px 13px;
    border: 1px solid rgba(199, 210, 254, .25);
    border-radius: 11px;
    background: rgba(2, 6, 23, .38);
    color: #f8fafc;
    font: inherit;
    font-size: 15px;
    color-scheme: dark;
    outline: none;
}
.dateInput:focus {
    border-color: rgba(129, 140, 248, .7);
    box-shadow: 0 0 0 3px rgba(99, 102, 241, .16);
}
.resultBox {
    margin-top: 16px;
    padding: 18px 18px 16px;
    border: 1px solid rgba(165, 180, 252, .18);
    border-radius: 14px;
    background: rgba(15, 23, 42, .42);
    text-align: center;
}
.resultYear {
    color: #e9d5ff;
    font-size: 36px;
    font-weight: 700;
    line-height: 1.1;
    letter-spacing: .02em;
    text-shadow: 0 0 26px rgba(167, 139, 250, .35);
}
.resultYear span { color: rgba(233, 213, 255, .72); font-size: 16px; font-weight: 400; }
.resultDetail { margin-top: 7px; color: rgba(224, 231, 255, .68); font-size: 12px; }
.resultBox.empty { color: rgba(199, 210, 254, .55); font-size: 13px; }
.swapBadge {
    display: flex;
    align-items: center;
    justify-content: center;
    color: rgba(199, 210, 254, .65);
    font-size: 22px;
}
.pageFoot {
    position: relative;
    z-index: 1;
    width: min(1080px, 100%);
    margin: 24px auto 0;
    text-align: center;
    color: rgba(165, 180, 252, .46);
    font-size: 11px;
}
@media (max-width: 860px) {
    .livePanel,
    .converterGrid {
        grid-template-columns: 1fr;
    }
    .liveArrow,
    .swapBadge {
        height: 26px;
        flex-direction: row;
        gap: 8px;
        font-size: 18px;
    }
    .liveArrow span { margin-left: 4px; }
    .pageHead h1 { font-size: 25px; }
    .liveDate { font-size: 20px; }
    .resultYear { font-size: 30px; }
}
</style>
