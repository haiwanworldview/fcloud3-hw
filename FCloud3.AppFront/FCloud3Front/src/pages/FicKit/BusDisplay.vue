<script setup lang="ts">
import { computed, onMounted, onUnmounted, reactive, ref, useTemplateRef, watch } from 'vue';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';

type StyleId = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9;
type ExportFormat = 'png' | 'webp';

const styleOptions: StyleId[] = [1, 2, 3, 4, 5, 6, 7, 8, 9];
const idenStore = useIdentityInfoStore();
const canUse = computed(() => idenStore.iden.Id > 0 && idenStore.iden.Type >= UserType.Member);

const styleId = ref<StyleId>(1);
const exportFormat = ref<ExportFormat>('png');
const canvas = useTemplateRef<HTMLCanvasElement>('displayCanvas');
const rendering = ref(false);
const form = reactive({
    startCn: '起点站',
    startEn: 'Departure',
    endCn: '终点站',
    endEn: 'Terminal',
    route: '1726',
    nextCn: '下一站名',
    nextEn: 'Next Stop Name'
});

const DESIGN_W = 1600;
const DESIGN_H = 400;
const EXPORT_SCALE = 2;

const ORANGE = '#ff8a00';
const BLUE = '#35a6f4';
const RED = '#ff1f1f';
const YELLOW = '#ffd21f';
const WHITE = '#f2f2f2';
const FONT_CN = '"AuraDianZhenSong"';
const FONT_DIGIT = '"Calculatrix"';

function setFont(ctx: CanvasRenderingContext2D, size: number, family: string) {
    ctx.font = `${size}px ${family}`;
}

/** 在限定宽度内自动缩小字号，避免长站名溢出 */
function fitText(
    ctx: CanvasRenderingContext2D,
    text: string,
    x: number,
    y: number,
    maxWidth: number,
    size: number,
    family: string,
    color: string,
    align: CanvasTextAlign = 'left',
    minSize = 24
) {
    if (!text) return;
    let current = size;
    while (current > minSize) {
        setFont(ctx, current, family);
        if (ctx.measureText(text).width <= maxWidth) break;
        current -= 2;
    }
    setFont(ctx, current, family);
    ctx.fillStyle = color;
    ctx.textAlign = align;
    ctx.fillText(text, x, y);
}

function drawDisplay(ctx: CanvasRenderingContext2D) {
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, DESIGN_W, DESIGN_H);
    ctx.textBaseline = 'alphabetic';

    const route = form.route.trim();
    const startCn = form.startCn.trim();
    const startEn = form.startEn.trim();
    const endCn = form.endCn.trim();
    const endEn = form.endEn.trim();
    const nextCn = form.nextCn.trim();
    const nextEn = form.nextEn.trim();

    switch (styleId.value) {
        case 1:
            fitText(ctx, route, 42, 285, 340, 190, FONT_CN, ORANGE);
            fitText(ctx, '>>', 386, 270, 150, 112, FONT_CN, WHITE);
            fitText(ctx, endCn, 565, 268, 1000, 178, FONT_CN, ORANGE);
            fitText(ctx, endEn, 565, 366, 1000, 84, FONT_CN, BLUE);
            break;
        case 2:
            fitText(ctx, startCn, 55, 286, 460, 120, FONT_CN, RED);
            ctx.fillStyle = '#26301b';
            ctx.fillRect(548, 112, 480, 224);
            fitText(ctx, route, 788, 300, 410, 225, FONT_DIGIT, RED, 'center', 70);
            fitText(ctx, endCn, 1545, 286, 500, 120, FONT_CN, RED, 'right');
            break;
        case 3:
            fitText(ctx, startCn, 35, 232, 620, 148, FONT_CN, BLUE);
            fitText(ctx, startEn, 35, 330, 620, 82, FONT_CN, YELLOW);
            fitText(ctx, route, 800, 286, 400, 155, FONT_CN, ORANGE, 'center');
            fitText(ctx, '>>>>>>>>>>>>>>>>', 800, 372, 520, 40, FONT_CN, RED, 'center');
            fitText(ctx, endCn, 1565, 232, 610, 148, FONT_CN, BLUE, 'right');
            fitText(ctx, endEn, 1565, 330, 610, 82, FONT_CN, YELLOW, 'right');
            break;
        case 4:
            fitText(ctx, route, 40, 286, 300, 158, FONT_CN, ORANGE);
            fitText(ctx, startCn, 590, 224, 430, 132, FONT_CN, BLUE, 'center');
            fitText(ctx, startEn, 590, 322, 430, 78, FONT_CN, YELLOW, 'center');
            fitText(ctx, '>>', 840, 272, 110, 92, FONT_CN, RED, 'center');
            fitText(ctx, endCn, 1565, 224, 430, 132, FONT_CN, BLUE, 'right');
            fitText(ctx, endEn, 1565, 322, 430, 78, FONT_CN, YELLOW, 'right');
            break;
        case 5:
            fitText(ctx, route, 40, 286, 280, 150, FONT_CN, RED);
            fitText(ctx, '下一站', 690, 170, 470, 46, FONT_CN, RED, 'center');
            fitText(ctx, nextCn, 690, 276, 470, 112, FONT_CN, BLUE, 'center');
            fitText(ctx, nextEn, 690, 370, 470, 74, FONT_CN, YELLOW, 'center');
            fitText(ctx, '>>', 1010, 270, 110, 92, FONT_CN, RED, 'center');
            fitText(ctx, endCn, 1565, 270, 430, 112, FONT_CN, BLUE, 'right');
            fitText(ctx, endEn, 1565, 370, 430, 74, FONT_CN, YELLOW, 'right');
            break;
        case 6:
            fitText(ctx, route, 800, 304, 860, 250, FONT_DIGIT, RED, 'center', 80);
            break;
        case 7:
            fitText(ctx, '左转弯', 55, 274, 430, 138, FONT_CN, RED);
            fitText(ctx, route, 800, 292, 450, 175, FONT_CN, ORANGE, 'center');
            fitText(ctx, '<-', 1548, 270, 230, 92, FONT_CN, RED, 'right');
            break;
        case 8:
            fitText(ctx, '->', 55, 270, 230, 92, FONT_CN, RED);
            fitText(ctx, route, 800, 292, 450, 175, FONT_CN, ORANGE, 'center');
            fitText(ctx, '右转弯', 1548, 274, 430, 138, FONT_CN, RED, 'right');
            break;
        case 9:
            fitText(ctx, '刹车', 55, 274, 430, 138, FONT_CN, RED);
            fitText(ctx, route, 800, 292, 450, 175, FONT_CN, ORANGE, 'center');
            fitText(ctx, '请注意', 1548, 274, 430, 138, FONT_CN, RED, 'right');
            break;
    }
}

