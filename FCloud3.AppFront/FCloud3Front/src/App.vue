<script setup lang="ts">
import Pop from './components/Pop.vue';
import TopbarParent from './components/Topbar/TopbarParent.vue';
import NeedMemberWarning from './components/NeedMemberWarning.vue';
import { useProvidesSetup } from './provides';
import Wait from './components/Wait.vue';
import Footer from './components/Footer.vue';
import { useMainDivDisplayStore } from './utils/globalStores/mainDivDisplay';
import { storeToRefs } from 'pinia';
import { onMounted, useTemplateRef } from 'vue';
import { useLocalStylesStore } from './utils/globalStores/localStyles';

const pop = useTemplateRef('pop')
const wait = useTemplateRef('wait')
const needMemberWarning = useTemplateRef('needMemberWarning')

const { displayTopbar } = useProvidesSetup(pop, wait, needMemberWarning);
const { restrictContentMaxWidth, displayMarginTop, enforceScrollY } = storeToRefs(useMainDivDisplayStore())
const { applyStyles } = useLocalStylesStore()
onMounted(()=>{ applyStyles() })
</script>

<template>
  <Pop ref="pop"></Pop>
  <Wait ref="wait"></Wait>
  <NeedMemberWarning ref="needMemberWarning"></NeedMemberWarning>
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