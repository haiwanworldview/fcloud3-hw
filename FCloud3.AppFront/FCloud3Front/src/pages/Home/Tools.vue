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
        <div class="intro">在海岏私服轻松创作自己的线路图，目前正在持续适配海岏化中</div>
        <div class="links">
            <a href="http://aarc.hwr.jowei19.com" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/au114514/aarc-hwr" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>海岏架空设计团队交流QQ群</h2>
        <div class="intro">加入海岏交流群，与群友讨论，有疑问也可以向群友请教</div>
        <div class="links">
            <a href="https://qun.qq.com/universal-share/share?ac=1&authKey=y9zuFvI363xVf8KJ6the2TGqDyKV1uogpyQSZT0YHrJ%2BSoVlbhupP7FrFZCZckcn&busi_data=eyJncm91cENvZGUiOiIxMDg1MTA3NDQ0IiwidG9rZW4iOiI0ZlV4c25YMnZFVjU1RzZBRTY0bDFUVXBXclh5U3oxa3Z5cnpMMVVxYkc5L1Ryc2FuMStNSUZpMWtleEVkSXZLIiwidWluIjoiMzg5MTU1ODgzNSJ9&data=gJ3MYvajfOfC3OQkjCf1iXm0RbpQeoRsDjbw32FBqFFrEegZSd0FJi2lGHs-j0F6M-xIO6k59i8x1mOeHdlSgw&svctype=4&tempid=h5_group_info" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入一群</button></a>
            <a href="https://qun.qq.com/universal-share/share?ac=1&authKey=ZpRBGWNoHNxHwMYbkbm3G8cgqgztF7LENEdIHDHUB%2FDNvhn7DRYm9oKRKVXddujX&busi_data=eyJncm91cENvZGUiOiIxMTA0NjU2NDgxIiwidG9rZW4iOiJQbnc1YTVxZmEwbkZDSVF6SEh2ZFZpV2pobWNOMHpPR0h6alo1OXBCYWp3Rm43YW14T3FjckMrNzJPMnpycVVEIiwidWluIjoiMzg5MTU1ODgzNSJ9&data=1CWlRJ1M1JdypHyru-9nGL0BGEDWGybHj28mAyjBI1AeCM84D0dN9bDpJwYwJAsoZrk0susqFaY1dVn00eSZIg&svctype=4&tempid=h5_group_info" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入二群</button></a>
        </div>
        <div class="note qqGroupNote">
            <span>需要QQ账号方可加入</span>
            <span class="siteChatTip">群聊功能已研发，<RouterLink class="siteChatLink" to="/GroupChat">点我</RouterLink>使用群聊功能</span>
        </div>
    </div>
    <div class="toolItem">
        <h2>第三代海岏私服APP--海岏之庭</h2>
        <div class="author">代码贡献 chip127 web-to-app团队</div>
        <div class="intro">海岏私服的集成式安卓APP，更方便快捷地在您的安卓手机上使用海岏私服，目前已经不再支持最新更新，欢迎期待第四代海岏私服APP</div>
        <div class="links">
            <a href="https://github.com/haiwanworldview/Courtyard-Of-Haiwan/releases/">
                <img class="ghBadge" src="/get-it-on-github.png" alt="Get it on GitHub">
            </a>
        <a href="https://github.com/haiwanworldview/Courtyard-Of-Haiwan/" target="_blank" rel="noopener noreferrer">项目仓库（空壳）</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>海岏wiki私服支站</h2>
        <div class="author">代码贡献 chip127 Miraheze团队</div>
        <div class="intro">作为海岏私服主站(wiki)施工以至于无法访问时的平替站点</div>
        <div class="links">
            <a href="https://haiwan.miraheze.org/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>Rail Map Toolkit</h2>
        <div class="author">代码贡献 ChitoWong thekingofcity langonginc SS9G-0047</div>
        <div class="intro">使用RM系类的地铁绘图工具包绘图</div>
        <div class="links">
            <a href="https://railmapgen.org" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/railmapgen/railmapgen.github.io/" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>东璨wiki私服</h2>
        <div class="author">代码贡献 Au 安静</div>
        <div class="intro">挥洒青春的汗水，书写东璨华章</div>
        <div class="links">
            <a href="http://dontsan.whjmctshb.com" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/lhc45/fcloud3-dontsan" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>自制报站及走字屏模拟器</h2>
        <div class="author">代码贡献 380AM-0204</div>
        <div class="intro">使用该程序设计地铁报站及走字屏</div>
        <div class="links">
            <a href="https://gbh.zhengxian.top/zdy.php" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/zhuangzhengxian/gj/" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>Umamichi的工具箱</h2>
        <div class="author">代码贡献 Umamichi</div>
        <div class="intro">使用Umamichi开发的工具箱</div>
        <div class="links">
            <a href="https://umamichi.moe" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/Unnamed2964/umamichi.moe/" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>Railability</h2>
        <div class="author">代码贡献 Railability</div>
        <div class="intro">用Railability轻松创作自己的线路图</div>
        <div class="links">
            <a href="https://railab.cc/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/JasonXu134590/" target="_blank" rel="noopener noreferrer">项目作者页</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>Terraflight 模块化地形飞行模拟器</h2>
        <div class="author">代码贡献 chip127 TraeAI</div>
        <div class="intro">模块化地形飞行模拟器第一版，为使用AI生成、由chip127修改的先行初步试验版，仅为测试可行性，未来后续版本将代入海岏地形预设及东璨地形预设</div>
        <div class="links">
            <a href="https://terraflight.traesite.cn/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/hw-r/fcloud3-hw/blob/hw/terraflight-local-webcrawler.zip" target="_blank" rel="noopener noreferrer">代码(爬取)</a>
        </div>
        <div class="note terraflightNote">Terraflight 项目的独立网站已经停止更新，并已整合进入本网站保持更新。欢迎<RouterLink class="terraflightInlineLink" to="/Terraflight">点我</RouterLink>使用站内最新版 Terraflight</div>
    </div>
    <div class="toolItem">
        <h2>道路交通标志生成工具</h2>
        <div class="author">代码贡献 My天际线</div>
        <div class="intro">创作中国风路牌</div>
        <div class="links">
            <a href="https://www.myzhang.site/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>开放地图编辑器CGoMap</h2>
        <div class="author">代码贡献 CentralGo</div>
        <div class="intro">创作独属于自己的交互式架空/现实地图</div>
        <div class="links">
            <a href="https://centralgo.site/dev/openmap/editor/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/CGo-Project/CGo-OpenMap/" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>Devfile</h2>
        <div class="author">代码贡献 Devfile团队</div>
        <div class="intro">使用devfile将HTML转为带有SSL专用连接证书的网站</div>
        <div class="links">
            <a href="https://devfile.cn" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>滨蜀酱的小金库</h2>
        <div class="author">代码贡献 binshu2233</div>
        <div class="intro">滨蜀的工具箱</div>
        <div class="links">
            <a href="https://binshu.icu" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/binshu2233" target="_blank" rel="noopener noreferrer">作者首页</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>地形图生成器</h2>
        <div class="author">代码贡献 Au</div>
        <div class="intro">使用随机算法生成富有轮廓细节的地形图，可用于获取灵感或直接作为创作底图</div>
        <div class="links">
            <a href="http://mapgen.jowei19.com" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://gitee.com/au114514/mapgen" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>Mini Metro Web</h2>
        <div class="author">代码贡献 江户川瑞安</div>
        <div class="intro">使用迷你地铁样式地铁线路图绘制器绘制地铁线路图</div>
        <div class="links">
            <a href="https://mini-metro-web.gitlab.io" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/RyanEdo/mini-metro-web" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>GPS-PFD</h2>
        <div class="author">代码贡献 SamToki团队</div>
        <div class="intro">运用GPS或手动模拟PFD(主飞行显示器)</div>
        <div class="links">
            <a href="https://samtoki.github.io/GPS-PFD/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
    </div>
    <div class="toolItem">
        <h2>图片转换器</h2>
        <div class="author">代码贡献 ImageResizer团队</div>
        <div class="intro">在线对各种图片进行格式转换、裁剪、尺寸调整、压缩等操作</div>
        <div class="links">
            <a href="https://imageresizer.com/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
    </div>
    <div class="toolItem">
        <h2>TransitCanvas 轨道工坊</h2>
        <div class="author">代码贡献 TransitCanvas</div>
        <div class="intro">用TransitCanvas轨道工坊轻松创作自己的线路图</div>
        <div class="links">
            <a href="https://www.metro-designer.com/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>Tennessine</h2>
        <div class="author">代码贡献 Tennessine</div>
        <div class="intro">用Tennessine工具自行创作</div>
        <div class="links">
            <a href="https://tennessine.co.uk/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>Metro Map Tool</h2>
        <div class="author">代码贡献 zeenyonug</div>
        <div class="intro">在线绘制地铁线路图，可自由编辑线路与车站，并导出图片</div>
        <div class="links">
            <a href="https://zeenyonug.github.io/Metro-Line-Map-Drawing-Tool-gw/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/zeenyonug/Metro-Line-Map-Drawing-Tool" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
        <div class="note">账户与本站不互通，需要单独注册</div>
    </div>
    <div class="toolItem">
        <h2>地名生成器</h2>
        <div class="author">代码贡献 南京精灵的灵芝</div>
        <div class="intro">在线生成地名</div>
        <div class="links">
            <a href="http://static.wiki.jowei19.com/upload/ea21ixqc.html" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="http://static.wiki.jowei19.com/upload/kjmneu1a.py" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>CentralGo 设计工作室</h2>
        <div class="author">代码贡献 CentralGo</div>
        <div class="intro">设计工作室 5.0，提供全流程轨道交通视觉设计体验，可用于线路站序、导向标志等内容的编辑创作</div>
        <div class="links">
            <a href="https://centralgo.site/vitool/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
        </div>
    </div>
    <div class="toolItem">
        <h2>MiaoCut AI 抠图</h2>
        <div class="author">代码贡献 midcodehub</div>
        <div class="intro">免费在线 AI 抠图工具，基于 BiRefNet 分割模型，约 1 秒输出高清透明 PNG，无水印、免注册、纯内存处理，另支持去水印、证件照、老照片修复等功能</div>
        <div class="links">
            <a href="https://miaocut.app/zh/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/midcodehub/miaoCut" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>轨道交通视觉设计工坊</h2>
        <div class="author">代码贡献 RacherMaykii</div>
        <div class="intro">面向 Minecraft 城市与虚构轨道交通的可视化设计工坊，支持线路站序图、出入口站名标识与轨道配线图的编辑和导出</div>
        <div class="links">
            <a href="https://rachermaykii.github.io/transit-map-generator/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
            <a href="https://github.com/RacherMaykii/transit-map-generator" target="_blank" rel="noopener noreferrer">项目源码</a>
        </div>
    </div>
    <div class="toolItem">
        <h2>BgSub 智能背景去除</h2>
        <div class="author">代码贡献 BgSub</div>
        <div class="intro">在浏览器本地运行的 AI 背景去除与替换工具，图片不上传、保护隐私，另支持 AI 调色与艺术滤镜</div>
        <div class="links">
            <a href="https://zh.bgsub.com/" target="_blank" rel="noopener noreferrer">
                <button class="ok">进入使用</button></a>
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
    .ghBadge{
        width: auto;
        height: 70px;
        max-height: none;
        border-radius: 0;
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
    .terraflightNote{
        color: #000;
    }
    .terraflightInlineLink{
        color: #f97316;
        text-decoration: underline;
    }
    .qqGroupNote{
        display: flex;
        flex-wrap: wrap;
        justify-content: center;
        align-items: center;
        gap: 6px 16px;
        text-align: center;
    }
    .siteChatTip{
        color: #000;
    }
    .siteChatLink{
        color: #f97316;
        text-decoration: underline;
    }
}
</style>