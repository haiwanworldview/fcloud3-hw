<template>
<div class="dnMask" @click.self="close">
    <div class="dailyNewsEdit" v-if="loaded">
        <div class="head">
            <h2>每日新闻编辑</h2>
            <button class="close" @click="close" title="关闭">关闭</button>
        </div>
        <div class="body">
            <div class="section">
                <div class="secTitle">大事件</div>
                <div class="field">
                    <label>标题</label>
                    <input v-model="form.MainTitle" placeholder="大事件标题" maxlength="60">
                </div>
                <div class="field">
                    <label>链接词条</label>
                    <input v-model="form.MainLink" placeholder="词条路径，如 ban-fa-sa（或 http 外链）">
                </div>
                <div class="field">
                    <label>大事件图片</label>
                    <div class="imgPicker">
                        <div v-if="selectedImg" class="curImg" @click="form.MainImageFileItemId=null" title="点击移除">
                            <img :src="selectedImg.Url">
                            <div class="curMask">点击移除</div>
                        </div>
                        <div v-else class="curImg empty">未选择图片</div>
                        <div class="imgGrid">
                            <div v-for="img in images" :key="img.FileItemId" class="imgCell"
                                :class="{on: img.FileItemId===form.MainImageFileItemId}"
                                @click="form.MainImageFileItemId=img.FileItemId"
                                :title="img.Name">
                                <img :src="img.Url" loading="lazy">
                            </div>
                        </div>
                    </div>
                </div>
            </div>
            <div class="section">
                <div class="secTitle">
                    小新闻
                    <button class="add" @click="addRow">+ 添加</button>
                </div>
                <div class="rows">
                    <div v-for="(row,idx) in form.SmallNews" :key="idx" class="row">
                        <span class="idx">{{ idx+1 }}</span>
                        <input v-model="row.Title" placeholder="小新闻标题">
                        <input v-model="row.Link" placeholder="词条路径或外链">
                        <div class="rowBtns">
                            <button v-if="idx>0" @click="moveUp(idx)" title="上移">上移</button>
                            <button v-if="idx<form.SmallNews.length-1" @click="moveDown(idx)" title="下移">下移</button>
                            <button @click="form.SmallNews.splice(idx,1)" title="删除">删除</button>
                        </div>
                    </div>
                    <div v-if="!form.SmallNews.length" class="emptyRows">暂无小新闻，点击“+ 添加”</div>
                </div>
            </div>
        </div>
        <div class="foot">
            <button class="cancel" @click="close">取消</button>
            <button class="save" @click="save" :disabled="saving">{{ saving ? '保存中…' : '保存' }}</button>
        </div>
    </div>
    <Loading v-else></Loading>
</div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue';
import { injectApi } from '@/provides';
import { DailyNews, DailyNewsImageItem } from '@/models/etc/dailyNews';
import Loading from '@/components/Loading.vue';

const api = injectApi();
const emit = defineEmits<{(e:'close'):void, (e:'saved'):void}>();

const loaded = ref(false);
const saving = ref(false);
const images = ref<Array<DailyNewsImageItem>>([]);
const form = ref<DailyNews>({ SmallNews: [] });

const selectedImg = computed(()=> images.value.find(x=>x.FileItemId===form.value.MainImageFileItemId));

async function init(){
    const [cfg, imgs] = await Promise.all([
        api.etc.dailyNews.get(),
        api.etc.dailyNews.images()
    ]);
    if(cfg){
        form.value = {
            MainTitle: cfg.MainTitle,
            MainLink: cfg.MainLink,
            MainImageFileItemId: cfg.MainImageFileItemId,
            SmallNews: (cfg.SmallNews ?? []).map(x=>({Title:x.Title??null,Link:x.Link??null}))
        };
    }
    images.value = imgs ?? [];
    loaded.value = true;
}
onMounted(init);

function close(){
    emit('close');
}
function addRow(){
    form.value.SmallNews.push({Title:'',Link:''});
}
function moveUp(idx:number){
    const arr = form.value.SmallNews;
    [arr[idx-1],arr[idx]] = [arr[idx],arr[idx-1]];
}
function moveDown(idx:number){
    const arr = form.value.SmallNews;
    [arr[idx+1],arr[idx]] = [arr[idx],arr[idx+1]];
}
async function save(){
    saving.value = true;
    try{
        const ok = await api.etc.dailyNews.save({
            MainTitle: form.value.MainTitle || null,
            MainLink: form.value.MainLink || null,
            MainImageFileItemId: form.value.MainImageFileItemId ?? null,
            SmallNews: form.value.SmallNews.filter(x=>x.Title?.trim())
        });
        if(ok){
            emit('saved');
            emit('close');
        }
    } finally {
        saving.value = false;
    }
}
</script>

