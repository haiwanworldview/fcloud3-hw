<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue';
import { QuickSearchResult, QuickSearchResultItem } from '../models/etc/quickSearch';

const props = defineProps<{
    placeholder?:string,
    allowFreeInput?:boolean|undefined,
    noResultNotice?:string,
    source:(s:string)=>Promise<QuickSearchResult|undefined>,
    dontClearAfterDone?:boolean,
    compact?:boolean,
    doneWhenClickCand?:boolean,
    categories?: {label:string, value:string}[]
}>()

const doneBtnStatus = ref<boolean>(false);
const isFreeInput = ref<boolean>(false);
const searching = ref<string>("");
const selectedId = ref<number>(0);
const selectedDesc = ref<string>();
const selectedCategory = ref<string>('');
const cands = ref<QuickSearchResult>();
const isSearching = ref<boolean>(false);
const inputing = ref<boolean>(false);
var timer:number = 0;
const delay:number = 500;
function refreshCand(){
    selectedId.value = 0;
    isFreeInput.value = true;
    if(!props.allowFreeInput || !searching.value){
        doneBtnStatus.value = false;
    }else{
        doneBtnStatus.value = true;
    }
    if(!searching.value){
        clear()
        return;
    }
    inputing.value = true;
    window.clearTimeout(timer);
    timer = window.setTimeout(async()=>{
        emits('stopInput',searching.value);
        inputing.value = false;
        isSearching.value = true;
        if(cands.value)
            cands.value.Items = [];
        selectCand.value = -1;
        cands.value = await props.source(searching.value);
        isSearching.value = false;
    },delay)
}
function clickCand(c:QuickSearchResultItem){
    searching.value = c.Name;
    selectedId.value = c.Id;
    selectedDesc.value = c.Desc;
    doneBtnStatus.value = true;
    isFreeInput.value = false;
    if(cands.value){
        cands.value.Items = [];
    }
    if(props.doneWhenClickCand){
        done()
    }
}
function done(){
    if(doneBtnStatus.value){
        emits('done',searching.value, selectedId.value, selectedDesc.value);
        if(!props.dontClearAfterDone){
            clear()
        }
    }
}
function clear(){
    searching.value = "";
    selectedId.value = 0;
    doneBtnStatus.value = false;
    cands.value = undefined;
    selectCand.value = -1;
    selectedDesc.value = undefined;
}

const emits = defineEmits<{
    (e:'done',value:string,id:number,desc?:string):void
    (e:'stopInput',value:string):void
}>();
defineExpose({clear});


const selectCand = ref<number>(-1);
function keyEventHandler(e:KeyboardEvent){
    if(!cands.value?.Items){
        return;
    }
    const key = e.key;
    if(key == 'ArrowUp' && selectCand.value>0){
        selectCand.value -= 1;
        e.preventDefault();
    }
    else if(key == 'ArrowDown' && selectCand.value < cands.value.Items.length - 1){
        selectCand.value += 1;
        e.preventDefault();
    }
    else if(key == 'Enter'){
        if(selectCand.value >= 0 && selectCand.value < cands.value.Items.length){
            const item = cands.value.Items[selectCand.value];
            if(item){
                clickCand(item)
            }
        }
        else if(doneBtnStatus.value){
            done()
        }
    }
}

onMounted(()=>{
    cands.value = {
        Items:[],
        DescIsSrc:false
    }
    window.addEventListener('keydown', keyEventHandler);
})
onUnmounted(()=>{
    window.removeEventListener('keydown',keyEventHandler);
})
</script>

