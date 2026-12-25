<script setup lang="ts">
import { nextTick, ref } from 'vue';
import { injectApi } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import type { QuickSearchResultItem } from '@/models/etc/quickSearch';
import { stickers, stickerToken } from '@/utils/stickers';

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
const fileInputEl = ref<HTMLInputElement>()

// @成员 候选面板
const mentionOpen = ref(false)
const keyword = ref('')
const candidates = ref<QuickSearchResultItem[]>([])
const searching = ref(false)
const activeIndex = ref(0)
// 斜杠快捷面板
const slashOpen = ref(false)
const slashIndex = ref(0)
// 表情面板
const stickerOpen = ref(false)
const uploading = ref(false)
let searchSeq = 0
let blurTimer: number | undefined

interface SlashCommand {
    key: 'image' | 'sticker' | 'mention'
    icon: string
    label: string
    desc: string
}
const commands: SlashCommand[] = [
    { key: 'image', icon: '🖼️', label: '发送图片', desc: '上传一张图片' },
    { key: 'sticker', icon: '😀', label: '表情', desc: '选择表情包' },
    { key: 'mention', icon: '@', label: '@成员', desc: '提醒成员' },
]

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

// 光标前紧跟一个单独的 / 命令符（开头或空白之后）
function getSlashStart(el:HTMLInputElement):number{
    const pos = el.selectionStart ?? el.value.length
    const before = el.value.slice(0, pos)
    if(!/(?:^|\s)\/$/.test(before))
        return -1
    return pos - 1
}

function closeMention(){ mentionOpen.value = false; candidates.value = []; keyword.value = '' }
function closeSlash(){ slashOpen.value = false; slashIndex.value = 0 }
function closeSticker(){ stickerOpen.value = false }
function close(){ closeMention(); closeSlash(); closeSticker() }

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
    const mStart = getMentionStart(el)
    if(mStart >= 0){
        closeSlash(); closeSticker()
        const kw = el.value.slice(mStart + 1, el.selectionStart ?? el.value.length)
        keyword.value = kw
        mentionOpen.value = true
        search(kw)
        return
    }
    if(getSlashStart(el) >= 0){
        closeMention(); closeSticker()
        slashOpen.value = true
        return
    }
    close()
}

function insertToken(token:string){
    const el = inputEl.value
    if(!el)
        return
    const pos = el.selectionStart ?? el.value.length
    const slash = getSlashStart(el)
    const start = slash >= 0 ? slash : pos
    const before = el.value.slice(0, start)
    const after = el.value.slice(pos)
    const sepBefore = before && !/\s$/.test(before) ? ' ' : ''
    const sepAfter = after && !/^\s/.test(after) ? ' ' : ''
    emits('update:modelValue', before + sepBefore + token + sepAfter + after)
    close()
    void nextTick(() => {
        el.focus()
        const caret = before.length + sepBefore.length + token.length + sepAfter.length
        el.setSelectionRange(caret, caret)
    })
}

async function onPickCommand(cmd: SlashCommand){
    if(cmd.key === 'image'){
        closeSlash()
        fileInputEl.value?.click()
        return
    }
    if(cmd.key === 'sticker'){
        closeSlash()
        stickerOpen.value = true
        return
    }
    // @成员：插入 @ 并切回成员选择面板
    closeSlash()
    insertToken('@')
    mentionOpen.value = true
}

async function onFilePick(e:Event){
    const file = (e.target as HTMLInputElement).files?.[0]
    ;(e.target as HTMLInputElement).value = ''
    if(!file)
        return
    uploading.value = true
    const path = await api.messages.comment.uploadImage(file)
    uploading.value = false
    if(path)
        insertToken(`[图片:${path}]`)
}

function pickSticker(key:string){
    insertToken(stickerToken(key))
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
    if(slashOpen.value){
        if(e.key === 'ArrowDown' && commands.length > 0){
            e.preventDefault(); slashIndex.value = (slashIndex.value + 1) % commands.length; return
        }
        if(e.key === 'ArrowUp' && commands.length > 0){
            e.preventDefault(); slashIndex.value = (slashIndex.value - 1 + commands.length) % commands.length; return
        }
        if(e.key === 'Escape'){ e.preventDefault(); close(); return }
        if(e.key === 'Enter' && !e.isComposing){
            e.preventDefault()
            const target = commands[slashIndex.value]
            if(target) onPickCommand(target)
            return
        }
    }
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
            closeMention()
            return
        }
        if(e.key === 'Enter' && !e.isComposing){
            e.preventDefault()
            const target = candidates.value[activeIndex.value]
            if(target)
                pick(target)
            closeMention()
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
    <input ref="fileInputEl" type="file" accept="image/*" class="hiddenFile" @change="onFilePick" />

    <!-- 斜杠快捷功能面板 -->
    <div v-if="slashOpen" class="mentionPanel" @mousedown.prevent>
        <div class="mentionHead">快捷功能<span v-if="uploading">（上传中…）</span></div>
        <button
            v-for="(c, i) in commands"
            :key="c.key"
            class="mentionItem"
            :class="{active: i === slashIndex}"
            @mouseenter="slashIndex = i"
            @click="onPickCommand(c)"
        >
            <span class="cmdIcon">{{ c.icon }}</span>
            <span class="mentionName">{{ c.label }}</span>
            <span class="mentionId">{{ c.desc }}</span>
        </button>
        <div class="mentionTip">输入 / 唤起快捷功能，点选或按回车执行</div>
    </div>

    <!-- 表情选择面板 -->
    <div v-if="stickerOpen" class="stickerPanel" @mousedown.prevent>
        <div class="mentionHead">选择表情</div>
        <div class="stickerGrid">
            <button
                v-for="s in stickers"
                :key="s.Key"
                class="stickerItem"
                :title="s.Name"
                @click="pickSticker(s.Key)"
            >
                <img :src="`/stickers/${s.Key}`" :alt="s.Name" />
            </button>
        </div>
        <div class="mentionTip">点选表情插入评论</div>
    </div>

    <!-- @成员候选面板 -->
    <div v-if="mentionOpen" class="mentionPanel" @mousedown.prevent>
        <div class="mentionHead">选择要@的成员<span v-if="keyword">（{{ keyword }}）</span></div>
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
.hiddenFile{
    display: none;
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
.stickerPanel{
    position: absolute;
    left: 0;
    bottom: calc(100% + 4px);
    z-index: 30;
    width: 320px;
    box-sizing: border-box;
    max-height: 260px;
    overflow-y: auto;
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
    gap: 8px;
    justify-content: space-between;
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
    .cmdIcon{
        flex-shrink: 0;
        font-size: 15px;
    }
    .mentionName{
        font-size: 13px;
        color: #1e293b;
        flex: 1;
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
.stickerGrid{
    display: grid;
    grid-template-columns: repeat(6, 1fr);
    gap: 4px;
    padding: 2px;
}
.stickerItem{
    border: none;
    background: transparent;
    border-radius: 6px;
    cursor: pointer;
    padding: 2px;
    aspect-ratio: 1;
    display: flex;
    align-items: center;
    justify-content: center;
    &:hover{
        background-color: #eff6ff;
    }
    img{
        max-width: 100%;
        max-height: 100%;
        object-fit: contain;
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
