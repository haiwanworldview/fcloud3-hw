<script setup lang="ts">
import { computed } from 'vue';
import { RouterLink } from 'vue-router';
import type { FicKitRecentWorkItem } from '@/models/etc/ficKitArticle';

const props = defineProps<{
    items: FicKitRecentWorkItem[]
}>()

const bookBackground = 'linear-gradient(135deg, #F9E79F 0%, #F7DC6F 100%)'

function getItemRoute(item: FicKitRecentWorkItem) {
    if (item.Type === 'article') {
        return { name: 'fickit-article', query: { articleId: String(item.Id) } }
    }
    return { name: 'fickit-article', query: { novelId: String(item.Id) } }
}

function formatWordCount(count: number): string {
    if (count >= 10000) return `${(count / 10000).toFixed(1)}万字`
    if (count >= 1000) return `${(count / 1000).toFixed(1)}千字`
    return `${count}字`
}

const squareRoute = computed(() => ({ name: 'fickit-article' }))
</script>

<template>
    <div class="ficKitBookshelf">
        <div class="sectionHeader">
            <div class="areaTitle">庭堂文库 Article</div>
            <div class="sectionSubtitle">这是海岏架空世界团队的文库，无论是否为海岏成员，都欢迎爱好文学的朋友们在此上传作品，以文学为友树青春华章</div>
        </div>
        <div class="shelf">
            <RouterLink
                v-for="item in items"
                :key="`${item.Type}-${item.Id}`"
                class="book"
                :to="getItemRoute(item)"
                :style="{ background: bookBackground }"
            >
                <div class="bookCoverFrame" v-if="item.CoverImage">
                    <img :src="item.CoverImage" :alt="item.Title || '封面'"/>
                </div>
                <div class="bookContent">
                    <div class="bookTitle">{{ item.Title || '无标题' }}</div>
                    <div class="bookMeta">
                        <span v-if="item.AuthorName">{{ item.AuthorName }}</span>
                        <span>{{ formatWordCount(item.WordCount) }}</span>
                    </div>
                </div>
            </RouterLink>
        </div>
        <div v-if="items.length === 0" class="emptyState">
            暂无作品
        </div>
        <div class="enterLibraryWrap">
            <RouterLink class="enterLibrary" :to="squareRoute">点击查看更多文章</RouterLink>
        </div>
    </div>
</template>

<style scoped lang="scss">
.ficKitBookshelf{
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
        color: #5c4033;
        text-align: center;
        max-width: 600px;
        line-height: 1.5;
    }
}

.enterLibraryWrap{
    display: flex;
    justify-content: center;
    margin-top: 16px;
}

