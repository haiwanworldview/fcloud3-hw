<script setup lang="ts">
import Footer from '@/components/Footer.vue'
</script>


<template>
<h1>404 Not Found</h1>
<div class="about">
    <div class="mark">
        <img src="/hw.png"/>
        <div class="name">
            海岏Wiki私服
            <div class="cat">以铿锵的步伐，迈向全新征程，探索光辉海岏</div>
        </div>
    </div>
    <div>
        您看到这个页面，有几个可能原因：
    </div>
    <div>
        ①该页面正在施工，导致用户端无法访问。
    </div>
    <div>
        ②该页面已搬迁至其他页面。
    </div>
    <div>
        ③该页面链接有误，请核实。
    </div>
    <div>
        ④该页面丢失或与您建立链接失败，请刷新重试。
    </div>
    <div>
        <a href="http://hwr.whjmctshb.com/#/HomePage/" target="_blank">点我退回至主页</a>
    </div>
    <div>
        <a href="http://hwr.whjmctshb.com/#/w/notice-20261025/" target="_blank">点我查看私服修改通知查询相关事宜</a>
    </div>
</div>
<div class="footer">
    <Footer></Footer>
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