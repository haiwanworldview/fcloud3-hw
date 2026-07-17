<script setup lang="ts">
import { FooterLinks, parseFooterLinks } from '@/models/etc/footerLinks';
import { guideInfo } from '@/utils/guideInfo';
import { onMounted, ref } from 'vue';

const model = ref<FooterLinks>();
const display = ref<boolean>(true);
onMounted(async()=>{
    model.value = parseFooterLinks(guideInfo.footerLinks)
})
defineExpose({display})
</script>

<template>
<div class="footer" v-show="display">
    <div class="footerInner">
        <div class="vital" v-if="model && model.linksLeft.length>=1">
            <div v-for="item in model?.linksLeft">
                <a :href="item.url||'/'" target="_blank">{{ item.text }}</a>
            </div>
        </div>
        <div class="others">
            <div v-for="item in model?.linksRight">
                <a :href="item.url||'/'" target="_blank">{{ item.text }}</a>
            </div>
        </div>
    </div>
</div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues' as gv;

.footer{
    border-top: 1px solid gv.$slate-100;
    background-color: gv.$white;
}
.footerInner{
    max-width: 1100px;
    margin: 0 auto;
    padding: 12px 20px;
    display: flex;
    justify-content: space-between;
    align-items: center;
}
.footer div{
    line-height: 1.5;
}
.vital, .others{
    display: flex;
    justify-content: right;
    flex-wrap: wrap;
    overflow-y: hidden;
    gap: 16px;
    div{
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }
}
.vital{
    flex-shrink: 0;
    flex-wrap: nowrap;
    &>div{
        flex-shrink: 0;
    }
}
a{
    font-size: 12px;
    color: gv.$slate-400;
    &:hover{
        color: gv.$blue-500;
    }
}
</style>
