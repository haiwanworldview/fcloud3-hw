<script setup lang="ts">
import { useTemplateRef } from 'vue';
import type { AarcSaveItem } from '@/models/etc/aarcSave';

const props = defineProps<{
    items: AarcSaveItem[]
}>()

const aarcBaseUrl = 'http://aarc.hwr.jowei19.com'
const sliderRef = useTemplateRef('sliderRef')

function getMiniUrl(miniUrl?: string): string {
    if (!miniUrl) return ''
    if (miniUrl.startsWith('http://') || miniUrl.startsWith('https://')) return miniUrl
    if (miniUrl.startsWith('/')) return `${aarcBaseUrl}${miniUrl}`
    return `${aarcBaseUrl}/${miniUrl}`
}

function getSaveUrl(item: AarcSaveItem): string {
    return `${aarcBaseUrl}/#/Editor/${item.id}`
}

function formatCounts(item: AarcSaveItem): string {
    const parts: string[] = []
    if (item.staCount > 0) parts.push(`${item.staCount} 站`)
    if (item.lineCount > 0) parts.push(`${item.lineCount} 线`)
    return parts.join(' · ') || '画布'
}

function scrollByDirection(direction: -1 | 1){
    const slider = sliderRef.value
    if(!slider) return
    const cardWidth = slider.firstElementChild?.getBoundingClientRect().width || 280
    const gap = 20
    slider.scrollBy({ left: direction * (cardWidth + gap), behavior: 'smooth' })
}
</script>

<template>
    <div class="latestCanvas">
        <div class="sectionHeader">
            <div class="areaTitle">最新画布 Canvas</div>
            <div class="sectionSubtitle">来自AARC线路绘图器<span class="highlight">(海岏)</span>的最新线路图与画布作品</div>
        </div>
        <div class="sliderOuter" v-if="items.length > 0">
            <button class="arrowBtn arrowLeft" @click="scrollByDirection(-1)" aria-label="向左滑动">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
                    <polyline points="15 18 9 12 15 6"></polyline>
                </svg>
            </button>
            <div class="canvasSlider" ref="sliderRef">
                <a
                    v-for="item in items"
                    :key="item.id"
                    class="canvasCard"
                    :href="getSaveUrl(item)"
                    target="_blank"
                    rel="noopener noreferrer"
                >
                    <div class="canvasCover">
                        <img v-if="item.miniUrl" :src="getMiniUrl(item.miniUrl)" :alt="item.name"/>
                        <div v-else class="coverPlaceholder">暂无预览</div>
                    </div>
                    <div class="canvasInfo">
                        <div class="canvasTitle">{{ item.name || '未命名画布' }}</div>
                        <div class="canvasIntro" v-if="item.intro">{{ item.intro }}</div>
                        <div class="canvasMeta">
                            <span v-if="item.ownerName" class="owner">{{ item.ownerName }}</span>
                            <span class="counts">{{ formatCounts(item) }}</span>
                        </div>
                        <div class="canvasActive" v-if="item.lastActive">
                            <span>活跃于 {{ item.lastActive }}</span>
                        </div>
                    </div>
                </a>
            </div>
            <button class="arrowBtn arrowRight" @click="scrollByDirection(1)" aria-label="向右滑动">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
                    <polyline points="9 18 15 12 9 6"></polyline>
                </svg>
            </button>
        </div>
        <div v-else class="emptyState">暂无画布作品</div>
        <div class="enterAarcWrap">
            <a class="enterAarc" :href="aarcBaseUrl" target="_blank" rel="noopener noreferrer">查看更多画布</a>
        </div>
    </div>
</template>

<style scoped lang="scss">
.latestCanvas{
    max-width: 1400px;
    margin: auto;
    padding: 0px 30px 30px 30px;
}

.sectionHeader{
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    margin-bottom: 20px;
    gap: 8px;
    .areaTitle{
        font-family: 'Microsoft YaHei', 'SimHei', 'Helvetica Neue', Arial, sans-serif;
        text-align: center;
        font-size: 24px;
        font-weight: bold;
    }
    .sectionSubtitle{
        font-size: 13px;
        color: #64748b;
        text-align: center;
        max-width: 600px;
        line-height: 1.5;
        .highlight{
            color: #4a7c59;
            font-weight: 700;
            margin: 0 2px;
        }
    }
}

.enterAarcWrap{
    display: flex;
    justify-content: center;
    margin-top: 16px;
}

