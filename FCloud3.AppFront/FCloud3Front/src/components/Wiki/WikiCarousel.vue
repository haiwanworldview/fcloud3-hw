<script setup lang="ts">
import {computed,ref,watch,watchEffect,onMounted,onUnmounted} from 'vue'
import {readCarousel} from '@/models/wiki/carousel'
import {imgClickJumpExcludeClassName} from '@/utils/wikiView/imgClickJump'
const props=defineProps<{value:string}>()
const cfg=computed(()=>readCarousel(props.value))
const index=ref(0)
const paused=ref(window.matchMedia('(prefers-reduced-motion: reduce)').matches)
const slide=computed(()=>cfg.value.slides[index.value])
const failed=ref(false)
watch(()=>cfg.value.slides.map(s=>s.src).join('|'),()=>{index.value=0})
watch(slide,()=>{failed.value=false})
function step(delta:number){
    const n=cfg.value.slides.length
    if(n>1) index.value=(index.value+delta+n)%n
}
const gesture=ref<{id:number,x:number,y:number}>()
const visible=ref(!document.hidden)
function visibilityChanged(){
    visible.value=!document.hidden
    gesture.value=undefined
}
onMounted(()=>document.addEventListener('visibilitychange',visibilityChanged))
onUnmounted(()=>document.removeEventListener('visibilitychange',visibilityChanged))
function start(e:PointerEvent){
    if(!e.isPrimary){
        gesture.value=undefined
        return
    }
    if(e.button!==0 || cfg.value.slides.length<2 || (e.target as Element).closest('button')) return
    const el=e.currentTarget as HTMLElement
    el.setPointerCapture(e.pointerId)
    gesture.value={id:e.pointerId,x:e.clientX,y:e.clientY}
}
function end(e:PointerEvent){
    const origin=gesture.value
    if(!origin || origin.id!==e.pointerId) return
    gesture.value=undefined
    const dx=e.clientX-origin.x, dy=e.clientY-origin.y
    const threshold=Math.max(22,Math.min(48,(e.currentTarget as HTMLElement).clientWidth*.12))
    if(Math.abs(dx)>=threshold && Math.abs(dx)>Math.abs(dy)*1.5) step(dx<0?1:-1)
}
function show(i:number){
    if(!cfg.value.slides[i]) return
    index.value=i
    paused.value=true
    failed.value=false
}
defineExpose({show})
watchEffect(cleanup=>{
    if(paused.value || !visible.value || gesture.value || cfg.value.slides.length<2) return
    const current=index.value
    const id=window.setTimeout(()=>{
        if(current===index.value) step(1)
    },cfg.value.seconds*1000)
    cleanup(()=>window.clearTimeout(id))
})
</script>
<template>
<section class="slideshow" :class="{interactive:cfg.slides.length>1}"
    :tabindex="cfg.slides.length>1?0:undefined"
    @pointerdown="start" @pointerup="end" @pointercancel="gesture=undefined" @lostpointercapture="gesture=undefined"
    @keydown.left.stop.prevent="step(-1)" @keydown.right.stop.prevent="step(1)" aria-label="图片轮播" :style="{width:cfg.width+'px',aspectRatio:cfg.width+'/'+cfg.height}">
    <template v-if="slide">
        <Transition name="dissolve">
            <img draggable="false" v-if="!failed" :key="slide.src" :src="slide.src" :alt="slide.name"
                :class="imgClickJumpExcludeClassName" :style="{objectFit:cfg.fit}"
                @error="($event.target as HTMLImageElement).getAttribute('src')===slide.src && (failed=true)"/>
        </Transition>
        <span v-if="failed">图片加载失败 <button type="button" @click.stop="failed=false">重试</button></span>
        <div v-if="cfg.slides.length>1" class="controls" @click.stop>
            <button type="button" aria-label="上一张" @click="step(-1)">‹</button>
            <button type="button" :aria-label="paused?'播放':'暂停'" @click="paused=!paused">{{paused?'▶':'Ⅱ'}}</button>
            <span>{{index+1}} / {{cfg.slides.length}}</span>
            <button type="button" aria-label="下一张" @click="step(1)">›</button>
        </div>
    </template>
    <span v-else>暂无图片</span>
</section>
</template>
<style scoped>
.slideshow{position:relative;max-width:100%;margin:12px auto;display:grid;place-items:center;overflow:hidden;background:#eef2f5;color:#596774;border-radius:8px}
.interactive{touch-action:pan-y pinch-zoom;user-select:none;-webkit-user-select:none}
.interactive:focus-visible,.controls button:focus-visible{outline:2px solid #639fdf;outline-offset:-2px}
.slideshow img{position:absolute;inset:0;width:100%;height:100%;max-height:none;margin:0;cursor:inherit}
.dissolve-enter-active,.dissolve-leave-active{transition:opacity .55s ease}
.dissolve-enter-from,.dissolve-leave-to{opacity:0}
.controls{position:absolute;bottom:6%;display:flex;align-items:center;border-radius:24px;background:#0a1724bf;color:white;font:12px system-ui;white-space:nowrap}
.controls button{background:transparent;border:0;color:white;box-shadow:none;font-size:16px;min-width:0;width:34px;height:34px;border-radius:50%;padding:0;margin:0}
.controls button:hover{background:#ffffff30}
@media(pointer:coarse){.controls button{width:42px;height:42px;font-size:20px}.controls{max-width:100%}}
@media(prefers-reduced-motion:reduce){.dissolve-enter-active,.dissolve-leave-active{transition:none}}
</style>