async function ensureFonts() {
    await document.fonts.load(`100px ${FONT_CN}`);
    await document.fonts.load(`100px ${FONT_DIGIT}`);
    await document.fonts.ready;
}

async function render() {
    const element = canvas.value;
    if (!element) return;
    rendering.value = true;
    try {
        await ensureFonts();
        element.width = DESIGN_W * EXPORT_SCALE;
        element.height = DESIGN_H * EXPORT_SCALE;
        const ctx = element.getContext('2d');
        if (!ctx) return;
        ctx.setTransform(EXPORT_SCALE, 0, 0, EXPORT_SCALE, 0, 0);
        drawDisplay(ctx);
    } finally {
        rendering.value = false;
    }
}

function toggleFormat() {
    exportFormat.value = exportFormat.value === 'png' ? 'webp' : 'png';
}

async function exportDisplay() {
    await ensureFonts();
    const element = canvas.value;
    if (!element) return;
    const format = exportFormat.value;
    const ext = format === 'webp' ? 'webp' : 'png';
    const mime = format === 'webp' ? 'image/webp' : 'image/png';
    const data = element.toDataURL(mime, 0.96);
    const link = document.createElement('a');
    link.href = data;
    link.download = `公交电显_样式${styleId.value}_${form.route || '未命名'}.${ext}`;
    link.click();
}

watch(form, render, { deep: true });
watch(styleId, render);

onMounted(async () => {
    setTitleTo('公交电显生成');
    await render();
});
onUnmounted(() => {
    recoverTitle();
});
</script>

<template>
<div v-if="!canUse" class="memberOnlyPage">
    <div class="memberOnlyCard">
        <div class="memberOnlyBadge">会员专属</div>
        <h1>公交电显生成</h1>
        <p>该工具仅对会员及以上用户开放。登录会员账号后即可使用。</p>
        <div class="memberOnlyActions">
            <RouterLink v-if="idenStore.iden.Id <= 0" to="/Login"><button class="primaryBtn">去登录</button></RouterLink>
            <RouterLink v-else to="/u"><button class="primaryBtn">前往会员设置</button></RouterLink>
        </div>
    </div>
