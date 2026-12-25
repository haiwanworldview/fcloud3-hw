<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref } from 'vue';
import { isFireFox } from '@/utils/browserInfo';
import { injectSearchHighlightStyles } from '@/utils/wikiSource/wikiSourceHighlightStyles';
import { customScrollTo } from '@/utils/wikiView/customScrollTo';

interface BodyMatch {
    node: Text;
    start: number;
    end: number;
    snippet: string;
}

const props = defineProps<{
    /** 词条正文容器（.paras），搜索只在该容器内进行 */
    rootEl: HTMLElement | null;
    /** 用于纵向滚动的外层滚动容器（.wikiView） */
    scrollEl: HTMLElement | null;
}>()

const open = ref(false);
const keyword = ref('');
const searched = ref(false);
const matches = ref<BodyMatch[]>([]);
const ranges: Range[] = [];
const activeIdx = ref(-1);
let debounceTimer = 0;

const matchCount = computed(() => matches.value.length);

function walkTextNodes(root: HTMLElement, cb: (node: Text) => void) {
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, {
        acceptNode(n) {
            const text = n.textContent || '';
            if (!text.trim()) return NodeFilter.FILTER_REJECT;
            const p = n.parentElement;
            if (p && ['SCRIPT', 'STYLE', 'NOSCRIPT'].includes(p.tagName)) return NodeFilter.FILTER_REJECT;
            return NodeFilter.FILTER_ACCEPT;
        }
    });
    let node: Text | null;
    while ((node = walker.nextNode() as Text | null)) {
        cb(node);
    }
}

function makeRange(node: Text, start: number, end: number): Range {
    const r = document.createRange();
    r.setStart(node, start);
    r.setEnd(node, end);
    return r;
}

function clearHighlights() {
    ranges.length = 0;
    if (!isFireFox) {
        CSS.highlights.clear();
    }
}

function find() {
    clearHighlights();
    matches.value = [];
    activeIdx.value = -1;
    searched.value = true;
    const root = props.rootEl;
    const kw = keyword.value.trim();
    if (!root || !kw) return;

    const lower = kw.toLowerCase();
    walkTextNodes(root, (node) => {
        const text = node.textContent || '';
        let cursor = 0;
        while (true) {
            const found = text.toLowerCase().indexOf(lower, cursor);
            if (found === -1) break;
            const end = found + kw.length;
            ranges.push(makeRange(node, found, end));
            const snippet = text.slice(Math.max(0, found - 16), Math.min(text.length, end + 16));
            matches.value.push({ node, start: found, end, snippet });
            cursor = end;
        }
    });

    if (!isFireFox && ranges.length) {
        injectSearchHighlightStyles();
        CSS.highlights.set('target', new Highlight(...ranges));
    }
    if (matches.value.length > 0) jumpTo(0);
}

function jumpTo(idx: number) {
    if (!matches.value.length) return;
    const total = matches.value.length;
    activeIdx.value = ((idx % total) + total) % total;
    const match = matches.value[activeIdx.value];
    const range = ranges[activeIdx.value];
    if (!match || !range) return;
    const scrollRoot = props.scrollEl;
    if (scrollRoot) {
        const rect = range.getBoundingClientRect();
        const top = scrollRoot.scrollTop + rect.top;
        customScrollTo(scrollRoot, top - 80);
    }
}

function step(delta: number) {
    if (activeIdx.value < 0) {
        jumpTo(delta > 0 ? 0 : matchCount.value - 1);
    } else {
        jumpTo(activeIdx.value + delta);
    }
}

function onInput() {
    window.clearTimeout(debounceTimer);
    debounceTimer = window.setTimeout(() => find(), 180);
}

function toggle() {
    open.value = !open.value;
    if (open.value) {
        nextTick(() => {
            if (keyword.value.trim()) find();
        });
    } else {
        clearHighlights();
    }
}

function close() {
    open.value = false;
    clearHighlights();
}

onUnmounted(() => {
    clearHighlights();
    window.clearTimeout(debounceTimer);
});

defineExpose({ toggle, close });
</script>

<template>
    <aside class="bodyFind" :class="{open}">
        <div class="findHead">
            <span class="findTitle">正文内搜索</span>
            <button class="closeBtn" @click="close" title="关闭">×</button>
        </div>
        <div class="findInputRow">
            <input v-model="keyword" maxlength="32" placeholder="输入要查找的词"
                @keydown.enter="find" @input="onInput" />
            <button class="primary" @click="find">查找</button>
        </div>
        <div class="findMeta" v-if="searched">
            <span v-if="matchCount > 0">{{ matchCount }} 处匹配</span>
            <span v-else>未找到匹配内容</span>
        </div>
        <div class="findList" v-if="matchCount > 0">
            <div v-for="(m, idx) in matches" :key="idx" class="findItem"
                :class="{ active: idx === activeIdx }" @click="jumpTo(idx)">
                <span class="mark">{{ idx + 1 }}</span>
                <span class="snippet">…{{ m.snippet }}…</span>
            </div>
        </div>
        <div class="findNav" v-if="matchCount > 1">
            <button @click="step(-1)">上一个</button>
            <button @click="step(1)">下一个</button>
        </div>
    </aside>
</template>

<style scoped lang="scss">
.bodyFind {
    position: fixed;
    right: 15px;
    bottom: 150px;
    width: 280px;
    max-width: calc(100vw - 30px);
    background-color: white;
    border-radius: 10px;
    box-shadow: 0 4px 18px rgba(0, 0, 0, 0.25);
    z-index: 1002;
    padding: 10px;
    display: none;
    flex-direction: column;
    gap: 8px;
    max-height: 60vh;
}
.bodyFind.open {
    display: flex;
}
.findHead {
    display: flex;
    align-items: center;
    justify-content: space-between;
}
.findTitle {
    font-size: 15px;
    font-weight: 600;
}
.closeBtn {
    border: none;
    background: transparent;
    font-size: 18px;
    line-height: 1;
    cursor: pointer;
    color: #64748b;
    padding: 2px 6px;
    border-radius: 6px;
    &:hover {
        background-color: #f1f5f9;
    }
}
.findInputRow {
    display: flex;
    gap: 6px;
    input {
        flex: 1;
        min-width: 0;
        padding: 6px 10px;
        border: 1px solid #cbd5e1;
        border-radius: 6px;
        font-size: 14px;
        outline: none;
        &:focus {
            border-color: #2563eb;
        }
    }
    button {
    padding: 6px 12px;
    border: 1px solid #cbd5e1;
    background: #f8fafc;
    border-radius: 6px;
    cursor: pointer;
    font-size: 13px;
    &.primary {
        background: #2563eb;
        color: white;
        border-color: #2563eb;
    }
    }
}
.findMeta {
    font-size: 12px;
    color: #64748b;
}
.findList {
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 6px;
}
.findItem {
    display: flex;
    gap: 8px;
    padding: 6px 8px;
    border-radius: 6px;
    cursor: pointer;
    background: #f8fafc;
    &.active {
        background: #dbeafe;
    }
    .mark {
        flex-shrink: 0;
        font-size: 12px;
        color: #2563eb;
        min-width: 16px;
    }
    .snippet {
        font-size: 13px;
        color: #334155;
        line-height: 1.5;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
}
.findNav {
    display: flex;
    gap: 8px;
    button {
        flex: 1;
        padding: 6px 0;
        border: 1px solid #cbd5e1;
        background: #f8fafc;
        color: #334155;
        border-radius: 6px;
        cursor: pointer;
        font-size: 13px;
        &:hover {
            background: #eef2f7;
        }
    }
}
</style>
