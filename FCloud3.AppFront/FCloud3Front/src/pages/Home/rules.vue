<script setup lang="ts">
import { onMounted, onUnmounted } from 'vue';
import { setTitleTo, recoverTitle } from '@/utils/titleSetter';

onMounted(()=>{setTitleTo('平台使用指引与规定(新)')})
onUnmounted(()=>{recoverTitle()})
</script>

<template>
    <h1>平台使用指引与规定(新)</h1>
    <div class="rules">
        <div><b>1.</b> 本平台使用<b>Au</b>贡献主要代码、<b>chip127</b>进行海岏私服海岏化的<b>FicCloud3</b>架空Wiki百科词条查阅及管理系统(海岏分支私服)，有关本平台的信息具体可见<a href="http://hwr.whjmctshb.com/#/about/">关于本私服及其系统</a>页。本平台以<a href="https://www.apache.org/licenses/LICENSE-2.0.html">Apache-2.0</a>开源协议提供，但是本平台中的词条等不属于本平台本身自带的信息<b>保留所有权利（All rights reserved）‌</b>‌，‌即‌版权所有者保留该作品的所有法定权利‌，未经其明确授权，任何第三方不得以任何形式使用、复制、修改或分发该作品。‌‌‌本平台中的词条等信息除被最新版《中华人民共和国著作权法》保护外，还被最新版《海岏世界观章程》（以下称“章程”）保护。</div>
        <div><b>2.</b> 使用本平台的使用者（以下称“成员”），必须遵守章程内所有有关规定，有遵守章程内规定的义务，亦有受章程保护的权利。</div>
        <div><b>3.</b> 本平台适用章程内与本规定不冲突的<b>所有</b>条款。</div>
        <div><b>4.</b> 本平台仍然正在持续施工更新，对此带来的不便请您谅解。具体可转至<a href="http://hwr.whjmctshb.com/#/w/notice-20261025">关于私服施工的有关通知</a>查看相关内容。修改量巨大，欢迎对本平台的修改提出建议，但是请不要对修改者提出任何的攻击等。如有相关事件且确认属实，将依据章程进行处罚。</div>
        <div><b>5.</b> 有关本平台的使用方法，请参见<a href="http://hwr.whjmctshb.com/#/help/">帮助</a>页或<a href="http://hwr.whjmctshb.com/#/grammarhelp/">语法指南</a>‌，‌即‌版权所有者保留该作品的所有法定权利‌，未经其明确授权，任何第三方不得以任何形式使用、复制、修改或分发该作品。‌‌‌本平台中的词条等信息除被最新版《中华人民共和国著作权法》保护外，还被最新版《海岏世界观章程》（以下称“章程”）保护。有关本平台的限制，欢迎查阅章程内的相关板块。</div>
        <div><b>6.</b> 遇到问题欢迎发送邮件至3759403663@qq.com询问。</div>
    </div>
</template>

<style scoped>
.rules div{
    text-indent: 15px;
    margin-bottom: 1em;
    color: black;
}
.rules div b{
    color: black;
}
</style>