.enterAarc{
    display: inline-block;
    font-size: 14px;
    color: #fff;
    background: linear-gradient(135deg, #4a7c59 0%, #3d6649 100%);
    text-decoration: none;
    padding: 8px 24px;
    border-radius: 4px;
    box-shadow: 0 2px 8px rgba(0,0,0,0.2);
    transition: all 0.2s ease;
    &:hover{
        transform: translateY(-2px);
        box-shadow: 0 4px 12px rgba(0,0,0,0.3);
    }
}

.sliderOuter{
    position: relative;
    display: flex;
    align-items: center;
}

.arrowBtn{
    position: absolute;
    top: 50%;
    transform: translateY(-50%);
    z-index: 2;
    width: 36px;
    height: 36px;
    border-radius: 50%;
    border: 1px solid #e2e8f0;
    background: #fff;
    color: #64748b;
    box-shadow: 0 4px 12px rgba(0,0,0,0.1);
    cursor: pointer;
    display: flex;
    align-items: center;
    justify-content: center;
    transition: all 0.2s ease;
    svg{
        width: 18px;
        height: 18px;
    }
    &:hover{
        background: #4a7c59;
        border-color: #4a7c59;
        color: #fff;
    }
    &.arrowLeft{
        left: -18px;
    }
    &.arrowRight{
        right: -18px;
    }
}

.canvasSlider{
    display: flex;
    gap: 20px;
    overflow-x: auto;
    overflow-y: hidden;
    scroll-behavior: smooth;
    scroll-snap-type: x mandatory;
    padding: 4px 2px;
    /* 隐藏滚动条但保留滑动功能 */
    scrollbar-width: none;
    -ms-overflow-style: none;
    &::-webkit-scrollbar{
        display: none;
    }
}

.canvasCard{
    flex: 0 0 auto;
    width: 260px;
    display: flex;
    flex-direction: column;
    background: #fff;
    border-radius: 12px;
    overflow: hidden;
    border: 1px solid #e2e8f0;
    box-shadow: 0 4px 16px rgba(0,0,0,0.06);
    text-decoration: none;
    color: inherit;
    scroll-snap-align: start;
    transition: transform 0.2s ease, box-shadow 0.2s ease;
    &:hover{
        transform: translateY(-4px);
        box-shadow: 0 8px 24px rgba(0,0,0,0.12);
        .canvasTitle{
            color: #4a7c59;
        }
    }
}

.canvasCover{
    width: 100%;
    aspect-ratio: 16 / 10;
    background: #f1f5f9;
    overflow: hidden;
    position: relative;
    img{
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
        transition: transform 0.3s ease;
    }
    .coverPlaceholder{
        position: absolute;
        inset: 0;
        display: flex;
        align-items: center;
        justify-content: center;
        color: #94a3b8;
        font-size: 13px;
    }
    &:hover img{
        transform: scale(1.03);
    }
}

.canvasInfo{
    padding: 14px;
    display: flex;
    flex-direction: column;
    gap: 6px;
    min-height: 0;
}

.canvasTitle{
    font-family: 'Microsoft YaHei', 'SimHei', 'Helvetica Neue', Arial, sans-serif;
    font-size: 15px;
    font-weight: bold;
    color: #1e293b;
    line-height: 1.4;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
    transition: color 0.2s ease;
}

.canvasIntro{
    font-size: 12px;
    color: #64748b;
    line-height: 1.5;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
}

.canvasMeta{
    display: flex;
    align-items: center;
    gap: 8px;
    font-size: 12px;
    color: #475569;
    flex-wrap: wrap;
    .owner{
        font-weight: 600;
        color: #334155;
    }
    .counts{
        color: #64748b;
    }
}

.canvasActive{
    font-size: 11px;
    color: #94a3b8;
    margin-top: auto;
}

.emptyState{
    text-align: center;
    padding: 40px;
    color: #666;
    font-size: 14px;
}

@media screen and (max-width: 1100px) {
    .latestCanvas{
        padding: 0px 15px 20px 15px;
    }
    .arrowBtn{
        display: none;
    }
    .canvasSlider{
        gap: 16px;
    }
    .canvasCard{
        width: 220px;
    }
}

@media screen and (max-width: 900px) {
    .canvasCard{
        width: 200px;
    }
}

@media screen and (max-width: 480px) {
    .canvasCard{
        width: 160px;
    }
    .canvasInfo{
        padding: 12px;
    }
    .canvasIntro{
        -webkit-line-clamp: 1;
    }
}
</style>