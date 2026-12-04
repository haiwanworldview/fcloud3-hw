<script setup lang="ts">
import { nextTick, ref } from 'vue';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import type { QuickSearchResultItem } from '@/models/etc/quickSearch';

defineProps<{
    modelValue?: string
    placeholder?: string
    maxlength?: number
}>()
const emits = defineEmits<{
    (e:'update:modelValue', v:string):void
    (e:'enter'):void
}>()

const api = injectApi()
const idenStore = useIdentityInfoStore()
const inputEl = ref<HTMLInputElement>()
const mentionOpen = ref(false)
const keyword = ref('')
const candidates = ref<QuickSearchResultItem[]>([])
const searching = ref(false)
const activeIndex = ref(0)
let searchSeq = 0
let blurTimer: number | undefined

//输入框里光标前紧跟的 @xxx（xxx 为合法的用户名字符）
const mentionRegex = /@([A-Za-z0-9_\u4E00-\u9FA5]*)$/

function getMentionStart(el:HTMLInputElement):number{
    const pos = el.selectionStart ?? el.value.length
    const before = el.value.slice(0, pos)
    const m = before.match(mentionRegex)
    if(!m)
        return -1
    //@ 前必须是开头或分隔符，避免把邮箱等误判成提及
    const prev = before.length > m[0].length ? before[before.length - m[0].length - 1] : ''
    if(prev && !/[\s(（【[,，、。!！?？]/.test(prev))
        return -1
    return pos - m[1].length - 1
}

function close(){
    mentionOpen.value = false
    candidates.value = []
    keyword.value = ''
}

async function search(kw:string){
    const seq = ++searchSeq
    if(kw.trim().length === 0){
        searching.value = false
        candidates.value = []
        activeIndex.value = 0
        return
    }
    searching.value = true
    const res = await api.etc.quickSearch.userName(kw)
    if(seq !== searchSeq)
        return
    searching.value = false
    const selfId = idenStore.iden?.Id ?? 0
    candidates.value = (res?.Items ?? [])
        .filter(x => x.Id !== selfId)
        .slice(0, 8)
    activeIndex.value = 0
}

function onInput(e:Event){
    const el = e.target as HTMLInputElement
    emits('update:modelValue', el.value)
    const start = getMentionStart(el)
    if(start < 0){
        close()
        return
    }
    const kw = el.value.slice(start + 1, el.selectionStart ?? el.value.length)
    keyword.value = kw
    mentionOpen.value = true
    search(kw)
}

async function pick(item:QuickSearchResultItem){
    const el = inputEl.value
    if(!el)
        return
    const start = getMentionStart(el)
    const pos = el.selectionStart ?? el.value.length
    const insert = `@${item.Name}`
    const before = el.value.slice(0, start < 0 ? pos : start)
    const after = el.value.slice(pos)
    emits('update:modelValue', before + insert + ' ' + after)
    close()
    await nextTick()
    el.focus()
    const caret = before.length + insert.length + 1
    el.setSelectionRange(caret, caret)
}

function onKeydown(e:KeyboardEvent){
    if(mentionOpen.value){
        const count = candidates.value.length
        if(e.key === 'ArrowDown' && count > 0){
            e.preventDefault()
            activeIndex.value = (activeIndex.value + 1) % count
            return
        }
        if(e.key === 'ArrowUp' && count > 0){
            e.preventDefault()
            activeIndex.value = (activeIndex.value - 1 + count) % count
            return
        }
        if(e.key === 'Escape'){
            e.preventDefault()
            close()
            return
        }
        if(e.key === 'Enter' && !e.isComposing){
            e.preventDefault()
            const target = candidates.value[activeIndex.value]
            if(target)
                pick(target)
            close()
            return
        }
    }
    if(e.key === 'Enter' && !e.isComposing){
        e.preventDefault()
        emits('enter')
    }
}

function onBlur(){
    blurTimer = window.setTimeout(() => close(), 150)
}
function onFocus(){
    if(blurTimer)
        window.clearTimeout(blurTimer)
}
</script>

<template>
<div class="mentionBox">
    <input
        ref="inputEl"
        :value="modelValue ?? ''"
        :placeholder="placeholder"
        :maxlength="maxlength"
        spellcheck="false"
        @input="onInput"
        @keydown="onKeydown"
        @blur="onBlur"
        @focus="onFocus"
    />
    <div v-if="mentionOpen" class="mentionPanel" @mousedown.prevent>
        <div class="mentionHead">
            选择要@的成员<span v-if="keyword">（{{ keyword }}）</span>
        </div>
        <div v-if="searching" class="mentionEmpty">搜索中…</div>
        <div v-else-if="!keyword" class="mentionEmpty">输入名字筛选成员</div>
        <div v-else-if="candidates.length === 0" class="mentionEmpty">没有匹配的成员</div>
        <button
            v-for="(c, i) in candidates"
            :key="c.Id"
            class="mentionItem"
            :class="{active: i === activeIndex}"
            @mouseenter="activeIndex = i"
            @click="pick(c)"
        >
            <span class="mentionName">{{ c.Name }}</span>
            <span class="mentionId">ID:{{ c.Id }}</span>
        </button>
        <div class="mentionTip">输入 @ 后可筛选名字，点选或按回车插入</div>
    </div>
</div>
</template>

<style scoped lang="scss">
.mentionBox{
    position: relative;
    flex-grow: 1;
    display: flex;
    input{
        width: 100%;
        padding: 4px;
        box-sizing: border-box;
    }
}
.mentionPanel{
    position: absolute;
    left: 0;
    bottom: calc(100% + 4px);
    z-index: 30;
    width: 260px;
    box-sizing: border-box;
    max-height: 260px;
    overflow-y: auto;
    overflow-x: hidden;
    background-color: #fff;
    border: 1px solid #dbe3ef;
    border-radius: 8px;
    box-shadow: 0 8px 24px rgba(15, 40, 80, 0.16);
    padding: 4px;
}
.mentionHead{
    font-size: 12px;
    color: #64748b;
    padding: 4px 8px 6px;
    border-bottom: 1px dashed #e2e8f0;
    margin-bottom: 4px;
}
.mentionEmpty{
    font-size: 13px;
    color: #94a3b8;
    padding: 10px 8px;
    text-align: center;
}
.mentionItem{
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    width: 100%;
    box-sizing: border-box;
    padding: 5px 8px;
    border: none;
    background: transparent;
    border-radius: 6px;
    cursor: pointer;
    text-align: left;
    &.active{
        background-color: #eff6ff;
    }
    .mentionName{
        font-size: 13px;
        color: #1e293b;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .mentionId{
        font-size: 11px;
        color: #94a3b8;
        flex-shrink: 0;
    }
}
.mentionTip{
    font-size: 11px;
    color: #aab4c4;
    padding: 6px 8px 2px;
    border-top: 1px dashed #e2e8f0;
    margin-top: 4px;
}
</style>
