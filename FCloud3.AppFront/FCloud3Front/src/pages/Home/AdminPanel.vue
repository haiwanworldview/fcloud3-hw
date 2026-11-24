<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { injectApi, injectPop } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';
import { AdminGroupDetail, AdminUserDetail, AdminWikiDetail } from '@/models/etc/adminPanel';
import { useIdentityRoutesJump } from '../Identities/routes/routesJump';
import { useWikiParsingRoutesJump } from '../WikiParsing/routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';

const api = injectApi();
const pop = injectPop();
const idenStore = useIdentityInfoStore();
const { jumpToLogin } = useIdentityRoutesJump();
const { jumpToUserCenter, jumpToUserGroup } = useIdentityRoutesJump();
const { jumpToViewWiki } = useWikiParsingRoutesJump();

const isAdmin = computed(()=> (idenStore.iden.Type ?? 0) >= UserType.Admin)
const isLoggedIn = computed(()=> idenStore.iden.Id > 0)

/** 全屏通知 */
const startDate = ref('');
const endDate = ref('');
const content = ref('');
const link = ref('');
const savingAnn = ref(false);
async function loadSavedAnnouncement(){
    const data = await api.etc.siteAnnouncement.saved();
    if(data){
        startDate.value = data.StartDate;
        endDate.value = data.EndDate;
        content.value = data.Content;
        link.value = data.Link;
    }
}
async function saveAnnouncement(){
    if(!startDate.value || !endDate.value){
        pop.value?.show('请填写通知的开始和结束日期','warning');
        return;
    }
    if(!content.value.trim()){
        pop.value?.show('请填写通知内容','warning');
        return;
    }
    if(startDate.value > endDate.value){
        pop.value?.show('开始日期不能晚于结束日期','warning');
        return;
    }
    savingAnn.value = true;
    const ok = await api.etc.siteAnnouncement.set(startDate.value, endDate.value, content.value, link.value);
    savingAnn.value = false;
    if(ok){
        pop.value?.show('通知已保存，所有用户进入首页时会看到','success');
    }
}
async function clearAnnouncement(){
    const ok = await api.etc.siteAnnouncement.clear();
    if(ok){
        startDate.value = '';
        endDate.value = '';
        content.value = '';
        link.value = '';
    }
}

/** ID 查询 */
const queryType = ref<'user'|'group'|'wiki'>('user');
const queryId = ref<string>('');
const querying = ref(false);
const userRes = ref<AdminUserDetail|null>(null);
const groupRes = ref<AdminGroupDetail|null>(null);
const wikiRes = ref<AdminWikiDetail|null>(null);
function resetResult(){
    userRes.value = null;
    groupRes.value = null;
    wikiRes.value = null;
}
async function doQuery(){
    const id = Number(queryId.value);
    if(!id || id <= 0 || !Number.isInteger(id)){
        pop.value?.show('请输入正确的 ID（正整数）','warning');
        return;
    }
    resetResult();
    querying.value = true;
    if(queryType.value === 'user'){
        userRes.value = (await api.etc.adminQuery.user(id)) ?? null;
    }else if(queryType.value === 'group'){
        groupRes.value = (await api.etc.adminQuery.group(id)) ?? null;
    }else{
        wikiRes.value = (await api.etc.adminQuery.wiki(id)) ?? null;
    }
    querying.value = false;
}

onMounted(()=>{
    setTitleTo('管理员操作');
})
watch(isAdmin, (v)=>{
    if(v)
        loadSavedAnnouncement();
}, {immediate:true})
onUnmounted(()=>{
    recoverTitle()
})
</script>

