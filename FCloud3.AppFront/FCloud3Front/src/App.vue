<script setup lang="ts">
import Pop from './components/Pop.vue';
import TopbarParent from './components/Topbar/TopbarParent.vue';
import NeedMemberWarning from './components/NeedMemberWarning.vue';
import { useProvidesSetup } from './provides';
import Wait from './components/Wait.vue';
import Footer from './components/Footer.vue';
import HumanVerification from './components/HumanVerification.vue';
import { useMainDivDisplayStore } from './utils/globalStores/mainDivDisplay';
import { storeToRefs } from 'pinia';
import { onMounted, useTemplateRef } from 'vue';
import { useLocalStylesStore } from './utils/globalStores/localStyles';

const pop = useTemplateRef('pop')
const wait = useTemplateRef('wait')
const needMemberWarning = useTemplateRef('needMemberWarning')

const { displayTopbar, api } = useProvidesSetup(pop, wait, needMemberWarning);
const { restrictContentMaxWidth, displayMarginTop, enforceScrollY } = storeToRefs(useMainDivDisplayStore())
const { applyStyles } = useLocalStylesStore()
// 网站访问量：每天每个浏览器只上报一次，避免刷新刷量
const visitDateKey = 'siteVisitReportedDate'
async function reportVisit(){
    const today = new Date().toLocaleDateString('sv-SE')// yyyy-MM-dd
    if(localStorage.getItem(visitDateKey) === today)
        return
    const res = await api.etc.siteStatistics.visit()
    if(res)
        localStorage.setItem(visitDateKey, today)
    localStorage.setItem('siteVisitCountCache', JSON.stringify(res ?? {}))
}
onMounted(()=>{ applyStyles(); reportVisit() })
</script>

<template>
  <Pop ref="pop"></Pop>
  <Wait ref="wait"></Wait>
  <NeedMemberWarning ref="needMemberWarning"></NeedMemberWarning>
  <HumanVerification></HumanVerification>
  <TopbarParent v-if="displayTopbar"></TopbarParent>
  <div class="main" :class="{displayMarginTop, enforceScrollY}">
    <div class="mainInner" :class="{restrictContentMaxWidth}">
      <RouterView></RouterView>
    </div>
  </div>
  <div class="footerSpacer"></div>
  <Footer fixed></Footer>
</template>

<style scoped lang="scss">
@use './styles/globalValues';

.displayMarginTop{
  margin-top: globalValues.$topbar-height;
  height: calc(100vh - globalValues.$topbar-height);
}
.restrictContentMaxWidth{
  padding: 0px 20px 0px 20px;
  max-width: 1200px;
}
.enforceScrollY{
  overflow-y: scroll;
}
// 给常驻页脚留出等高空白，避免遮挡页面最后一段内容
.footerSpacer{
  height: 46px;
}
</style>