</div>
<div v-else class="busDisplayPage">
    <div class="pageHead">
        <div>
            <h1>公交电显生成</h1>
            <p>输入线路和站点信息，选择样式后导出 PNG / WEBP 电显图。</p>
        </div>
        <span class="styleBadge">样式 {{ styleId }}</span>
    </div>

    <div class="workspace">
        <section class="formCard">
            <div class="fieldRow">
                <label for="displayStyle">样式</label>
                <select id="displayStyle" v-model.number="styleId" class="styleSelect">
                    <option v-for="option in styleOptions" :key="option" :value="option">
                        {{ option }}
                    </option>
                </select>
            </div>
            <div class="fieldRow">
                <label for="startCn">起点站中文名</label>
                <input id="startCn" v-model="form.startCn" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="startEn">起点站英文名</label>
                <input id="startEn" v-model="form.startEn" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="endCn">终点站中文名</label>
                <input id="endCn" v-model="form.endCn" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="endEn">终点站英文名</label>
                <input id="endEn" v-model="form.endEn" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="route">线路名</label>
                <input id="route" v-model="form.route" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="nextCn">下一站中文名</label>
                <input id="nextCn" v-model="form.nextCn" spellcheck="false" />
            </div>
            <div class="fieldRow">
                <label for="nextEn">下一站英文名</label>
                <input id="nextEn" v-model="form.nextEn" spellcheck="false" />
            </div>

            <div class="exportRow">
                <span class="exportTitle">导出电显</span>
                <span class="formatText" :class="{ active: exportFormat === 'png' }">PNG</span>
                <button
                    class="formatSwitch"
                    :class="{ webp: exportFormat === 'webp' }"
                    type="button"
                    aria-label="切换导出格式"
                    @click="toggleFormat"
                >
                    <span class="switchKnob"></span>
                </button>
                <span class="formatText" :class="{ active: exportFormat === 'webp' }">WEBP</span>
                <button class="exportButton" type="button" :disabled="rendering" @click="exportDisplay">
                    导出
                </button>
            </div>
        </section>

        <section class="previewCard">
            <div class="previewHeader">
                <span>预览</span>
                <span class="previewMeta">1600 × 400</span>
            </div>
            <div class="canvasShell">
                <canvas ref="displayCanvas" class="displayCanvas"></canvas>
            </div>
            <p class="previewNote">
                点阵字体与七段数码字体已加载。导出图片会使用 2 倍分辨率，建议直接使用下载文件。
            </p>
        </section>
    </div>
</div>
</template>

