<script setup lang="ts">
</script>

<template>
<h1>关于本私服及其系统</h1>
<div class="about">
    <div class="mark">
        <img src="/fcloud.svg"/>
        <div class="name">
            FicCloud3
            <div class="cat">架空Wiki百科词条查阅及管理系统(海岏分支)</div>
        </div>
    </div>
    <div>
        本项目以<a href="https://www.apache.org/licenses/LICENSE-2.0.html" target="_blank">Apache-2.0</a>开源协议提供<br/>
        任何人有权下载、使用、修改或再分发本项目的源代码和可执行文件，且无义务保持开源。
    </div>
    <div>
        <a href="https://gitee.com/hw-r/fcloud3-hw/tree/hw/" target="_blank">本站本项目源码(Gitee)</a>
    </div>
    <div>
        <a href="https://github.com/haiwanworldview/fcloud3-hw/tree/hw" target="_blank">本站本项目源码(GitHub)</a>
    </div>
    <div>
        ©源码版权所有：Au 2023-2026
    </div>
    <div>
        源码贡献者：Au等
    </div>
    <div>
        本项目源码修改者：Au chip127 (按首字母排序)
    </div>
    <div>
        技术支持(qq群)：798877093<br/>
        本架空世界团队交流群(qq群)：1085107444<br/>
    </div>
    <div>
        对本项目有支持,疑问,修改意愿者，欢迎联系邮箱：3759403663@qq.com
    </div>
    <div>
        本站远期有计划使用海岏HaiwanInformationController5（Hic5）系统，尽请期待
    </div>
</div>
<div class="footer">
</div>
</template>

<style scoped lang="scss">
.mark{
    background-color: #c9c9c9;
    padding: 10px;
    border-radius: 20px;
    .name{
        color:black;
        font-size: 25px;
        margin-top: 4px;
        font-weight: bold;
        .cat{
            font-size: 18px;
            font-weight: normal;
        }
    }
}
img{
    width: 80px;
    height: 80px;
}
.about{
    color: #666;
    display: flex;
    flex-direction: column;
    justify-content: center;
    align-items: center;
    gap:20px;
    padding-bottom: 50px;
    &>*{
        text-align: center;
    }
}
a{
    text-decoration: underline;
}
.footer{
    background-color: white;
    position: fixed;
    bottom: 0px;
    left: 0px;
    right: 0px;
    box-shadow: 0px 0px 5px 0px #ccc;
}
</style>