.enterLibrary{
    display: inline-block;
    font-size: 14px;
    color: #fff;
    background: linear-gradient(135deg, #8B4513 0%, #5D2E46 100%);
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

.shelf{
    display: flex;
    justify-content: center;
    align-items: flex-end;
    gap: 20px;
    padding: 20px 30px 0px 30px;
    background: linear-gradient(to bottom, transparent 0%, transparent calc(100% - 16px), #8B4513 calc(100% - 16px), #5D2E46 100%);
    border-radius: 4px;
    min-height: 260px;
    box-shadow: 0 8px 30px rgba(30,58,138,0.08);
}

.book{
    width: 150px;
    height: 220px;
    flex-shrink: 0;
    border-radius: 4px 8px 8px 4px;
    box-shadow: 2px 4px 10px rgba(0,0,0,0.25);
    text-decoration: none;
    color: #1a1a1a;
    position: relative;
    overflow: hidden;
    transition: transform 0.25s ease, box-shadow 0.25s ease;
    display: flex;
    flex-direction: column;
    align-items: center;
    padding: 18px 12px 12px 12px;
    gap: 12px;
    box-sizing: border-box;
    &::before{
        content: '';
        position: absolute;
        left: 0;
        top: 0;
        bottom: 0;
        width: 8px;
        background: #B8860B;
        border-radius: 4px 0 0 4px;
    }
    &:hover{
        transform: translateY(-8px) scale(1.02);
        box-shadow: 4px 12px 20px rgba(0,0,0,0.35);
    }
}

.bookCoverFrame{
    width: 100%;
    aspect-ratio: 16 / 10;
    flex-shrink: 0;
    border-radius: 3px;
    border: 2px solid rgba(255,255,255,0.35);
    background: rgba(0,0,0,0.12);
    overflow: hidden;
    display: flex;
    align-items: center;
    justify-content: center;
    box-shadow: inset 0 0 8px rgba(0,0,0,0.2);
    img{
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
    }
}

.bookContent{
    flex: 1;
    min-height: 0;
    width: 100%;
    display: flex;
    flex-direction: column;
    gap: 6px;
    text-align: center;
    justify-content: center;
    z-index: 1;
}

.bookTitle{
    font-family: 'Microsoft YaHei', 'SimHei', 'Helvetica Neue', Arial, sans-serif;
    font-size: 15px;
    font-weight: bold;
    line-height: 1.4;
    display: -webkit-box;
    -webkit-line-clamp: 3;
    -webkit-box-orient: vertical;
    overflow: hidden;
}

.bookMeta{
    font-size: 11px;
    opacity: 0.85;
    display: flex;
    flex-direction: column;
    gap: 2px;
}

.emptyState{
    text-align: center;
    padding: 40px;
    color: #666;
    font-size: 14px;
}

@media screen and (max-width: 1100px) {
    .ficKitBookshelf{
        padding: 0px 15px 20px 15px;
    }
    .shelf{
        gap: 15px;
        padding: 15px 20px 0px 20px;
        min-height: 220px;
    }
    .book{
        width: 120px;
        height: 180px;
    }
    .book:nth-child(n+7){
        display: none;
    }
}

@media screen and (max-width: 900px) {
    .book:nth-child(n+5){
        display: none;
    }
}

@media screen and (max-width: 700px) {
    .book:nth-child(n+5),
    .book:nth-child(n+7){
        display: flex;
    }
    .shelf{
        flex-direction: column;
        align-items: stretch;
        justify-content: flex-start;
        gap: 8px;
        padding: 12px 12px 12px 22px;
        background: linear-gradient(135deg, #f8fafc 0%, #e2e8f0 100%);
        border: 1px solid #e2e8f0;
        border-radius: 12px;
        box-shadow: 0 4px 16px rgba(30,58,138,0.06);
        min-height: unset;
        position: relative;
        &::before{
            content: '';
            position: absolute;
            left: 0;
            top: 0;
            bottom: 0;
            width: 10px;
            background: linear-gradient(to bottom, #8B4513 0%, #5D2E46 100%);
            border-radius: 12px 0 0 12px;
            box-shadow: inset -2px 0 4px rgba(0,0,0,0.15);
        }
    }
    .book{
        width: 100%;
        height: auto;
        min-height: 46px;
        flex-direction: row;
        align-items: center;
        justify-content: flex-start;
        padding: 10px 14px;
        gap: 12px;
        border-radius: 8px;
        background: linear-gradient(135deg, #F9E79F 0%, #F7DC6F 100%);
        color: #1a1a1a;
        box-shadow: 0 1px 3px rgba(0,0,0,0.12);
        &::before{
            width: 4px;
            background: #B8860B;
            border-radius: 8px 0 0 8px;
        }
        &:hover{
            transform: translateY(-1px);
            box-shadow: 0 4px 12px rgba(0,0,0,0.2);
        }
    }
    .bookCoverFrame{
        display: none;
    }
    .bookContent{
        flex: 1;
        min-width: 0;
        align-items: flex-start;
        text-align: left;
        gap: 2px;
    }
    .bookTitle{
        font-size: 14px;
        font-weight: 600;
        -webkit-line-clamp: 1;
        color: #1a1a1a;
    }
    .bookMeta{
        flex-direction: row;
        gap: 10px;
        font-size: 11px;
        color: #1a1a1a;
        opacity: 0.85;
    }
}
</style>