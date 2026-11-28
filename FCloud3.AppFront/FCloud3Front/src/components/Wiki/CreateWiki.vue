<script setup lang="ts">
import { useWikiParsingRoutesJump } from '@/pages/WikiParsing/routes/routesJump';
import { injectApi } from '@/provides';
import Notice from '../Notice.vue';
import { useUrlPathNameConverter } from '@/utils/urlPathName';
import { guideInfo } from '@/utils/guideInfo';
import { onMounted, ref } from 'vue';
import { RouterLink } from 'vue-router';

const props = defineProps<{
    inDirId?:number,
    noH1?:boolean
}>();
const {jumpToViewWiki, jumpToViewWikiRoute} = useWikiParsingRoutesJump();
const {name:creatingWikiTitle, converted:creatingWikiUrlPathName, run:runForWiki} = useUrlPathNameConverter();
const useWikiIdLink = ref<boolean>(false);
function generateFromTitle(){
    useWikiIdLink.value = false;
    runForWiki();
}
function generateFromWikiId(){
    useWikiIdLink.value = true;
    creatingWikiUrlPathName.value = "";
}
const guideText = ref<string|null|undefined>();
const regulationPathName = ref<string|null|undefined>();

const api = injectApi();
async function createWiki() {
    const title = creatingWikiTitle.value || "";
    if(useWikiIdLink.value){
        const wikiId = props.inDirId === undefined
            ? await api.wiki.wikiItem.createWithIdPath(title)
            : await api.wiki.wikiItem.createInDirWithIdPath(title, props.inDirId);
        if(wikiId){
            jumpToViewWiki(String(wikiId));
        }
        return;
    }
    if(props.inDirId === undefined){
        const resp = await api.wiki.wikiItem.create(title, creatingWikiUrlPathName.value||"")
        if(resp){
            jumpToViewWiki(creatingWikiUrlPathName.value);
        }
    }
    else{
        const resp = await api.wiki.wikiItem.createInDir(title, creatingWikiUrlPathName.value||"", props.inDirId)
        if(resp){
            jumpToViewWiki(creatingWikiUrlPathName.value);
        }
    }
}
onMounted(async()=>{
    guideText.value = guideInfo.createWiki
    regulationPathName.value = guideInfo.siteRegulations
})
</script>

<template>
    <h1 v-if="!noH1">新建词条</h1>
    <table><tbody>
        <tr>
            <td>词条<br />标题</td>
            <td><input v-model="creatingWikiTitle" placeholder="必填" /></td>
        </tr>
        <tr>
            <td>链接<br />名称</td>
            <td>
                <div class="pathButtons">
                    <button class="minor" @click="generateFromTitle">由标题生成(懒人)(不推荐)</button>
                    <button class="minor" @click="generateFromWikiId">由词条ID生成</button>
                </div>
                <input v-model="creatingWikiUrlPathName" :readonly="useWikiIdLink"
                    :placeholder="useWikiIdLink ? '保存后自动使用词条ID' : '必填'" spellcheck="false" />
                <div v-if="useWikiIdLink" class="idPathHint">保存后将以词条ID作为链接，如 /w/123</div>
            </td>
        </tr>
        <tr class="noneBackground">
            <td colspan="2">
                <button class="confirm" @click="createWiki">确认新建词条</button>
            </td>
        </tr>
    </tbody></table>
    <div v-if="regulationPathName" class="reguLink">
        <RouterLink :to="jumpToViewWikiRoute(regulationPathName)" target="_blank">查看系统使用规定</RouterLink>
    </div>
    <Notice v-if="guideText" type="warn">
        {{ guideText }}
    </Notice>
    <Notice type="info">
        请谨慎设置链接名称，每次修改将导致旧链接失效
    </Notice>
</template>

<style lang="scss" scoped>
    .pathButtons{
        display: flex;
        align-items: center;
        gap: 6px;
        flex-wrap: nowrap;
    }
    .pathButtons button{
        margin: 0;
        padding: 2px 5px;
        border-width: 1px;
        font-size: 12px;
        white-space: nowrap;
    }
    .idPathHint{
        margin-top: 6px;
        font-size: 12px;
        color: #64748b;
    }
    .reguLink{
        text-align: center;
        font-size: 16px;
        margin-top: 20px;
        margin-bottom: 20px;
        a{
            color: green;
            &:hover{
                color: darkgreen;
            }
        }
    }
</style>