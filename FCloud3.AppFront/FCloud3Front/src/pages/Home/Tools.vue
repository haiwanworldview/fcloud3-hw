<script setup lang="ts">
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';
import { onMounted, onUnmounted } from 'vue';

onMounted(()=>{
    setTitleTo('实用工具')
})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
<h1>实用工具</h1>
<div class="tools">
    <div class="toolItem">
        <h2>线路图画布(海岏私服)</h2>
        <div class="author">代码贡献 Au chip127</div>
        <div class="intro">在海岏私服轻松创作自己的线路图，<i>目前正在持续适配海岏化中</i></div>
        <div class="links">
            <a href="http://aarc.hwr.jowei19.com" target="_blank">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/au114514/aarc-hwr" target="_blank">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
        <img src="http://static.wiki.jowei19.com/wikiFile/4kkbjxh5.png"/>
    </div>
    <div class="toolItem">
        <h2>图片转换器</h2>
        <div class="author">代码贡献 ImageResizer团队</div>
        <div class="intro">在线对各种图片进行格式转换、裁剪、尺寸调整、压缩等操作</div>
        <div class="links">
            <a href="https://imageresizer.com/" target="_blank">
                <button class="ok">进入使用</button>
            </a>
        </div>
    </div>
</div>
</template>

<style scoped lang="scss">
.tools{
    display: flex;
    flex-direction: column;
    align-items: stretch
}
.toolItem{
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 10px;
    border-bottom: 1px solid gray;
    padding-bottom: 20px;
    margin-bottom: 20px;
    h2{
        font-size: 20px;
    }
    .author{
        font-size: 14px;
        color: gray
    }
    .intro{
        color: #333;
        text-indent: 2em;
        i{
            color: gray;
        }
    }
    img{
        object-fit: contain;
        width: 90%;
        max-height: 300px;
        border-radius: 10px;
    }
    .links{
        display: flex;
        justify-content: center;
        align-items: center;
        gap: 30px;
    }
    a{
        color: cornflowerblue;
        font-weight: bold;
    }
    .note{
        font-size: 14px;
        color: plum
    }
}
</style>