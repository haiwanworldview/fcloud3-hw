<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { OpRecordViewResult, OpRecordViewModel, OpTypeReadable, OpTypeColor, TargetTypeReadable, OpRecordTargetType, OpRecordOpType } from '@/models/messages/opRecord';
import { injectApi, injectPop } from '@/provides';
import Loading from '../Loading.vue';
import { useFilesRoutesJump } from '@/pages/Files/routes/routesJump';
import { useWikiParsingRoutesJump } from '@/pages/WikiParsing/routes/routesJump';
import { useIdentityRoutesJump } from '@/pages/Identities/routes/routesJump';
import { useWikiRoutesJump } from '@/pages/Wiki/routes/routesJump';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';

const props = defineProps<{
    wikiId?: number,
    user?: number
}>()
const { jumpToDirFromIdRoute, jumpToViewFileItemRoute } = useFilesRoutesJump()
const { jumpToViewParaRawContentRoute } = useWikiRoutesJump()
const { jumpToViewWikiFromIdRoute } = useWikiParsingRoutesJump()
const { jumpToUserCenterFromIdRoute, jumpToLogin } = useIdentityRoutesJump();
const idenStore = useIdentityInfoStore()
const api = injectApi();
const records = ref<OpRecordViewModel[]>([])
const access = ref<OpRecordViewResult>()
const loaded = ref(false)
const requesting = ref(false)
const pop = injectPop()

const forWiki = computed(()=>!!props.wikiId)

async function load(active:boolean){
    if(forWiki.value){
        const resp = await api.messages.opRecord.getRecordsOfWiki(props.wikiId ?? 0)
        if(resp){
            records.value = resp
        }
    } else {
        const resp = await api.messages.opRecord.get(records.value.length, props.user)
        if(resp){
            access.value = resp
            if(resp.CanView){
                records.value.push(...resp.Items);
                if(resp.Items.length === 0 && active)
                    pop.value.show("没有更多了", "warning")
            }
        }
    }
}
async function requestAccess(){
    if(!props.user || requesting.value)
        return
    requesting.value = true
    const ok = await api.messages.opRecord.requestView(props.user)
    requesting.value = false
    if(ok && access.value){
        access.value.Pending = true
        access.value.CanRequest = false
        access.value.Message = "已提交申请，等待站长同意"
    }
}
onMounted(async()=>{
    await load(false);
    loaded.value = true
})
</script>

<template>
<div class="opRecords">
    <div v-if="!forWiki && access && !access.CanView" class="accessGate">
        <div class="gateTitle">最近动态需站长授权</div>
        <div class="gateHint">{{ access.Message }}</div>
        <button v-if="access.Pending" class="gateBtn pending" disabled>已申请，等待站长同意</button>
        <button v-else-if="access.CanRequest" class="gateBtn" :disabled="requesting" @click="requestAccess">
            {{ requesting ? '提交中…' : '申请站长同意' }}
        </button>
        <button v-else-if="idenStore.iden.Id <= 0" class="gateBtn" @click="()=>jumpToLogin()">登录后申请</button>
    </div>
    <template v-if="forWiki || (access && access.CanView)">
        <div v-if="!forWiki && access?.IsSelf && !access.Approved" class="selfHint">
            当前仅你和站长可以查看，其他人需经站长同意
        </div>
        <div v-for="r in records" :key="r.Id" class="record">
            <div class="meta">
                <div class="un">{{ r.UserName }}</div>
                <div class="opType" :style="{color: OpTypeColor(r.OpType)}">
                    {{ OpTypeReadable(r.OpType) }}
                </div>
                <div class="tarType">{{ TargetTypeReadable(r.TargetType) }}</div>
            </div>
            <div class="c">
                <template v-if="r.TargetType==OpRecordTargetType.WikiItem">
                    <RouterLink v-if="r.OtherObjId && r.OpType == OpRecordOpType.Edit"
                        :to="jumpToViewParaRawContentRoute(r.OtherObjId)" target="_blank">{{ r.Content }}</RouterLink>
                    <RouterLink v-else 
                        :to="jumpToViewWikiFromIdRoute(r.TargetObjId)" target="_blank">{{ r.Content }}</RouterLink>
                </template>
                <RouterLink v-else-if="r.TargetType==OpRecordTargetType.FileDir" 
                    :to="jumpToDirFromIdRoute(r.TargetObjId)" target="_blank">{{ r.Content }}</RouterLink>
                <RouterLink v-else-if="r.TargetType==OpRecordTargetType.User"
                    :to="jumpToUserCenterFromIdRoute(r.TargetObjId)" target="_blank">{{ r.Content }}</RouterLink>
                <RouterLink v-else-if="r.TargetType==OpRecordTargetType.FileItem"
                    :to="jumpToViewFileItemRoute(r.TargetObjId)" target="_blank">{{ r.Content }}</RouterLink>
                <div v-else>{{ r.Content }}</div>
            </div>
            <div class="t">{{ r.Time }}</div>
        </div>
        <div v-if="!forWiki" class="more" @click="load(true)">加载更多</div>
    </template>
    <Loading v-if="!loaded"></Loading>
</div>

</template>

<style scoped lang="scss">
.accessGate{
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 12px;
    min-height: 220px;
    padding: 24px;
    box-sizing: border-box;
    background: #f8fafc;
    border: 1px solid #e2e8f0;
    border-radius: 8px;
    text-align: center;
}
.gateTitle{
    font-size: 16px;
    font-weight: 600;
    color: #334155;
}
.gateHint{
    max-width: 280px;
    font-size: 13px;
    line-height: 1.7;
    color: #64748b;
}
.gateBtn{
    padding: 6px 18px;
    border: 1px solid #2563eb;
    border-radius: 6px;
    background: #2563eb;
    color: #fff;
    font-size: 13px;
    cursor: pointer;
}
.gateBtn:hover{
    border-color: #1d4ed8;
    background: #1d4ed8;
}
.gateBtn:disabled{
    border-color: #cbd5e1;
    background: #e2e8f0;
    color: #94a3b8;
    cursor: not-allowed;
}
.gateBtn.pending{
    border-color: #fcd34d;
    background: #fef3c7;
    color: #92400e;
}
.selfHint{
    margin-bottom: 10px;
    padding: 6px 10px;
    border-radius: 6px;
    background: #fff7ed;
    color: #9a3412;
    font-size: 12px;
    text-align: center;
}
.record{
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    background-color: #eee;
    margin-bottom: 10px;
    padding: 5px;
}
.meta{
    display: flex;
    gap: 5px
}
.un{
    font-weight: bold;
}
.t{
    color: #666
}
.c{
    color: black;
    background-color: #ddd;
    margin: 5px 0px 5px 0px;
    padding: 5px;
    a{
        color:black
    }
}
.more{
    text-align: center;
    color:#666;
    cursor: pointer;
    margin-bottom: 50px;
    &:hover{
        color: black;
        text-decoration: underline;
    }
}
</style>
