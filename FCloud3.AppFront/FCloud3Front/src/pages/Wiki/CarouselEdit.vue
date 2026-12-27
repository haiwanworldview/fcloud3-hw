<script setup lang="ts">
import {computed,ref} from 'vue'
import {injectApi,injectPop} from '@/provides'
import {bounded,limits,localImage,prefix,readCarousel,type Carousel} from '@/models/wiki/carousel'
import WikiCarousel from '@/components/Wiki/WikiCarousel.vue'
import Search from '@/components/Search.vue'
import FileUpload from '@/components/FileUpload.vue'
const props=defineProps<{value:string}>()
const emit=defineEmits<{change:[value:string]}>()
const api=injectApi(), pop=injectPop()
const cfg=computed(()=>readCarousel(props.value))
const tabs=['文件','素材','上传图片']
const tab=ref(0)
const preview=ref<InstanceType<typeof WikiCarousel>>()
const fields=[{key:'seconds',label:'间隔（秒）'},{key:'width',label:'宽度（px）'},{key:'height',label:'高度（px）'}] as const
function save(changes:Partial<Carousel>){
    emit('change',prefix+JSON.stringify({...cfg.value,...changes}))
}
function resize(key:keyof typeof limits,event:Event){
    const el=event.target as HTMLInputElement
    const v=Number.isFinite(el.valueAsNumber)?bounded(key,el.valueAsNumber):cfg.value[key]
    el.value=String(v)
    save({[key]:v})
}
function add(name:string,src?:string){
    if(!localImage(src)) return pop.value.show('请选择本地 SVG、JPG、PNG、GIF、WebP、AVIF 或 BMP 图片','failed')
    const slides=cfg.value.slides
    if(slides.length>=50) return pop.value.show('每个轮播图最多 50 张','failed')
    if(slides.some(s=>s.src===src)) return pop.value.show('这张图片已添加','failed')
    save({slides:[...slides,{name,src}]})
}
async function addFile(id:number){
    const file=await api.files.fileItem.getDetail(id)
    if(file) add(file.ItemInfo.DisplayName,file.FullUrl)
}
function move(i:number,delta:number){
    const slides=cfg.value.slides.slice()
    const [item]=slides.splice(i,1)
    if(delta) slides.splice(i+delta,0,item)
    save({slides})
}
</script>
<template>
<div class="builder">
    <div class="row">
        <label v-for="field in fields" :key="field.key">{{field.label}}
            <input type="number" :value="cfg[field.key]" :min="limits[field.key][0]" :max="limits[field.key][1]" @change="resize(field.key,$event)"/>
        </label>
        <label>显示方式
            <select :value="cfg.fit" @change="save({fit:($event.target as HTMLSelectElement).value==='cover'?'cover':'contain'})">
                <option value="contain">完整显示</option><option value="cover">裁切铺满</option>
            </select>
        </label>
    </div>
    <WikiCarousel ref="preview" v-if="cfg.slides.length" :value="value"/>
    <div class="row">
        <button v-for="(label,i) in tabs" :key="label" type="button" :class="{minor:tab!==i}" @click="tab=i">{{label}}</button>
        <small>{{cfg.slides.length}} / 50 张 · 支持 SVG · 点缩略图预览，左右滑动切换</small>
    </div>
    <Search v-if="tab===0" key="file" :source="api.etc.quickSearch.fileItem" placeholder="搜索图片文件名" @done="(_,id)=>addFile(id)"/>
    <Search v-if="tab===1" key="material" :source="api.etc.quickSearch.material" placeholder="搜索素材名称" @done="(name,_,url)=>add(name,url)"/>
    <FileUpload v-show="tab===2" dist="wikiFile" accept=".svg,.jpg,.jpeg,.png,.webp,.bmp,.avif,.gif" @uploaded="addFile"/>
    <div v-for="(item,i) in cfg.slides" :key="item.src" class="item">
        <button type="button" class="thumb" :aria-label="item.name"  @click="preview?.show(i)"><img :src="item.src" alt=""/></button><span>{{i+1}}. {{item.name}}</span>
        <button class="lite" :disabled="!i" @click="move(i,-1)">上移</button>
        <button class="lite" :disabled="i===cfg.slides.length-1" @click="move(i,1)">下移</button>
        <button class="lite" @click="move(i,0)">移除</button>
    </div>
</div>
</template>
<style scoped>
.builder{padding:12px;text-align:left;min-width:0}
.row,.item{display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin:10px 0}
label{display:grid;gap:5px;font-size:13px}
input,select{box-sizing:border-box;width:106px;height:32px;padding:4px;border:1px solid #afbbc5;border-radius:5px}
.item{border-top:1px solid #ddd;padding-top:8px}
.thumb{padding:0;border:0;background:transparent;line-height:0}
.item img{width:58px;height:40px;object-fit:contain;border-radius:4px}
.item span{flex:1 1 70px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
button:disabled{opacity:.4}
</style>