<style scoped lang="scss">
.dnMask{
    position: fixed; inset:0; background:rgba(0,0,0,.4); z-index:1000;
    display:flex; align-items:center; justify-content:center; padding:20px;
}
.dailyNewsEdit{
    background:#f6f6f6; border-radius:10px; width:100%; max-width:860px; max-height:88vh;
    display:flex; flex-direction:column; overflow:hidden;
    .head{
        display:flex; align-items:center; padding:14px 18px; background:#fff; border-bottom:1px solid #e2e2e2;
        h2{ margin:0; flex:1; font-size:18px; }
        .close{ border:1px solid #ccc; background:#fff; color:#666; font-size:13px; padding:4px 12px; border-radius:6px; cursor:pointer; }
    }
    .body{ overflow:auto; padding:16px 18px; }
    .foot{
        display:flex; justify-content:flex-end; gap:10px; padding:12px 18px; background:#fff; border-top:1px solid #e2e2e2;
        button{ flex-shrink:0; white-space:nowrap; border:1px solid #ccc; background:#fff; padding:8px 22px; border-radius:6px; cursor:pointer; font-size:14px; }
        .save{ background:#2d6cdf; color:#fff; border-color:#2d6cdf; &:disabled{opacity:.6} }
    }
    .section{
        background:#fff; border:1px solid #e2e2e2; border-radius:8px; padding:16px; margin-bottom:14px;
        .secTitle{
            font-weight:600; margin-bottom:12px; display:flex; align-items:center; gap:10px;
            .add{ border:1px solid #ccc; background:#fff; padding:2px 10px; border-radius:6px; cursor:pointer; font-size:13px; }
        }
    }
    .field{
        margin-bottom:12px;
        label{ display:block; font-size:13px; color:#666; margin-bottom:4px; }
        input{
            width:100%; box-sizing:border-box;
            border:1px solid #ccc; border-radius:6px; padding:8px 10px; font-size:14px;
        }
    }
    .imgPicker{
        .curImg{
            position:relative; width:240px; height:150px; border:1px solid #ddd; border-radius:6px; overflow:hidden; cursor:pointer;
            img{ width:100%; height:100%; object-fit:cover; }
            .curMask{ position:absolute; inset:0; background:rgba(0,0,0,.45); color:#fff; display:flex; align-items:center; justify-content:center; opacity:0; transition:.15s; font-size:13px; }
            &:hover .curMask{ opacity:1; }
            &.empty{ display:flex; align-items:center; justify-content:center; color:#999; font-size:13px; background:#fafafa; cursor:default; }
        }
        .imgGrid{
            margin-top:10px; display:grid; grid-template-columns:repeat(auto-fill,minmax(72px,1fr)); gap:8px; max-height:220px; overflow:auto;
            .imgCell{
                border:2px solid transparent; border-radius:6px; overflow:hidden; cursor:pointer; aspect-ratio:4/3;
                img{ width:100%; height:100%; object-fit:cover; display:block; }
                &.on{ border-color:#2d6cdf; }
            }
        }
    }
    .rows{
        .row{
            display:flex; gap:8px; align-items:center; margin-bottom:8px;
            .idx{ width:22px; color:#999; font-size:13px; text-align:center; flex:none; }
            input{ flex:1; border:1px solid #ccc; border-radius:6px; padding:7px 10px; font-size:14px; min-width:0; }
            .rowBtns{ flex:none; display:flex; gap:6px;
                button{
                    flex-shrink:0; white-space:nowrap;
                    border:1px solid #ccc; background:#fff; padding:6px 12px; border-radius:5px; cursor:pointer; font-size:13px; color:#555;
                    &:hover{ color:#2d6cdf; border-color:#2d6cdf; }
                }
            }
        }
        .emptyRows{ color:#999; font-size:13px; padding:8px 0; }
    }
}
@media (max-width: 560px){
    .dailyNewsEdit{
        .field input, .rows .row input{ font-size:16px; }
        .rows .row{
            flex-wrap: wrap;
            .idx{ width:auto; margin-right:2px; }
            .rowBtns{ width:100%; justify-content:flex-end; margin-top:2px; }
        }
        .imgPicker .curImg{ width:100%; }
    }
}
</style>
