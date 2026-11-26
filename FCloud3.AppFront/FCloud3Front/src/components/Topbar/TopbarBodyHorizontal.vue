<script setup lang="ts">
import { useRouter } from 'vue-router';
import { TopbarModel, TopbarModelItem } from './topbarModel';

const router = useRouter();
defineProps<{
    data: TopbarModel
}>();
function navigate(link: string){
    if(/^https?:\/\//i.test(link))
        window.open(link, '_blank', 'noopener,noreferrer');
    else
        router.push(link);
}
function clickHandler(item: TopbarModelItem){
    if(item.Link)
        navigate(item.Link);
}
</script>
<template>
<div class="topbarBodyHorizontal">
    <div v-for="i in data.Items" class="topbarItem">
        <div class="topbarText" @click="clickHandler(i)">
            {{ i.Title }}
        </div>
        <div v-if="i.SubItems" class="topbarSubItemList">
            <div v-for="si in i.SubItems" @click="navigate(si.Link)">
                {{ si.Title }}
            </div>
        </div>
    </div>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.topbarBodyHorizontal{
    display: flex;
    justify-content: left;
    align-items: center;
    user-select: none;
    height: 100%;
}
.topbarText {
    cursor: pointer;
    font-size: 15px;
    color: gv.$slate-600;
    padding: 6px 14px;
    border-radius: gv.$radius-md;
    transition: 0.2s ease;
    &:hover{
        color: gv.$blue-600;
        background-color: gv.$blue-50;
    }
}
.topbarItem{
    position: relative;
    margin: 0 2px;
    padding-bottom: 6px;
    &:hover{
        .topbarSubItemList{
            display: block;
        }
    }
}
.topbarSubItemList{
    position: absolute;
    white-space: nowrap;
    display: none;
    top: 100%;
    left: -8px;
    min-width: 130px;
    background-color: gv.$white;
    box-shadow: gv.$shadow-lg;
    border-radius: gv.$radius-md;
    padding: 6px;
    z-index: 1001;
    div{
        cursor: pointer;
        font-size: 14px;
        color: gv.$slate-600;
        border-radius: gv.$radius-sm;
        padding: 8px 12px;
        transition: 0.15s;
        &:hover {
            color: gv.$blue-600;
            background-color: gv.$blue-50;
        }
    }
}
</style>