<template>
    <div class="searchOuter">
        <div class="search" :class="{compact, hasCategories: !!categories}">
            <div class="write">
                <select v-if="categories && categories.length>0" v-model="selectedCategory" class="categorySelect">
                    <option value="">全部分类</option>
                    <option v-for="cat in categories" :key="cat.value" :value="cat.value">{{ cat.label }}</option>
                </select>
                <input v-model="searching" @input="refreshCand" :placeholder="props.placeholder" />
                <button class="confirm" :class="{ disabled: !doneBtnStatus }" @click="done">确认</button>
            </div>
            <div v-if="cands && searching" class="cand">
                <div class="candItem" v-for="c,idx in cands.Items" @click="clickCand(c)" :class="{selected:idx == selectCand}">
                    <div v-if="!cands.DescIsSrc">
                        {{ c.Name }}
                        <div class="desc">{{ c.Desc }}</div>
                    </div>
                    <div v-else class="candItemImage">
                        <img :src="c.Desc"/>
                        <div>{{ c.Name }}</div>
                    </div>
                </div>
                <div class="noResult" v-show="isFreeInput && props.allowFreeInput && props.noResultNotice">{{
                    props.noResultNotice }}</div>
                <div class="noResult" v-show="isFreeInput && !props.allowFreeInput && cands.Items.length == 0">
                    <div v-if="inputing">请继续输入...</div>
                    <div v-else-if="isSearching">搜索中...</div>
                    <div v-else>没有匹配结果</div>
                </div>
            </div>
        </div>
    </div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.desc{
    font-size: 12px;
    color: gv.$slate-400;
    white-space: wrap;
}
.candItem:hover{
    background-color: gv.$blue-50;
}
.candItemImage{
    display: flex;
    gap:5px;
    align-items: center;
    justify-content: left;
}
.candItemImage img{
    height: 25px;
    max-width: 40px;
    object-fit: contain;
}
.candItem,.noResult{
    border-bottom: 1px solid gv.$slate-100;
    padding: 10px 14px;
    transition: 0.1s;
    cursor: pointer;
    user-select: none;
}
.candItem.selected{
    background-color: gv.$blue-50;
    color: gv.$blue-700;
    .desc{
        color: gv.$blue-400;
    }
}
.noResult{
    color: gv.$slate-400;
    background-color: gv.$white;
    cursor:default;
}
.cand{
    position: absolute;
    top: 50px;
    width: 100%;
    left: 0;
    box-shadow: gv.$shadow-lg;
    background-color: gv.$white;
    z-index: 200;
    border-radius: 0 0 gv.$radius-lg gv.$radius-lg;
    overflow: hidden;
    border: 1px solid gv.$slate-100;
    border-top: none;
}
.write button.disabled{
    background-color: gv.$slate-300;
    cursor: default;
    &:hover{
        transform: none;
        box-shadow: none;
    }
}
.write button{
    white-space: nowrap;
    border-radius: 0 gv.$radius-xl gv.$radius-xl 0;
    padding: 0 24px;
    margin: 0px;
    height: 100%;
    transition: 0.25s ease;
    background-color: gv.$slate-400;
    font-size: 15px;
    font-weight: 500;
    &:hover{
        background-color: gv.$slate-500;
        box-shadow: none;
        transform: none;
    }
}
.write input{
    border: none;
    background: transparent;
    border-radius: 0;
    padding: 0 16px;
    margin: 0px;
    height: 100%;
    display: block;
    font-size: 15px;
    flex: 1;
    min-width: 0;
    color: gv.$slate-700;
    outline: none;
    &::placeholder{
        color: gv.$slate-400;
    }
}
.categorySelect{
    font-size: 14px;
    padding: 0 12px;
    margin: 0;
    height: 100%;
    border: none;
    border-right: 1px solid gv.$slate-200;
    border-radius: 0;
    background: transparent;
    color: gv.$slate-500;
    cursor: pointer;
    outline: none;
    appearance: none;
    background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='12' height='12' fill='%2364748b' viewBox='0 0 16 16'%3E%3Cpath d='M8 11L3 6h10z'/%3E%3C/svg%3E");
    background-repeat: no-repeat;
    background-position: right 12px center;
    padding-right: 30px;
    white-space: nowrap;
    &:focus{
        outline: none;
    }
    &:hover{
        background-color: gv.$slate-50;
    }
}
.write{
    display: flex;
    flex-wrap: nowrap;
    align-items: center;
    justify-content: center;
    gap: 0px;
    position: relative;
    z-index: 50;
    height: 48px;
    background: rgba(255,255,255,0.95);
    border: 1px solid gv.$slate-200;
    border-radius: gv.$radius-xl;
    overflow: hidden;
    backdrop-filter: blur(8px);
    box-shadow: 0 2px 16px rgba(30,64,175,0.06);
    transition: 0.25s ease;
    &:focus-within{
        border-color: gv.$blue-400;
        box-shadow: 0 4px 20px rgba(59,130,246,0.12);
    }
}
.search{
    position: relative;
    width: 560px;
    max-width: 90vw;
}
.search.compact{
    width: 210px;
    input{
        width: 170px;
    }
    .cand{
        width: 150px;
    }
}
.search.hasCategories{
    .cand{
        width: 100%;
    }
}

.searchOuter{
    display: flex;
    justify-content: center;
    overflow: visible;
}
</style>