<template>
    <div class="adminPanel">
        <h1>管理员操作</h1>
        <div v-if="!isLoggedIn" class="guard">
            <div>请先登录管理员账号</div>
            <button @click="jumpToLogin()">前往登录</button>
        </div>
        <div v-else-if="!isAdmin" class="guard">
            <div>该页面仅管理/超管可访问</div>
        </div>
        <template v-else>
            <div class="card">
                <h2>全屏通知</h2>
                <p class="hint">设置后所有用户进入首页都会看到该通知（日期区间内有效，含首尾两天）。</p>
                <div class="formRow">
                    <label>通知时间</label>
                    <div class="dateRange">
                        <input type="date" v-model="startDate"/>
                        <span>至</span>
                        <input type="date" v-model="endDate"/>
                    </div>
                </div>
                <div class="formRow">
                    <label>通知内容</label>
                    <textarea v-model="content" rows="4" placeholder="请输入通知内容"></textarea>
                </div>
                <div class="formRow">
                    <label>详情链接</label>
                    <input v-model="link" placeholder="https://...（通知中的“点我查看更多”将跳转到此链接）"/>
                </div>
                <div class="btns">
                    <button class="saveBtn" :disabled="savingAnn" @click="saveAnnouncement">{{ savingAnn ? '保存中…' : '保存通知' }}</button>
                    <button class="clearBtn" @click="clearAnnouncement">清除当前通知</button>
                </div>
            </div>

            <div class="card">
                <h2>ID 查询详情</h2>
                <div class="queryType">
                    <label><input type="radio" value="user" v-model="queryType" @change="resetResult"/> 用户</label>
                    <label><input type="radio" value="group" v-model="queryType" @change="resetResult"/> 用户组</label>
                    <label><input type="radio" value="wiki" v-model="queryType" @change="resetResult"/> 词条</label>
                </div>
                <div class="queryRow">
                    <input v-model="queryId" type="number" min="1" placeholder="输入 ID" @keyup.enter="doQuery"/>
                    <button :disabled="querying" @click="doQuery">{{ querying ? '查询中…' : '查询' }}</button>
                </div>

                <table v-if="userRes" class="resultTable"><tbody>
                    <tr><td>用户名称</td><td>{{ userRes.Name }}</td></tr>
                    <tr><td>用户 ID</td><td>{{ userRes.Id }}</td></tr>
                    <tr><td>等级</td><td>{{ userRes.Level }}</td></tr>
                    <tr><td>最后操作</td><td>{{ userRes.LastOperation || '—' }}<span v-if="userRes.LastOperationTime" class="time">（{{ userRes.LastOperationTime }}）</span></td></tr>
                    <tr><td>最后作品</td><td>{{ userRes.LastWork || '—' }}<span v-if="userRes.LastWorkTime" class="time">（{{ userRes.LastWorkTime }}）</span></td></tr>
                    <tr><td>最后评论</td><td>{{ userRes.LastComment || '—' }}<span v-if="userRes.LastCommentTime" class="time">（{{ userRes.LastCommentTime }}）</span></td></tr>
                    <tr><td>加入的用户组</td><td>{{ userRes.Groups || '无' }}</td></tr>
                    <tr><td>操作</td><td><button @click="jumpToUserCenter(userRes.RawName)">跳转至个人页面</button></td></tr>
                </tbody></table>

                <table v-else-if="groupRes" class="resultTable"><tbody>
                    <tr><td>用户组名称</td><td>{{ groupRes.Name }}</td></tr>
                    <tr><td>用户组 ID</td><td>{{ groupRes.Id }}</td></tr>
                    <tr><td>最后操作</td><td>{{ groupRes.LastOperation ? groupRes.LastOperation + '（' + groupRes.LastOperationTime + '）' : groupRes.LastOperationTime }}</td></tr>
                    <tr><td>组长</td><td>{{ groupRes.Owner }}</td></tr>
                    <tr><td>人数</td><td>{{ groupRes.MemberCount }}</td></tr>
                    <tr><td>创建时间</td><td>{{ groupRes.Created }}</td></tr>
                    <tr><td>操作</td><td><button @click="jumpToUserGroup(groupRes.Id)">跳转至用户组页面</button></td></tr>
                </tbody></table>

                <table v-else-if="wikiRes" class="resultTable"><tbody>
                    <tr><td>词条名称</td><td>{{ wikiRes.Title }}</td></tr>
                    <tr><td>词条 ID</td><td>{{ wikiRes.Id }}</td></tr>
                    <tr><td>创建人</td><td>{{ wikiRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ wikiRes.Created }}</td></tr>
                    <tr><td>拥有者</td><td>{{ wikiRes.Owner }}</td></tr>
                    <tr><td>更新者</td><td>{{ wikiRes.Updater }}</td></tr>
                    <tr><td>最近更新时间</td><td>{{ wikiRes.LastActive }}</td></tr>
                    <tr><td>被举报次数</td><td>{{ wikiRes.ReportCount }}</td></tr>
                    <tr><td>状况</td><td>{{ wikiRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button @click="jumpToViewWiki(wikiRes.UrlPathName)">跳转至词条页面</button></td></tr>
                </tbody></table>
            </div>
        </template>
    </div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.adminPanel{
    max-width: 900px;
    margin: 0 auto;
    padding: 10px 12px 40px;
}
h1{
    text-align: center;
}
h2{
    font-size: 18px;
    margin: 0 0 8px;
}
.card{
    background-color: #f5f6f8;
    border-radius: 8px;
    padding: 16px;
    margin-bottom: 18px;
}
.hint{
    color: #666;
    font-size: 13px;
    margin: 0 0 12px;
}
.formRow{
    display: flex;
    gap: 12px;
    align-items: flex-start;
    margin-bottom: 12px;
    label{
        width: 90px;
        flex-shrink: 0;
        color: #444;
        padding-top: 6px;
    }
    textarea{
        flex: 1;
        resize: vertical;
        padding: 8px;
    }
    input{
        flex: 1;
        padding: 6px 8px;
    }
}
.dateRange{
    display: flex;
    gap: 8px;
    align-items: center;
    flex: 1;
    input{
        flex: 1;
    }
}
.btns{
    display: flex;
    gap: 10px;
    justify-content: center;
}
.saveBtn{
    background-color: #16a34a;
    color: white;
    border: none;
    border-radius: 4px;
    padding: 6px 22px;
    cursor: pointer;
}
.saveBtn:hover{
    background-color: #15803d;
}
.clearBtn{
    background-color: #fef2f2;
    color: #b91c1c;
    border: 1px solid #fecaca;
    border-radius: 4px;
    padding: 6px 16px;
    cursor: pointer;
}
.queryType{
    display: flex;
    gap: 24px;
    margin-bottom: 12px;
    label{
        display: flex;
        align-items: center;
        gap: 6px;
        cursor: pointer;
    }
}
.queryRow{
    display: flex;
    gap: 10px;
    margin-bottom: 14px;
    input{
        width: 160px;
        padding: 6px 8px;
    }
}
.resultTable{
    width: 100%;
    border-collapse: collapse;
    background: white;
    td{
        border: 1px solid #e5e7eb;
        padding: 8px 10px;
        font-size: 14px;
        word-break: break-all;
    }
    td:first-child{
        width: 130px;
        background-color: #f9fafb;
        color: #555;
    }
}
.time{
    color: #999;
    font-size: 12px;
}
.guard{
    text-align: center;
    padding: 60px 0;
    color: #666;
    button{
        margin-top: 12px;
        padding: 6px 20px;
    }
}
</style>