<style lang="scss">
@font-face {
    font-family: 'AuraDianZhenSong';
    src: url('/fonts/AuraDianZhenSong-2.ttf') format('truetype');
    font-display: swap;
}
@font-face {
    font-family: 'Calculatrix';
    src: url('/fonts/calculatrix-7-2.ttf') format('truetype');
    font-display: swap;
}
</style>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.memberOnlyPage {
    box-sizing: border-box;
    min-height: gv.$body-height;
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 30px;
    background:
        radial-gradient(circle at 18% 8%, rgba(64, 126, 255, 0.16), transparent 36%),
        linear-gradient(160deg, #edf3ff 0%, #f7f9ff 48%, #eef3fb 100%);
}
.memberOnlyCard {
    width: min(480px, 100%);
    padding: 34px 36px;
    border: 1px solid #dbe7ff;
    border-radius: 18px;
    background: rgba(255, 255, 255, .92);
    box-shadow: 0 18px 46px rgba(37, 99, 235, .12);
    text-align: center;
}
.memberOnlyBadge {
    display: inline-block;
    padding: 3px 10px;
    border-radius: 999px;
    background: #eff6ff;
    color: #2563eb;
    font-size: 12px;
    font-weight: 600;
}
.memberOnlyCard h1 {
    margin: 14px 0 10px;
    color: #172033;
    font-size: 26px;
}
.memberOnlyCard p {
    margin: 0 auto 22px;
    max-width: 360px;
    color: #64748b;
    font-size: 14px;
    line-height: 1.7;
}
.memberOnlyActions {
    display: flex;
    justify-content: center;
}
.memberOnlyActions button {
    padding: 8px 20px;
    border: none;
    border-radius: 8px;
    background: #2563eb;
    color: #fff;
    font-size: 14px;
    cursor: pointer;
}
.memberOnlyActions button:hover {
    background: #1d4ed8;
}
.busDisplayPage {
    box-sizing: border-box;
    min-height: gv.$body-height;
    padding: 26px 34px 42px;
    color: #172033;
    background:
        radial-gradient(circle at 12% 0%, rgba(64, 126, 255, 0.14), transparent 34%),
        linear-gradient(160deg, #edf3ff 0%, #f7f9ff 48%, #eef3fb 100%);
    overflow-y: auto;
}

.pageHead {
    display: flex;
    align-items: flex-start;
    justify-content: space-between;
    gap: 20px;
    width: min(1400px, 100%);
    margin: 0 auto 18px;

    h1 {
        margin: 0 0 7px;
        font-size: 30px;
        letter-spacing: 1px;
        color: #14233d;
    }

    p {
        margin: 0;
        font-size: 14px;
        color: #65728a;
    }
}

.styleBadge {
    flex-shrink: 0;
    padding: 7px 14px;
    border: 1px solid #bfd2f5;
    border-radius: 999px;
    background: rgba(255, 255, 255, 0.8);
    color: #31589c;
    font-size: 13px;
    font-weight: 700;
}

.workspace {
    display: grid;
    grid-template-columns: minmax(330px, 420px) minmax(0, 1fr);
    gap: 22px;
    align-items: start;
    width: min(1400px, 100%);
    margin: 0 auto;
}

.formCard,
.previewCard {
    border: 1px solid #dce6f6;
    border-radius: 16px;
    background: rgba(255, 255, 255, 0.9);
    box-shadow: 0 16px 40px rgba(30, 63, 120, 0.09);
}

.formCard {
    padding: 18px 20px 20px;
}

.fieldRow {
    display: grid;
    grid-template-columns: 112px minmax(0, 1fr);
    gap: 12px;
    align-items: center;
    margin-bottom: 12px;

    label {
        color: #1e3150;
        font-size: 14px;
        font-weight: 700;
        line-height: 1.3;
    }

    input,
    select {
        box-sizing: border-box;
        width: 100%;
        height: 38px;
        padding: 0 11px;
        border: 1px solid #cfdbee;
        border-radius: 9px;
        outline: none;
        color: #172033;
        background: #fff;
        font-size: 15px;
        transition: border-color 0.2s, box-shadow 0.2s;
    }

    input:focus,
    select:focus {
        border-color: #6b9cf4;
        box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.13);
    }

    select {
        cursor: pointer;
    }
}

.styleSelect {
    color: #fff !important;
    border-color: #234d8f !important;
    background: linear-gradient(145deg, #1d417d, #163566) !important;
    font-weight: 700;
}

.exportRow {
    display: flex;
    align-items: center;
    gap: 9px;
    margin-top: 19px;
    padding-top: 18px;
    border-top: 1px dashed #d4e0f2;
}

.exportTitle {
    margin-right: 4px;
    color: #1e3150;
    font-size: 14px;
    font-weight: 700;
    white-space: nowrap;
}

.formatText {
    color: #8a94a6;
    font-size: 13px;
    font-weight: 700;
    transition: color 0.2s;

    &.active {
        color: #ef2020;
    }
}

.formatSwitch {
    position: relative;
    width: 52px;
    height: 26px;
    margin: 0;
    padding: 0;
    border: 2px solid #244d8c;
    border-radius: 999px;
    background: #fff;
    cursor: pointer;
    transition: background 0.25s;

    &.webp {
        background: #fff;
    }
}

.switchKnob {
    position: absolute;
    top: 1px;
    left: 1px;
    width: 20px;
    height: 20px;
    border-radius: 50%;
    background: #ef2020;
    transition: transform 0.25s ease;
}

.formatSwitch.webp .switchKnob {
    transform: translateX(26px);
}

.exportButton {
    height: 38px;
    margin-left: auto;
    padding: 0 22px;
    border: none;
    border-radius: 999px;
    color: #fff;
    background: linear-gradient(145deg, #2d5ea8, #214a8b);
    box-shadow: 0 8px 18px rgba(33, 74, 139, 0.24);
    font-size: 15px;
    font-weight: 700;
    cursor: pointer;
    transition: transform 0.2s, box-shadow 0.2s, opacity 0.2s;

    &:hover:not(:disabled) {
        transform: translateY(-1px);
        box-shadow: 0 11px 24px rgba(33, 74, 139, 0.3);
    }

    &:disabled {
        opacity: 0.55;
        cursor: wait;
    }
}

.previewCard {
    padding: 18px;
}

.previewHeader {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 12px;
    color: #1e3150;
    font-size: 15px;
    font-weight: 700;
}

.previewMeta {
    color: #8b98ab;
    font-size: 12px;
    font-weight: 500;
}

.canvasShell {
    padding: 10px;
    border-radius: 12px;
    background: #050505;
    box-shadow: inset 0 0 30px rgba(255, 138, 0, 0.05);
}

.displayCanvas {
    display: block;
    width: 100%;
    height: auto;
    aspect-ratio: 4 / 1;
    border-radius: 5px;
    background: #000;
}

.previewNote {
    margin: 12px 2px 0;
    color: #728097;
    font-size: 12px;
    line-height: 1.6;
}

@media screen and (max-width: 1050px) {
    .busDisplayPage {
        padding: 20px 16px 34px;
    }

    .workspace {
        grid-template-columns: 1fr;
    }

    .pageHead h1 {
        font-size: 26px;
    }
}

@media screen and (max-width: 560px) {
    .pageHead {
        align-items: center;
    }

    .fieldRow {
        grid-template-columns: 1fr;
        gap: 5px;
    }

    .exportRow {
        flex-wrap: wrap;
    }

    .exportButton {
        margin-left: 0;
    }
}
</style>
