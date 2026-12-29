<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue';
import { useRouter } from 'vue-router';
import { injectApi, injectHttp, injectPop, injectIdentityInfoProvider } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { UserType } from '@/models/identities/user';
import { AdminGroupDetail, AdminUserDetail, AdminWikiDetail, AdminMaterialDetail, LoginRestrictionItem, IssueItem, DailyLogItem, AdminFileDetail, InviteCodeItem, HumanVerificationFailureItem, HumanVerificationSettingData, HumanVerificationPreset, HumanVerificationOverride, HumanVerificationTypeFlags, EmailSettingsData, AdminChatLogResult, AdminChatLogItem, AdminQuerySearchItem } from '@/models/etc/adminPanel';
import { ChatReportItem, ChatReportStatus } from '@/models/messages/chatModeration';
import { applyHumanVerificationEnabled } from '@/utils/humanVerificationGate';
import HighRiskPassword from '@/components/HighRiskPassword.vue';
import IdentityCheckBox from '@/components/Identities/IdentityCheckBox.vue';
import { useIdentityRoutesJump } from '../Identities/routes/routesJump';
import { useWikiParsingRoutesJump } from '../WikiParsing/routes/routesJump';
import { recoverTitle, setTitleTo } from '@/utils/titleSetter';

const api = injectApi();
const pop = injectPop();
const idenStore = useIdentityInfoStore();
const router = useRouter();
function jumpToStatus(){
    router.push('/AdminPanel/Status');
}
function jumpToLocalConsole(){
    const url = `${location.protocol}//${location.hostname}:7755/`;
    const opened = window.open(url, '_blank', 'noopener');
    if (!opened) {
        pop.value?.show('控制台未能在新标签页打开：可能是浏览器拦截了弹窗，或控制台尚未启动。请允许本站弹窗、确认服务器 7755 端口已开放且控制台进程已运行后，再手动访问 ' + url, 'warning');
    }
}
const { jumpToLogin } = useIdentityRoutesJump();
const { jumpToUserCenter, jumpToUserGroup } = useIdentityRoutesJump();
const { jumpToViewWiki, jumpToViewWikiCmt } = useWikiParsingRoutesJump();

const isAdmin = computed(()=> (idenStore.iden.Type ?? 0) >= UserType.Admin)
const isSuperAdmin = computed(()=> (idenStore.iden.Type ?? 0) >= UserType.SuperAdmin)
const isStationMaster = computed(()=> (idenStore.iden.Type ?? 0) >= UserType.StationMaster)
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

/** 注册邀请码 */
const inviteCodes = ref<InviteCodeItem[]>([])
const newInviteCode = ref('')
const invitePermanent = ref(true)
const inviteExpireDate = ref('')
const inviteLoading = ref(false)
const inviteAdding = ref(false)
const editingInviteId = ref<number|null>(null)
const todayDate = new Date().toLocaleDateString('sv-SE')

function inviteExpireText(item:InviteCodeItem){
    return item.ExpireDate ? `至 ${item.ExpireDate}` : '永久有效'
}
function resetInviteForm(){
    editingInviteId.value = null
    newInviteCode.value = ''
    inviteExpireDate.value = ''
    invitePermanent.value = true
}
function editInviteCode(item:InviteCodeItem){
    editingInviteId.value = item.Id
    newInviteCode.value = item.Code
    invitePermanent.value = !item.ExpireDate
    inviteExpireDate.value = item.ExpireDate ?? ''
}
async function loadInviteCodes(){
    inviteLoading.value = true
    inviteCodes.value = await api.etc.inviteCode.list() ?? []
    inviteLoading.value = false
    if(editingInviteId.value !== null && !inviteCodes.value.some(x=>x.Id===editingInviteId.value))
        resetInviteForm()
}
async function addInviteCode(){
    const code = newInviteCode.value.trim()
    if(!/^[A-Za-z0-9_-]{4,32}$/.test(code)){
        pop.value?.show('邀请码应为4~32位字母、数字、下划线或短横线','warning')
        return
    }
    if(!invitePermanent.value && !inviteExpireDate.value){
        pop.value?.show('请选择有效期，或勾选永久有效','warning')
        return
    }
    if(!invitePermanent.value && inviteExpireDate.value < todayDate){
        pop.value?.show('有效期不能早于今天','warning')
        return
    }
    inviteAdding.value = true
    const expireDate = invitePermanent.value ? '' : inviteExpireDate.value
    const ok = editingInviteId.value === null
        ? await api.etc.inviteCode.create(code, expireDate)
        : await api.etc.inviteCode.update(editingInviteId.value, code, expireDate)
    inviteAdding.value = false
    if(ok){
        resetInviteForm()
        await loadInviteCodes()
        await loadDailyLogs()
    }
}
async function deleteInviteCode(item:InviteCodeItem){
    if(!window.confirm(`确定删除邀请码“${item.Code}”吗？`))
        return
    if(await api.etc.inviteCode.remove(item.Id)){
        if(editingInviteId.value === item.Id)
            resetInviteForm()
        await loadInviteCodes()
        await loadDailyLogs()
    }
}

/** ID 查询 */
const queryType = ref<'user'|'group'|'wiki'|'material'|'file'>('user');
const queryId = ref<string>('');
const querying = ref(false);
/** 链接查询：从链接自动识别对象类型与 ID，结果展示在链接查询卡片里 */
const queryLink = ref('');
const linkTarget = ref<{Kind:string, Id:number}|null>(null);
const resultHost = ref<'id'|'link'|'name'>('id');
const queryTypeText: Record<string,string> = {user:'用户', group:'用户组', wiki:'词条', material:'素材', file:'文件'};
function kindText(kind:string){ return queryTypeText[kind] ?? kind }
const userRes = ref<AdminUserDetail|null>(null);
const groupRes = ref<AdminGroupDetail|null>(null);
const wikiRes = ref<AdminWikiDetail|null>(null);
const materialRes = ref<AdminMaterialDetail|null>(null);
const fileRes = ref<AdminFileDetail|null>(null);
const userNewName = ref('');
const userNewPwd = ref('');
const userNewType = ref(1);
const editingOwnStationMasterType = computed(()=> isStationMaster.value && userRes.value?.Id === idenStore.iden.Id)
const canEditUserType = computed(()=> (isStationMaster.value || (userRes.value?.Type ?? 0) < UserType.StationMaster)
    && !editingOwnStationMasterType.value)
const wikiNewTitle = ref('');
const wikiNewUrl = ref('');
const wikiRemindContent = ref('');
const adminActing = ref(false);
const linkTargetText = computed(()=>{
    const t = linkTarget.value
    if(!t)
        return ''
    const name = t.Kind === 'user' ? userRes.value?.Name
        : t.Kind === 'group' ? groupRes.value?.Name
        : t.Kind === 'wiki' ? wikiRes.value?.Title
        : t.Kind === 'material' ? materialRes.value?.Name
        : fileRes.value?.Name
    return name ? `${kindText(t.Kind)}“${name}”（ID: ${t.Id}）` : `${kindText(t.Kind)}（ID: ${t.Id}）`
})
function onQueryTypeChange(){
    resetResult();
    resultHost.value = 'id';
}
function resetResult(){
    userRes.value = null;
    groupRes.value = null;
    wikiRes.value = null;
    materialRes.value = null;
    fileRes.value = null;
}
function openMaterialFile(){
    if(materialRes.value?.Src)
        window.open(materialRes.value.Src, '_blank')
}
function openFile(){
    if(fileRes.value?.Src)
        window.open(fileRes.value.Src, '_blank')
}
async function runQuery(type:typeof queryType.value, id:number){
    resetResult();
    if(type === 'user'){
        userRes.value = (await api.etc.adminQuery.user(id)) ?? null;
        if(userRes.value){
            userNewName.value = userRes.value.RawName;
            userNewType.value = userRes.value.Type;
            userNewPwd.value = '';
        }
    }else if(type === 'group'){
        groupRes.value = (await api.etc.adminQuery.group(id)) ?? null;
    }else if(type === 'wiki'){
        wikiRes.value = (await api.etc.adminQuery.wiki(id)) ?? null;
        if(wikiRes.value){
            wikiNewTitle.value = wikiRes.value.Title;
            wikiNewUrl.value = wikiRes.value.UrlPathName;
            wikiRemindContent.value = '';
        }
    }else if(type === 'material'){
        materialRes.value = (await api.etc.adminQuery.material(id)) ?? null;
    }else{
        fileRes.value = (await api.etc.adminQuery.file(id)) ?? null;
    }
}
async function doQuery(){
    const id = Number(queryId.value);
    if(!id || id <= 0 || !Number.isInteger(id)){
        pop.value?.show('请输入正确的 ID（正整数）','warning');
        return;
    }
    resultHost.value = 'id';
    querying.value = true;
    await runQuery(queryType.value, id);
    querying.value = false;
}
/** 名称搜索：模糊匹配后从候选里选一个，再走和 ID 查询完全一样的展示 */
const searchKeyword = ref('');
const searching = ref(false);
const searchDone = ref(false);
const searchItems = ref<AdminQuerySearchItem[]>([]);
const searchPicked = ref<AdminQuerySearchItem|null>(null);
async function doSearchByName(){
    const kw = searchKeyword.value.trim();
    if(!kw){
        pop.value?.show('请输入名称关键字','warning');
        return;
    }
    resetResult();
    resultHost.value = 'name';
    searchPicked.value = null;
    searching.value = true;
    searchDone.value = true;
    const data = await api.etc.adminQuery.searchByName(kw);
    searchItems.value = data ?? [];
    searchPicked.value = null;
    searching.value = false;
}
async function pickSearchItem(item:AdminQuerySearchItem){
    const kind = (item.Kind || '').toLowerCase() as typeof queryType.value;
    if(!queryTypeText[kind])
        return;
    searchPicked.value = item;
    queryType.value = kind;
    queryId.value = String(item.Id);
    resultHost.value = 'name';
    querying.value = true;
    await runQuery(kind, item.Id);
    querying.value = false;
}
/** 链接查询：先解析链接，再走和 ID 查询完全一样的查询与展示 */
async function doLinkQuery(){
    const link = queryLink.value.trim();
    if(!link){
        pop.value?.show('请输入链接','warning');
        return;
    }
    querying.value = true;
    const target = await api.etc.adminQuery.byLink(link);
    if(!target){
        linkTarget.value = null;
        querying.value = false;
        return;
    }
    const kind = (target.Kind || '').toLowerCase() as typeof queryType.value;
    if(!queryTypeText[kind]){
        pop.value?.show('该链接不是可查询的对象','warning');
        linkTarget.value = null;
        querying.value = false;
        return;
    }
    queryType.value = kind;
    queryId.value = String(target.Id);
    linkTarget.value = { Kind: kind, Id: target.Id };
    resultHost.value = 'link';
    await runQuery(kind, target.Id);
    querying.value = false;
}


/** 站长：只读查看私聊/群聊记录 */
const chatLogMode = ref<'private'|'group'>('private')
const chatUser1 = ref('')
const chatUser2 = ref('')
const chatGroup = ref('')
const chatLogDate = ref('')
const chatLog = ref<AdminChatLogResult|null>(null)
const chatLogLoading = ref(false)
const chatLogLoaded = ref(false)
function resetChatLog(){
    chatLog.value = null
    chatLogLoaded.value = false
}
async function queryChatLog(append = false){
    if(!isStationMaster.value)
        return
    if(chatLogMode.value === 'private'){
        if(!chatUser1.value.trim() || !chatUser2.value.trim()){
            pop.value?.show('请填写用户1和用户2的ID或用户名','warning')
            return
        }
    }else if(!chatGroup.value.trim()){
        pop.value?.show('请填写用户组ID或用户组名','warning')
        return
    }
    chatLogLoading.value = true
    const skip = append ? (chatLog.value?.Items.length ?? 0) : 0
    const data = chatLogMode.value === 'private'
        ? await api.etc.adminQuery.privateChatLog(chatUser1.value.trim(), chatUser2.value.trim(), chatLogDate.value, skip)
        : await api.etc.adminQuery.groupChatLog(chatGroup.value.trim(), chatLogDate.value, skip)
    chatLogLoading.value = false
    if(!data)
        return
    if(append && chatLog.value){
        chatLog.value.Items.push(...data.Items)
        chatLog.value.TotalCount = data.TotalCount
        chatLog.value.HasMore = data.HasMore
    }else{
        chatLog.value = data
    }
    chatLogLoaded.value = true
}
function clearChatLogDate(){
    chatLogDate.value = ''
    resetChatLog()
}
function formatBytes(n:number){
    if(n <= 0)
        return '0 B'
    if(n < 1024)
        return `${n} B`
    if(n < 1024 * 1024)
        return `${(n / 1024).toFixed(1)} KB`
    return `${(n / 1024 / 1024).toFixed(1)} MB`
}
function chatAttachmentText(item:AdminChatLogItem){
    const a = item.Attachment
    if(!a)
        return ''
    return `${a.TypeText}：${a.Name || '未命名'}（${formatBytes(a.ByteCount)}）`
}
function chatQuoteText(item:AdminChatLogItem){
    const q = item.Quote
    return q ? `引用${q.TypeText}（ID:${q.TargetId}）` : ''
}
function chatMentionText(item:AdminChatLogItem){
    return item.Mentions.length ? `@ ${item.Mentions.join('、')}` : ''
}

/** 当日整合日志 */
function localDateStr(d = new Date()){
    const pad = (n:number)=> String(n).padStart(2,'0')
    return `${d.getFullYear()}-${pad(d.getMonth()+1)}-${pad(d.getDate())}`
}
const dailyLogDate = ref(localDateStr())
const dailyLogs = ref<DailyLogItem[]>([])
const dailyLogLoading = ref(false)
const dailyLogCollapsed = ref(true)
const dailyLogCategory = ref('all')
const dailyLogKeyword = ref('')
const dailyLogTabs = computed(()=>{
    const count = (key:string)=> key==='all' ? dailyLogs.value.length : dailyLogs.value.filter(x=>x.Category===key).length
    return [
        {key:'all', label:'全部', count:count('all')},
        {key:'operation', label:'操作记录', count:count('operation')},
        {key:'comment', label:'评论与举报', count:count('comment')},
        {key:'chatreport', label:'聊天举报', count:count('chatreport')},
        {key:'user', label:'账号', count:count('user')},
        {key:'invitecode', label:'邀请码', count:count('invitecode')},
        {key:'email', label:'邮箱绑定', count:count('email')},
        {key:'passwordreset', label:'密码重置', count:count('passwordreset')},
        {key:'announcement', label:'公告', count:count('announcement')},
        {key:'material', label:'素材', count:count('material')},
        {key:'group', label:'用户组', count:count('group')},
        {key:'security', label:'安全操作', count:count('security')}
    ]
})
const filteredDailyLogs = computed(()=>{
    const kw = dailyLogKeyword.value.trim().toLowerCase()
    return dailyLogs.value.filter(x=>{
        if(dailyLogCategory.value !== 'all' && x.Category !== dailyLogCategory.value)
            return false
        if(!kw)
            return true
        return [x.UserName, String(x.UserId), x.Action, x.Target, x.Detail, x.CategoryText]
            .some(v=> (v ?? '').toLowerCase().includes(kw))
    })
})
async function loadDailyLogs(){
    if(!dailyLogDate.value)
        return
    dailyLogLoading.value = true
    const data = await api.etc.adminQuery.dailyLog(dailyLogDate.value)
    dailyLogs.value = data ?? []
    dailyLogLoading.value = false
}
function changeDailyLogDate(){
    dailyLogCategory.value = 'all'
    loadDailyLogs()
}
function goToday(){
    dailyLogDate.value = localDateStr()
    dailyLogCategory.value = 'all'
    loadDailyLogs()
}

/** 人机验证失败 */
const hvFailures = ref<HumanVerificationFailureItem[]>([])
const hvFailureLoading = ref(false)
const hvFailureCollapsed = ref(true)
const hvFailureKeyword = ref('')
const filteredHvFailures = computed(()=>{
    const kw = hvFailureKeyword.value.trim().toLowerCase()
    if(!kw)
        return hvFailures.value
    return hvFailures.value.filter(x=>
        [x.Ip, x.Location, x.Operation, x.UserState, x.Method, x.Time]
            .some(v=> (v ?? '').toLowerCase().includes(kw))
    )
})
async function loadHvFailures(){
    hvFailureLoading.value = true
    hvFailures.value = (await api.etc.adminQuery.humanVerificationFailures()) ?? []
    hvFailureLoading.value = false
}

/** 限制登录 */
const restrictionTarget = ref('');
const restrictions = ref<LoginRestrictionItem[]>([]);
const restrictionLoading = ref(false);

/** 强制下线指定用户（全部设备） */
const forceLogoutTarget = ref('');
const forceLogoutLoading = ref(false);
const highRisk = useTemplateRef<InstanceType<typeof HighRiskPassword>>('highRisk');
const identityCheckBox = useTemplateRef<InstanceType<typeof IdentityCheckBox>>('identityCheckBox');
function checkCurrentUser(){
    if(!userRes.value) return;
    identityCheckBox.value?.check(userRes.value.Id, userRes.value.Type, {
        name: userRes.value.Name,
        levelText: userRes.value.Level
    });
}
async function getAdminPwd(action:string){
    return await highRisk.value?.requestPassword(action);
}

/** 人机验证新版配置 */
const hvSetting = ref<HumanVerificationSettingData|null>(null)
const hvSettingLoading = ref(false)
const hvSaving = ref(false)
const hvPresetName = ref('')
const hvUsePresetName = ref('')
const hvPresetSearch = ref('')
const hvPresetOpen = ref(false)
const hvPresetPanelRef = ref<HTMLElement|null>(null)
const hvOverrideKind = ref<'user'|'level'>('level')
const hvOverrideTargetId = ref<number|string>('')
const hvOverrideInterval = ref<number|string>(20)
const hvOverrideTypes = ref<HumanVerificationTypeFlags>({ Slider: true, Icons: false, Char: false })

/** 站点状态页开放级别 */
const statusAccessLevel = ref(0)
const statusAccessSaving = ref(false)
const statusAccessOptions = [
    { value: 0, label: '仅管理及以上（默认）' },
    { value: 1, label: '会员及以上可见' },
    { value: 2, label: '已登录用户可见' },
    { value: 3, label: '所有人可见（含未登录）' },
]
async function loadStatusAccess(){
    const res = await api.etc.adminStatus.access()
    statusAccessLevel.value = res.level ?? 0
}
async function saveStatusAccess(){
    if(statusAccessSaving.value) return
    const pwd = await getAdminPwd('保存站点状态开放级别')
    if(!pwd) return
    statusAccessSaving.value = true
    try{
        if(await api.etc.adminStatus.saveAccess(statusAccessLevel.value, pwd))
            pop.value?.show('站点状态开放级别已保存','success')
    } finally{
        statusAccessSaving.value = false
    }
}

const hvIdentityOptions = [
    { key: 'SuperAdmin', label: '超管/站长' },
    { key: 'Admin', label: '管理' },
    { key: 'Member', label: '会员' },
    { key: 'Guest', label: '游客' },
    { key: 'Anonymous', label: '未登录' }
] as const
const hvTypeOptions = [
    { key: 'Slider', label: '滑块' },
    { key: 'Icons', label: '图形' },
    { key: 'Char', label: '字符' }
] as const
const hvOperationOptions = [
    { key: 'Login', label: '登录' },
    { key: 'Register', label: '注册' },
    { key: 'ResetPassword', label: '找回密码' },
    { key: 'SendCode', label: '发送验证码' },
    { key: 'HighRisk', label: '执行高危操作' },
    { key: 'ViewWiki', label: '查看词条' },
    { key: 'EditWiki', label: '编辑词条' },
    { key: 'ApplyJoinGroup', label: '申请加入组' },
    { key: 'ApplyPromote', label: '申请转正' }
] as const
const hvLevelOptions = [
    { value: 0, label: '游客' },
    { value: 1, label: '会员' },
    { value: 8, label: '管理' },
    { value: 9, label: '超管/站长' }
]

function defaultHvSetting(): HumanVerificationSettingData {
    return {
        Enabled: true,
        Identities: { SuperAdmin: false, Admin: false, Member: false, Guest: true, Anonymous: true },
        Types: { Slider: true, Icons: false, Char: false },
        Operations: { Login: true, Register: true, ResetPassword: true, SendCode: true, HighRisk: true, ViewWiki: false, EditWiki: false, ApplyJoinGroup: false, ApplyPromote: false },
        Presets: [],
        Overrides: [],
        Updated: '',
        UpdatedBy: 0,
        UpdatedByName: ''
    }
}

async function loadHvSetting(){
    hvSettingLoading.value = true
    try{
        const data: HumanVerificationSettingData | undefined = await api.etc.adminQuery.humanVerificationSetting()
        hvSetting.value = data ? { ...defaultHvSetting(), ...data } : defaultHvSetting()
        applyHumanVerificationEnabled(hvSetting.value.Enabled)
        const ov = hvSetting.value.Overrides?.[0]
        if(ov){
            hvOverrideKind.value = ov.TargetKind === 'user' ? 'user' : 'level'
            hvOverrideTargetId.value = ov.TargetId
            hvOverrideInterval.value = ov.IntervalMinutes
            hvOverrideTypes.value = { ...hvOverrideTypes.value, ...ov.Types }
        }
    }
    finally{
        hvSettingLoading.value = false
    }
}

function hvSnapshot(): HumanVerificationPreset | null {
    const s = hvSetting.value
    if(!s) return null
    return { Name: '', Identities: s.Identities, Types: s.Types, Operations: s.Operations }
}

async function saveHvCurrent(){
    const s = hvSetting.value
    if(!s || hvSaving.value) return
    const pwd = await getAdminPwd('保存人机验证设置')
    if(!pwd) return
    hvSaving.value = true
    try{
        if(await api.etc.adminQuery.saveHumanVerificationSetting(s, pwd))
            await loadHvSetting()
    }
    finally{
        hvSaving.value = false
    }
}

async function toggleHvGlobal(){
    if(!hvSetting.value || hvSaving.value) return
    hvSetting.value.Enabled = !hvSetting.value.Enabled
    await saveHvCurrent()
}

async function useHvDefault(){
    const pwd = await getAdminPwd('使用默认预设')
    if(!pwd) return
    hvSaving.value = true
    try{
        if(await api.etc.adminQuery.useHumanVerificationDefault(pwd))
            await loadHvSetting()
    }
    finally{
        hvSaving.value = false
    }
}

const filteredHvPresets = computed(()=>{
    const q = hvPresetSearch.value.trim().toLowerCase()
    const list = hvSetting.value?.Presets ?? []
    if(!q) return list
    return list.filter(p => p.Name.toLowerCase().includes(q))
})

function openHvPresetPanel(){
    hvPresetSearch.value = hvUsePresetName.value
    hvPresetOpen.value = true
}
function pickHvPreset(name: string){
    hvUsePresetName.value = name
    hvPresetSearch.value = name
    hvPresetOpen.value = false
}
function onPresetPanelDocDown(e: MouseEvent){
    if(hvPresetPanelRef.value && !hvPresetPanelRef.value.contains(e.target as Node))
        hvPresetOpen.value = false
}

async function saveHvPreset(){
    const snap = hvSnapshot()
    if(!snap) return
    const name = hvPresetName.value.trim()
    if(!name){ window.alert('请填写预设名称'); return }
    const pwd = await getAdminPwd('保存为预设')
    if(!pwd) return
    snap.Name = name
    hvSaving.value = true
    try{
        if(await api.etc.adminQuery.saveHumanVerificationPreset(snap, pwd)){
            hvPresetName.value = ''
            await loadHvSetting()
        }
    }
    finally{
        hvSaving.value = false
    }
}

async function useHvPreset(){
    const name = hvUsePresetName.value.trim()
    if(!name){ window.alert('请填写要使用的预设名称'); return }
    const pwd = await getAdminPwd('使用预设')
    if(!pwd) return
    hvSaving.value = true
    try{
        if(await api.etc.adminQuery.useHumanVerificationPreset(name, pwd))
            await loadHvSetting()
    }
    finally{
        hvSaving.value = false
    }
}

async function saveHvOverride(){
    const target = Number(hvOverrideTargetId.value)
    if(Number.isNaN(target) || target <= 0){ window.alert('请输入有效的目标 ID'); return }
    const interval = Number(hvOverrideInterval.value)
    if(Number.isNaN(interval) || interval < 10 || interval > 75){ window.alert('验证间隔需为 10 至 75 的整数'); return }
    const ov: HumanVerificationOverride = {
        TargetKind: hvOverrideKind.value,
        TargetId: target,
        Types: { ...hvOverrideTypes.value },
        IntervalMinutes: Math.round(interval)
    }
    const pwd = await getAdminPwd('保存单独配置')
    if(!pwd) return
    hvSaving.value = true
    try{
        if(await api.etc.adminQuery.saveHumanVerificationOverride(ov, pwd))
            await loadHvSetting()
    }
    finally{
        hvSaving.value = false
    }
}

/** 邮件服务配置 */
const emailSetting = ref<EmailSettingsData|null>(null)
const emailLoading = ref(false)
const emailSaving = ref(false)
const emailForm = ref({
    Enabled: false,
    SmtpHost: '',
    SmtpPort: 587,
    EnableSsl: true,
    UserName: '',
    Password: '',
    FromAddress: '',
    FromDisplayName: '海岏团队'
})
async function loadEmailSetting(){
    emailLoading.value = true
    try{
        const data: EmailSettingsData | undefined = await api.etc.adminQuery.emailSettings()
        if(data){
            emailSetting.value = data
            emailForm.value = {
                Enabled: data.Enabled,
                SmtpHost: data.SmtpHost,
                SmtpPort: data.SmtpPort,
                EnableSsl: data.EnableSsl,
                UserName: data.UserName,
                Password: '',
                FromAddress: data.FromAddress,
                FromDisplayName: data.FromDisplayName
            }
        }
    }
    finally{
        emailLoading.value = false
    }
}
async function saveEmailSetting(){
    const form = emailForm.value
    if(form.Enabled){
        if(!form.SmtpHost.trim() || !form.UserName.trim() || !form.FromAddress.trim()){
            pop.value?.show('启用邮件服务前，请填写 SMTP 服务器、发信账号和发件地址','warning')
            return
        }
        if(!form.Password && !emailSetting.value?.PasswordSet){
            pop.value?.show('请填写邮箱客户端授权码','warning')
            return
        }
    }
    const pwd = await getAdminPwd(form.Enabled ? '启用邮件服务' : '保存邮件服务配置')
    if(!pwd) return
    emailSaving.value = true
    try{
        const data = await api.etc.adminQuery.saveEmailSettings({
            enabled: form.Enabled,
            smtpHost: form.SmtpHost.trim(),
            smtpPort: form.SmtpPort,
            enableSsl: form.EnableSsl,
            userName: form.UserName.trim(),
            password: form.Password,
            fromAddress: form.FromAddress.trim(),
            fromDisplayName: form.FromDisplayName.trim()
        }, pwd)
        if(data){
            emailSetting.value = data
            emailForm.value.Password = ''
            await loadDailyLogs()
        }
    }
    finally{
        emailSaving.value = false
    }
}

async function reloadQuery(){
    if(userRes.value || groupRes.value || wikiRes.value || materialRes.value || fileRes.value)
        await runQuery(queryType.value, Number(queryId.value));
}
async function changeUserName(){
    if(!userRes.value) return;
    const name = userNewName.value.trim();
    if(!name){ pop.value?.show('请输入新用户名','warning'); return }
    if(name === userRes.value.RawName){ pop.value?.show('用户名没有变化','warning'); return }
    if(!window.confirm(`确定将用户 ${userRes.value.Name}（ID:${userRes.value.Id}）的用户名改为“${name}”吗？`)) return;
    const pwd = await getAdminPwd('修改用户名');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.renameUser(userRes.value.Id, name, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function changeUserPwd(){
    if(!userRes.value) return;
    if(!userNewPwd.value){ pop.value?.show('请输入新密码','warning'); return }
    if(!window.confirm(`确定重置用户 ${userRes.value.Name}（ID:${userRes.value.Id}）的密码吗？`)) return;
    const pwd = await getAdminPwd('重置用户密码');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.resetUserPwd(userRes.value.Id, userNewPwd.value, pwd))
        userNewPwd.value = '';
    adminActing.value = false;
}
async function changeUserType(){
    if(!userRes.value) return;
    if(userNewType.value === userRes.value.Type){ pop.value?.show('用户等级没有变化','warning'); return }
    const typeText = ({0:'游客',1:'会员',8:'管理',9:'超管',10:'站长'} as Record<number,string>)[userNewType.value] || String(userNewType.value)
    if(!window.confirm(`确定将用户 ${userRes.value.Name}（ID:${userRes.value.Id}）的等级改为“${typeText}”吗？`)) return;
    const pwd = await getAdminPwd('修改用户等级');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.setUserType(userRes.value.Id, userNewType.value, pwd)){
        await reloadQuery();
        checkCurrentUser();
    }
    adminActing.value = false;
}
async function toggleWikiSealed(){
    if(!wikiRes.value) return;
    const target = !wikiRes.value.Sealed;
    if(!window.confirm(`确定${target?'隐藏':'解除隐藏'}词条“${wikiRes.value.Title}（ID:${wikiRes.value.Id}）”吗？`)) return;
    const pwd = await getAdminPwd(target?'隐藏词条':'解除隐藏词条');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.setWikiSealed(wikiRes.value.Id, target, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function changeWikiTitle(){
    if(!wikiRes.value) return;
    const title = wikiNewTitle.value.trim();
    if(!title){ pop.value?.show('请输入新词条名称','warning'); return }
    if(title === wikiRes.value.Title){ pop.value?.show('词条名称没有变化','warning'); return }
    if(!window.confirm(`确定将词条“${wikiRes.value.Title}（ID:${wikiRes.value.Id}）”改名为“${title}”吗？`)) return;
    const pwd = await getAdminPwd('修改词条名称');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.renameWiki(wikiRes.value.Id, title, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function changeWikiUrl(){
    if(!wikiRes.value) return;
    const url = wikiNewUrl.value.trim();
    if(!url){ pop.value?.show('请输入新词条链接','warning'); return }
    if(url === wikiRes.value.UrlPathName){ pop.value?.show('词条链接没有变化','warning'); return }
    if(!window.confirm(`确定将词条“${wikiRes.value.Title}（ID:${wikiRes.value.Id}）”的链接由“${wikiRes.value.UrlPathName}”改为“${url}”吗？`)) return;
    const pwd = await getAdminPwd('修改词条链接');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.setWikiUrlPath(wikiRes.value.Id, url, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function sendWikiReminder(){
    if(!wikiRes.value) return;
    const content = wikiRemindContent.value.trim();
    if(!content){ pop.value?.show('请输入提醒内容','warning'); return }
    if(!window.confirm(`确定向词条“${wikiRes.value.Title}（ID:${wikiRes.value.Id}）”的拥有者发送提醒吗？`)) return;
    if(await api.etc.adminQuery.remindWiki(wikiRes.value.Id, content))
        wikiRemindContent.value = '';
}
async function toggleMaterialHidden(){
    if(!materialRes.value) return;
    const target = !materialRes.value.Hidden;
    if(!window.confirm(`确定${target?'隐藏':'取消隐藏'}素材“${materialRes.value.Name}（ID:${materialRes.value.Id}）”吗？`)) return;
    const pwd = await getAdminPwd(target?'隐藏素材':'取消隐藏素材');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.setMaterialHidden(materialRes.value.Id, target, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function removeMaterial(){
    if(!materialRes.value) return;
    if(!window.confirm(`确定永久删除素材“${materialRes.value.Name}（ID:${materialRes.value.Id}）”吗？\n存储文件也会被删除，此操作不可恢复。`)) return;
    const pwd = await getAdminPwd('删除素材');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.deleteMaterial(materialRes.value.Id, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function toggleFileHidden(){
    if(!fileRes.value) return;
    const target = !fileRes.value.Hidden;
    if(!window.confirm(`确定${target?'隐藏':'取消隐藏'}文件“${fileRes.value.Name}（ID:${fileRes.value.Id}）”吗？`)) return;
    const pwd = await getAdminPwd(target?'隐藏文件':'取消隐藏文件');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.setFileHidden(fileRes.value.Id, target, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function removeFile(){
    if(!fileRes.value) return;
    if(!window.confirm(`确定永久删除文件“${fileRes.value.Name}（ID:${fileRes.value.Id}）”吗？\n存储文件也会被删除，此操作不可恢复。`)) return;
    const pwd = await getAdminPwd('删除文件');
    if(!pwd) return;
    adminActing.value = true;
    if(await api.etc.adminQuery.deleteFile(fileRes.value.Id, pwd))
        await reloadQuery();
    adminActing.value = false;
}
async function loadRestrictions(){
    restrictions.value = (await api.etc.security.listLoginRestrictions()) ?? [];
}
async function restrictLogin(){
    const target = restrictionTarget.value.trim();
    if(!target){
        pop.value?.show('请输入目标用户ID或用户名','warning');
        return;
    }
    if(!window.confirm(`确定限制用户“${target}”登录吗？限制后该用户会立即退出且无法登录。`))
        return;
    const verifyPwd = await highRisk.value?.requestPassword('限制用户登录');
    if(!verifyPwd) return;
    restrictionLoading.value = true;
    const res = await api.etc.security.restrictLogin(target, verifyPwd);
    restrictionLoading.value = false;
    if(res){
        restrictionTarget.value = '';
        await loadRestrictions();
        pop.value?.show(`已限制 ${res.Name}（ID:${res.Id}）登录`,'success');
    }
}
async function unrestrictLogin(item:LoginRestrictionItem){
    if(!window.confirm(`确定取消对 ${item.UserName}（ID:${item.UserId}）的限制登录吗？`))
        return;
    const verifyPwd = await highRisk.value?.requestPassword('取消限制登录');
    if(!verifyPwd) return;
    restrictionLoading.value = true;
    const res = await api.etc.security.unrestrictLogin(String(item.UserId), verifyPwd);
    restrictionLoading.value = false;
    if(res){
        await loadRestrictions();
        pop.value?.show(`已取消 ${res.Name}（ID:${res.Id}）的限制登录`,'success');
    }
}

async function forceLogoutUser(){
    const target = forceLogoutTarget.value.trim();
    if(!target){
        pop.value?.show('请输入目标用户ID或用户名','warning');
        return;
    }
    if(!window.confirm(`确定退出用户“${target}”在所有设备上的登录吗？该用户会被要求重新登录。`))
        return;
    const verifyPwd = await highRisk.value?.requestPassword('强制下线用户');
    if(!verifyPwd) return;
    forceLogoutLoading.value = true;
    const res = await api.etc.security.forceLogout(target, verifyPwd);
    forceLogoutLoading.value = false;
    if(res){
        forceLogoutTarget.value = '';
        pop.value?.show(`已退出 ${res.Name}（ID:${res.Id}）的全部设备`,'success');
    }
}

/** 全部退出登录（仅超管） */
const httpClient = injectHttp();
const identityProvider = injectIdentityInfoProvider();
const loggingOutAll = ref(false);
async function logoutAllUsers(){
    if(!window.confirm('此操作会让所有已登录用户立即退出登录（包括你本人），确定继续？'))
        return;
    const verify = await highRisk.value?.requestPassword('全部退出登录');
    if(!verify) return;
    loggingOutAll.value = true;
    const ok = await api.etc.security.logoutAll(verify);
    loggingOutAll.value = false;
    if(ok){
        httpClient.clearToken();
        identityProvider.clearCache();
        jumpToLogin(false);
    }
}

/** 查看问题 */
const issues = ref<IssueItem[]>([]);
const issueCategory = ref<string>('all');
const issueKeyword = ref<string>('');
const issueLoading = ref(false)
const issueCollapsed = ref(true);
const issueTabs = computed(()=>[
    { key:'all', label:'全部', count: issues.value.length },
    { key:'hiddenWiki', label:'被隐藏的词条', count: issues.value.filter(x=>x.Category==='hiddenWiki').length },
    { key:'violationWiki', label:'有问题的词条', count: issues.value.filter(x=>x.Category==='violationWiki').length },
    { key:'reportedWiki', label:'被举报的词条', count: issues.value.filter(x=>x.Category==='reportedWiki').length },
    { key:'reportedComment', label:'被举报的评论', count: issues.value.filter(x=>x.Category==='reportedComment').length },
    { key:'hiddenComment', label:'被隐藏的评论', count: issues.value.filter(x=>x.Category==='hiddenComment').length },
]);
const filteredIssues = computed(()=>{
    const kw = issueKeyword.value.trim().toLowerCase();
    return issues.value.filter(x=>{
        if(issueCategory.value !== 'all' && x.Category !== issueCategory.value)
            return false;
        if(!kw) return true;
        return String(x.Id).includes(kw)
            || String(x.WikiId).includes(kw)
            || (x.Title || '').toLowerCase().includes(kw)
            || (x.Content || '').toLowerCase().includes(kw)
            || (x.Detail || '').toLowerCase().includes(kw)
            || (x.User || '').toLowerCase().includes(kw);
    });
});
async function loadIssues(){
    issueLoading.value = true;
    issues.value = (await api.etc.issue.list()) ?? [];
    issueLoading.value = false;
}
async function unsealWiki(item:IssueItem){
    if(await api.wiki.wikiItem.setSealed(item.WikiId, false))
        await loadIssues();
}
async function sealWiki(item:IssueItem){
    if(await api.wiki.wikiItem.setSealed(item.WikiId, true))
        await loadIssues();
}
async function hideComment(item:IssueItem){
    if(await api.messages.comment.setHidden(item.Id, true))
        await loadIssues();
}
async function unhideComment(item:IssueItem){
    if(await api.messages.comment.setHidden(item.Id, false))
        await loadIssues();
}
async function handleReport(item:IssueItem){
    if(await api.etc.issue.handleReport(item.RecordId))
        await loadIssues();
}
async function handleViolation(item:IssueItem, accept:boolean){
    if(await api.etc.issue.handleViolation(item.RecordId, accept))
        await loadIssues();
}

/** 聊天举报审核 */
const chatReports = ref<ChatReportItem[]>([]);
const chatReportsLoading = ref(false);
const chatReportFilter = ref<'all' | 'pending' | 'valid' | 'invalid'>('all');
const chatReportCollapsed = ref(true);
const directMuteTarget = ref('');
const directMuteDuration = ref('60');
const muteCustomDay = ref(0);
const muteCustomHour = ref(0);
const muteCustomMinute = ref(0);
const customMuteMinutes = computed(()=>
    (Number(muteCustomDay.value) || 0) * 1440
    + (Number(muteCustomHour.value) || 0) * 60
    + (Number(muteCustomMinute.value) || 0));
const directMuteMinutes = computed(()=>
    directMuteDuration.value === 'custom'
        ? customMuteMinutes.value
        : Number(directMuteDuration.value));
function clampMutePart(kind: 'day' | 'hour' | 'minute'){
    const target = kind === 'day' ? muteCustomDay : kind === 'hour' ? muteCustomHour : muteCustomMinute;
    const limit = kind === 'day' ? 30 : kind === 'hour' ? 23 : 59;
    let value = Math.floor(Number(target.value) || 0);
    if (value < 0) value = 0;
    if (value > limit) value = limit;
    target.value = value;
}
const directMuteReason = ref('');
const directMuteLoading = ref(false);
const filteredChatReports = computed(()=>{
    if(chatReportFilter.value === 'all')
        return chatReports.value;
    if(chatReportFilter.value === 'pending')
        return chatReports.value.filter(x=>x.Status === ChatReportStatus.Pending);
    if(chatReportFilter.value === 'valid')
        return chatReports.value.filter(x=>x.Status === ChatReportStatus.Valid || x.Status === ChatReportStatus.Duplicate);
    return chatReports.value.filter(x=>x.Status === ChatReportStatus.Invalid);
});
const chatReportTabs = computed(()=>[
    { key:'all', label:'全部', count: chatReports.value.length },
    { key:'pending', label:'待核实', count: chatReports.value.filter(x=>x.Status === ChatReportStatus.Pending).length },
    { key:'valid', label:'已核实', count: chatReports.value.filter(x=>x.Status === ChatReportStatus.Valid || x.Status === ChatReportStatus.Duplicate).length },
    { key:'invalid', label:'已驳回', count: chatReports.value.filter(x=>x.Status === ChatReportStatus.Invalid).length },
]);
function selectChatReportFilter(key:string){
    chatReportFilter.value = key as 'all' | 'pending' | 'valid' | 'invalid';
}
function chatReportStatusText(status:number){
    if(status === ChatReportStatus.Pending)
        return '待核实';
    if(status === ChatReportStatus.Valid)
        return '已核实并处罚';
    if(status === ChatReportStatus.Duplicate)
        return '重复举报，未重复处罚';
    return '已驳回';
}
function nextPunishmentText(count:number){
    const next = count + 1;
    if(next === 1) return '禁言 5 分钟';
    if(next === 2) return '禁言 1 小时';
    if(next === 3) return '禁言 1 天';
    return '转为游客';
}
async function loadChatReports(){
    if(!isSuperAdmin.value)
        return;
    chatReportsLoading.value = true;
    const res = await api.messages.chatModeration.reports();
    chatReportsLoading.value = false;
    chatReports.value = res?.Items ?? [];
}
async function handleChatReport(item:ChatReportItem, valid:boolean){
    if(item.Status !== ChatReportStatus.Pending)
        return;
    const action = valid
        ? `核实属实，对 ${item.TargetName}（ID:${item.TargetUserId}）执行：${nextPunishmentText(item.TargetViolationCount)}`
        : `驳回 ${item.ReporterName} 对 ${item.TargetName} 的举报`;
    if(!window.confirm(`确定${action}？`))
        return;
    const res = await api.messages.chatModeration.handle(item.Id, valid);
    if(res){
        pop.value?.show(res.Message, 'success');
        await loadChatReports();
    }
}

function muteDurationText(minutes:number){
    if(minutes < 60)
        return `${minutes} 分钟`;
    const days = Math.floor(minutes / 1440);
    const hours = Math.floor((minutes % 1440) / 60);
    const mins = minutes % 60;
    const parts: string[] = [];
    if(days > 0)
        parts.push(`${days} 天`);
    if(hours > 0)
        parts.push(`${hours} 小时`);
    if(mins > 0)
        parts.push(`${mins} 分钟`);
    return parts.join(' ');
}
function fillDirectMute(item:ChatReportItem){
    directMuteTarget.value = String(item.TargetUserId);
    if(!directMuteReason.value.trim())
        directMuteReason.value = `聊天举报#${item.Id}`;
    document.getElementById('directMuteBox')?.scrollIntoView({ behavior:'smooth', block:'center' });
    pop.value?.show(`已填入 ${item.TargetName}（ID:${item.TargetUserId}），请选择时长后执行`, 'warning');
}
async function directMute(){
    const target = directMuteTarget.value.trim();
    if(!target){
        pop.value?.show('请输入目标用户ID或用户名','warning');
        return;
    }
    if(directMuteDuration.value === 'custom' && directMuteMinutes.value < 1){
        pop.value?.show('请填写自定义禁言时长，至少 1 分钟','warning');
        return;
    }
    if(directMuteMinutes.value < 1 || directMuteMinutes.value > 43200){
        pop.value?.show('禁言时长需在 1 分钟到 30 天之间','warning');
        return;
    }
    if(!window.confirm(`确定对“${target}”执行禁言 ${muteDurationText(directMuteMinutes.value)}？\n禁言将同时作用于私聊和组内群发。`))
        return;
    directMuteLoading.value = true;
    const res = await api.messages.chatModeration.directMute(
        target, directMuteMinutes.value, directMuteReason.value.trim());
    directMuteLoading.value = false;
    if(res){
        directMuteTarget.value = '';
        directMuteReason.value = '';
        pop.value?.show(`已对 ${res.Name}（ID:${res.UserId}）禁言至 ${res.MuteUntil}`,'success');
        await loadChatReports();
    }
}

async function directUnmute(){
    const target = directMuteTarget.value.trim();
    if(!target){
        pop.value?.show('请输入目标用户ID或用户名','warning');
        return;
    }
    if(!window.confirm(`确定解除“${target}”的禁言？解除后对方可恢复私聊与组内群发发言。`))
        return;
    directMuteLoading.value = true;
    const res = await api.messages.chatModeration.unmute(target);
    directMuteLoading.value = false;
    if(res){
        directMuteTarget.value = '';
        pop.value?.show(`已解除 ${res.Name}（ID:${res.UserId}）的禁言`,'success');
        await loadChatReports();
    }
}

onMounted(()=>{
    setTitleTo('管理员操作');
    document.addEventListener('mousedown', onPresetPanelDocDown)
})
watch(isAdmin, (v)=>{
    if(v){
        loadSavedAnnouncement();
        loadInviteCodes();
        loadIssues();
        loadRestrictions();
        loadDailyLogs();
        loadHvFailures();
        loadHvSetting();
        loadEmailSetting();
        loadStatusAccess();
        loadChatReports();
    }
}, {immediate:true})
onUnmounted(()=>{
    recoverTitle()
    document.removeEventListener('mousedown', onPresetPanelDocDown)
})
</script>

<template>
    <div class="adminPanel">
        <div class="adminHead">
            <h1>管理员操作</h1>
            <button v-if="isAdmin" class="statusEntryBtn" @click="jumpToStatus">站点状态</button>
            <button v-if="isAdmin" class="statusEntryBtn" @click="jumpToLocalConsole">本地控制台</button>
        </div>
        <div v-if="!isLoggedIn" class="guard">
            <div>请先登录管理员账号</div>
            <button @click="jumpToLogin()">前往登录</button>
        </div>
        <div v-else-if="!isAdmin" class="guard">
            <div>该页面仅站长/超管/管理可访问</div>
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
                <h2>设置邀请码</h2>
                <p class="hint">使用有效邀请码注册的用户将自动转为会员。此提示仅在管理端显示。</p>
                <div class="formRow">
                    <label>邀请码</label>
                    <input v-model="newInviteCode" maxlength="32" placeholder="4~32位字母、数字、下划线或短横线"/>
                </div>
                <div class="formRow">
                    <label>有效期</label>
                    <div class="inviteExpireRow">
                        <label class="permanentCheck">
                            <input type="checkbox" v-model="invitePermanent"/>
                            永久有效
                        </label>
                        <input v-if="!invitePermanent" type="date" v-model="inviteExpireDate" :min="todayDate"/>
                    </div>
                </div>
                <div class="btns">
                    <button class="saveBtn" :disabled="inviteAdding" @click="addInviteCode">
                        {{ inviteAdding ? '保存中…' : (editingInviteId === null ? '添加邀请码' : '保存修改') }}
                    </button>
                    <button v-if="editingInviteId !== null" class="clearBtn" :disabled="inviteAdding" @click="resetInviteForm">取消修改</button>
                </div>
                <table v-if="inviteCodes.length" class="inviteTable">
                    <thead><tr><th>邀请码</th><th>有效期</th><th>状态</th><th>创建时间</th><th>操作</th></tr></thead>
                    <tbody>
                        <tr v-for="item in inviteCodes" :key="item.Id" :class="{inviteEditing: editingInviteId===item.Id}">
                            <td class="inviteCodeText">{{ item.Code }}</td>
                            <td>{{ inviteExpireText(item) }}</td>
                            <td :class="item.Active ? 'inviteActive' : 'inviteExpired'">{{ item.Active ? '有效' : '已过期' }}</td>
                            <td>{{ item.Created }}</td>
                            <td class="inviteActions">
                                <button class="minor" @click="editInviteCode(item)">更改</button>
                                <button class="minor" @click="deleteInviteCode(item)">删除</button>
                            </td>
                        </tr>
                    </tbody>
                </table>
                <p v-else class="hint">{{ inviteLoading ? '加载中…' : '尚未设置邀请码' }}</p>
            </div>

            <div class="card">
                <h2>ID 查询详情</h2>
                <div class="queryType">
                    <label><input type="radio" value="user" v-model="queryType" @change="onQueryTypeChange"/> 用户</label>
                    <label><input type="radio" value="group" v-model="queryType" @change="onQueryTypeChange"/> 用户组</label>
                    <label><input type="radio" value="wiki" v-model="queryType" @change="onQueryTypeChange"/> 词条</label>
                    <label><input type="radio" value="material" v-model="queryType" @change="onQueryTypeChange"/> 素材</label>
                    <label><input type="radio" value="file" v-model="queryType" @change="onQueryTypeChange"/> 文件</label>
                </div>
                <div class="queryRow">
                    <input v-model="queryId" type="number" min="1" placeholder="输入 ID" @keyup.enter="doQuery"/>
                    <button :disabled="querying" @click="doQuery">{{ querying ? '查询中…' : '查询' }}</button>
                </div>

                <template v-if="resultHost==='id'">
                <table v-if="userRes" class="resultTable"><tbody>
                    <tr><td>用户名称</td><td>{{ userRes.Name }}</td></tr>
                    <tr><td>用户 ID</td><td>{{ userRes.Id }}</td></tr>
                    <tr><td>等级</td><td>{{ userRes.Level }}</td></tr>
                    <tr><td>邮箱</td><td>{{ userRes.Email || '未绑定' }}</td></tr>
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

                <table v-else-if="materialRes" class="resultTable"><tbody>
                    <tr><td>素材名称</td><td>{{ materialRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>素材 ID</td><td>{{ materialRes.Id }}</td></tr>
                    <tr><td>描述</td><td>{{ materialRes.Desc || '—' }}</td></tr>
                    <tr><td>预览</td><td>
                        <img v-if="materialRes.Src" class="materialPreview" :src="materialRes.Src"/>
                        <span v-else>—</span>
                    </td></tr>
                    <tr><td>创建人</td><td>{{ materialRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ materialRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ materialRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ materialRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ materialRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="materialRes.Src" @click="openMaterialFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <table v-else-if="fileRes" class="resultTable"><tbody>
                    <tr><td>文件名称</td><td>{{ fileRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>文件 ID</td><td>{{ fileRes.Id }}</td></tr>
                    <tr><td>创建人</td><td>{{ fileRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ fileRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ fileRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ fileRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ fileRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="fileRes.Src" @click="openFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <div v-if="userRes" class="adminOpsPanel">
                    <h3>用户管理操作</h3>
                    <div v-if="userRes.Deleted" class="issueEmpty">该账号已注销，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改用户名</span>
                            <input v-model="userNewName" placeholder="新用户名"/>
                            <button :disabled="adminActing" @click="changeUserName">保存用户名</button>
                        </div>
                        <div class="adminOpsRow" v-if="userRes.Type < UserType.SuperAdmin">
                            <span class="adminOpsLabel">更改密码</span>
                            <input type="password" v-model="userNewPwd" placeholder="新密码：字母开头，6~18位"/>
                            <button :disabled="adminActing" @click="changeUserPwd">重置密码</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改密码</span>
                            <span class="adminOpsStatus">超管和站长的密码不能由他人重置</span>
                        </div>
                        <div class="adminOpsRow" v-if="canEditUserType">
                            <span class="adminOpsLabel">更改等级</span>
                            <select v-model.number="userNewType">
                                <option value="0">游客</option>
                                <option value="1">会员</option>
                                <option value="8">管理</option>
                                <option value="9">超管</option>
                            </select>
                            <button :disabled="adminActing" @click="changeUserType">保存等级</button>
                            <button class="minorBtn" :disabled="adminActing" @click="checkCurrentUser">检验等级</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改等级</span>
                            <span class="adminOpsStatus">{{ editingOwnStationMasterType ? '站长不能更改自己的等级' : '站长等级固定为 admin，不能调整' }}</span>
                        </div>
                    </template>
                </div>

                <div v-if="wikiRes" class="adminOpsPanel">
                    <h3>词条管理操作</h3>
                    <div v-if="wikiRes.Deleted" class="issueEmpty">该词条已删除，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">隐藏状态</span>
                            <span class="adminOpsStatus">当前：{{ wikiRes.Status }}</span>
                            <button class="dangerBtn" :disabled="adminActing" @click="toggleWikiSealed">{{ wikiRes.Sealed ? '解除隐藏词条' : '隐藏词条' }}</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">提醒词条</span>
                            <input v-model="wikiRemindContent" placeholder="提醒内容（发送给词条拥有者）"/>
                            <button :disabled="adminActing" @click="sendWikiReminder">提醒词条</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条名</span>
                            <input v-model="wikiNewTitle" placeholder="新词条名称"/>
                            <button :disabled="adminActing" @click="changeWikiTitle">保存词条名</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条链接</span>
                            <input v-model="wikiNewUrl" placeholder="新链接路径"/>
                            <button :disabled="adminActing" @click="changeWikiUrl">保存链接</button>
                        </div>
                    </template>
                </div>

                <div v-if="materialRes" class="adminOpsPanel">
                    <h3>素材管理操作</h3>
                    <div v-if="materialRes.Deleted" class="issueEmpty">该素材已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ materialRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleMaterialHidden">{{ materialRes.Hidden ? '取消隐藏素材' : '隐藏素材' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeMaterial">删除素材</button>
                    </div>
                </div>

                <div v-if="fileRes" class="adminOpsPanel">
                    <h3>文件管理操作</h3>
                    <div v-if="fileRes.Deleted" class="issueEmpty">该文件已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ fileRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleFileHidden">{{ fileRes.Hidden ? '取消隐藏文件' : '隐藏文件' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeFile">删除文件</button>
                    </div>
                </div>
                </template>
            </div>

            <div class="card">
                <h2>链接查询详情</h2>
                <p class="hint">粘贴站内链接即可查询，对象类型会自动识别，查询结果与“ID 查询详情”完全一致。支持词条、用户、用户组、素材、文件的链接。</p>
                <div class="queryRow queryLinkRow">
                    <input v-model="queryLink" type="text" placeholder="粘贴站内链接，如 http://hwr.whjmctshb.com/#/w/词条路径" @keyup.enter="doLinkQuery"/>
                    <button :disabled="querying" @click="doLinkQuery">{{ querying ? '查询中…' : '查询' }}</button>
                </div>
                <p v-if="linkTarget && resultHost==='link'" class="hint">已识别为：{{ linkTargetText }}</p>

                <template v-if="resultHost==='link'">
                <table v-if="userRes" class="resultTable"><tbody>
                    <tr><td>用户名称</td><td>{{ userRes.Name }}</td></tr>
                    <tr><td>用户 ID</td><td>{{ userRes.Id }}</td></tr>
                    <tr><td>等级</td><td>{{ userRes.Level }}</td></tr>
                    <tr><td>邮箱</td><td>{{ userRes.Email || '未绑定' }}</td></tr>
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

                <table v-else-if="materialRes" class="resultTable"><tbody>
                    <tr><td>素材名称</td><td>{{ materialRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>素材 ID</td><td>{{ materialRes.Id }}</td></tr>
                    <tr><td>描述</td><td>{{ materialRes.Desc || '—' }}</td></tr>
                    <tr><td>预览</td><td>
                        <img v-if="materialRes.Src" class="materialPreview" :src="materialRes.Src"/>
                        <span v-else>—</span>
                    </td></tr>
                    <tr><td>创建人</td><td>{{ materialRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ materialRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ materialRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ materialRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ materialRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="materialRes.Src" @click="openMaterialFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <table v-else-if="fileRes" class="resultTable"><tbody>
                    <tr><td>文件名称</td><td>{{ fileRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>文件 ID</td><td>{{ fileRes.Id }}</td></tr>
                    <tr><td>创建人</td><td>{{ fileRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ fileRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ fileRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ fileRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ fileRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="fileRes.Src" @click="openFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <div v-if="userRes" class="adminOpsPanel">
                    <h3>用户管理操作</h3>
                    <div v-if="userRes.Deleted" class="issueEmpty">该账号已注销，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改用户名</span>
                            <input v-model="userNewName" placeholder="新用户名"/>
                            <button :disabled="adminActing" @click="changeUserName">保存用户名</button>
                        </div>
                        <div class="adminOpsRow" v-if="userRes.Type < UserType.SuperAdmin">
                            <span class="adminOpsLabel">更改密码</span>
                            <input type="password" v-model="userNewPwd" placeholder="新密码：字母开头，6~18位"/>
                            <button :disabled="adminActing" @click="changeUserPwd">重置密码</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改密码</span>
                            <span class="adminOpsStatus">超管和站长的密码不能由他人重置</span>
                        </div>
                        <div class="adminOpsRow" v-if="canEditUserType">
                            <span class="adminOpsLabel">更改等级</span>
                            <select v-model.number="userNewType">
                                <option value="0">游客</option>
                                <option value="1">会员</option>
                                <option value="8">管理</option>
                                <option value="9">超管</option>
                            </select>
                            <button :disabled="adminActing" @click="changeUserType">保存等级</button>
                            <button class="minorBtn" :disabled="adminActing" @click="checkCurrentUser">检验等级</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改等级</span>
                            <span class="adminOpsStatus">{{ editingOwnStationMasterType ? '站长不能更改自己的等级' : '站长等级固定为 admin，不能调整' }}</span>
                        </div>
                    </template>
                </div>

                <div v-if="wikiRes" class="adminOpsPanel">
                    <h3>词条管理操作</h3>
                    <div v-if="wikiRes.Deleted" class="issueEmpty">该词条已删除，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">隐藏状态</span>
                            <span class="adminOpsStatus">当前：{{ wikiRes.Status }}</span>
                            <button class="dangerBtn" :disabled="adminActing" @click="toggleWikiSealed">{{ wikiRes.Sealed ? '解除隐藏词条' : '隐藏词条' }}</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">提醒词条</span>
                            <input v-model="wikiRemindContent" placeholder="提醒内容（发送给词条拥有者）"/>
                            <button :disabled="adminActing" @click="sendWikiReminder">提醒词条</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条名</span>
                            <input v-model="wikiNewTitle" placeholder="新词条名称"/>
                            <button :disabled="adminActing" @click="changeWikiTitle">保存词条名</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条链接</span>
                            <input v-model="wikiNewUrl" placeholder="新链接路径"/>
                            <button :disabled="adminActing" @click="changeWikiUrl">保存链接</button>
                        </div>
                    </template>
                </div>

                <div v-if="materialRes" class="adminOpsPanel">
                    <h3>素材管理操作</h3>
                    <div v-if="materialRes.Deleted" class="issueEmpty">该素材已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ materialRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleMaterialHidden">{{ materialRes.Hidden ? '取消隐藏素材' : '隐藏素材' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeMaterial">删除素材</button>
                    </div>
                </div>

                <div v-if="fileRes" class="adminOpsPanel">
                    <h3>文件管理操作</h3>
                    <div v-if="fileRes.Deleted" class="issueEmpty">该文件已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ fileRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleFileHidden">{{ fileRes.Hidden ? '取消隐藏文件' : '隐藏文件' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeFile">删除文件</button>
                    </div>
                </div>
                </template>
            </div>

            <div class="card">
                <h2>名称搜索</h2>
                <p class="hint">按名称模糊搜索用户、用户组、词条、素材、文件，点击候选项即可查看与“ID 查询详情”完全一致的详情。</p>
                <div class="queryRow queryLinkRow">
                    <input v-model="searchKeyword" type="text" placeholder="输入名称关键字，支持部分匹配" @keyup.enter="doSearchByName"/>
                    <button :disabled="searching" @click="doSearchByName">{{ searching ? '搜索中…' : '搜索' }}</button>
                </div>
                <div v-if="searchItems.length" class="nameSearchList">
                    <button v-for="item in searchItems" :key="item.Kind + '-' + item.Id" class="nameSearchItem"
                        :class="{ picked: searchPicked && searchPicked.Kind === item.Kind && searchPicked.Id === item.Id }"
                        @click="pickSearchItem(item)">
                        <span class="nameSearchKind">{{ kindText(item.Kind) }}</span>
                        <span class="nameSearchName">{{ item.Name }}</span>
                        <span v-if="item.Extra" class="nameSearchExtra">{{ item.Extra }}</span>
                        <span class="nameSearchId">ID: {{ item.Id }}</span>
                    </button>
                </div>
                <p v-else-if="searchDone" class="hint">没有匹配的对象</p>

                <template v-if="resultHost==='name'">
                <table v-if="userRes" class="resultTable"><tbody>
                    <tr><td>用户名称</td><td>{{ userRes.Name }}</td></tr>
                    <tr><td>用户 ID</td><td>{{ userRes.Id }}</td></tr>
                    <tr><td>等级</td><td>{{ userRes.Level }}</td></tr>
                    <tr><td>邮箱</td><td>{{ userRes.Email || '未绑定' }}</td></tr>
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

                <table v-else-if="materialRes" class="resultTable"><tbody>
                    <tr><td>素材名称</td><td>{{ materialRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>素材 ID</td><td>{{ materialRes.Id }}</td></tr>
                    <tr><td>描述</td><td>{{ materialRes.Desc || '—' }}</td></tr>
                    <tr><td>预览</td><td>
                        <img v-if="materialRes.Src" class="materialPreview" :src="materialRes.Src"/>
                        <span v-else>—</span>
                    </td></tr>
                    <tr><td>创建人</td><td>{{ materialRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ materialRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ materialRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ materialRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ materialRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="materialRes.Src" @click="openMaterialFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <table v-else-if="fileRes" class="resultTable"><tbody>
                    <tr><td>文件名称</td><td>{{ fileRes.Name || '（无名称）' }}</td></tr>
                    <tr><td>文件 ID</td><td>{{ fileRes.Id }}</td></tr>
                    <tr><td>创建人</td><td>{{ fileRes.Creator }}</td></tr>
                    <tr><td>创建时间</td><td>{{ fileRes.Created }}</td></tr>
                    <tr><td>最后更新</td><td>{{ fileRes.Updated }}</td></tr>
                    <tr><td>存储路径</td><td>{{ fileRes.StorePathName || '—' }}</td></tr>
                    <tr><td>状况</td><td>{{ fileRes.Status }}</td></tr>
                    <tr><td>操作</td><td><button v-if="fileRes.Src" @click="openFile">查看素材文件</button><span v-else>—</span></td></tr>
                </tbody></table>

                <div v-if="userRes" class="adminOpsPanel">
                    <h3>用户管理操作</h3>
                    <div v-if="userRes.Deleted" class="issueEmpty">该账号已注销，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改用户名</span>
                            <input v-model="userNewName" placeholder="新用户名"/>
                            <button :disabled="adminActing" @click="changeUserName">保存用户名</button>
                        </div>
                        <div class="adminOpsRow" v-if="userRes.Type < UserType.SuperAdmin">
                            <span class="adminOpsLabel">更改密码</span>
                            <input type="password" v-model="userNewPwd" placeholder="新密码：字母开头，6~18位"/>
                            <button :disabled="adminActing" @click="changeUserPwd">重置密码</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改密码</span>
                            <span class="adminOpsStatus">超管和站长的密码不能由他人重置</span>
                        </div>
                        <div class="adminOpsRow" v-if="canEditUserType">
                            <span class="adminOpsLabel">更改等级</span>
                            <select v-model.number="userNewType">
                                <option value="0">游客</option>
                                <option value="1">会员</option>
                                <option value="8">管理</option>
                                <option value="9">超管</option>
                            </select>
                            <button :disabled="adminActing" @click="changeUserType">保存等级</button>
                            <button class="minorBtn" :disabled="adminActing" @click="checkCurrentUser">检验等级</button>
                        </div>
                        <div class="adminOpsRow" v-else>
                            <span class="adminOpsLabel">更改等级</span>
                            <span class="adminOpsStatus">{{ editingOwnStationMasterType ? '站长不能更改自己的等级' : '站长等级固定为 admin，不能调整' }}</span>
                        </div>
                    </template>
                </div>

                <div v-if="wikiRes" class="adminOpsPanel">
                    <h3>词条管理操作</h3>
                    <div v-if="wikiRes.Deleted" class="issueEmpty">该词条已删除，不能执行管理操作</div>
                    <template v-else>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">隐藏状态</span>
                            <span class="adminOpsStatus">当前：{{ wikiRes.Status }}</span>
                            <button class="dangerBtn" :disabled="adminActing" @click="toggleWikiSealed">{{ wikiRes.Sealed ? '解除隐藏词条' : '隐藏词条' }}</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">提醒词条</span>
                            <input v-model="wikiRemindContent" placeholder="提醒内容（发送给词条拥有者）"/>
                            <button :disabled="adminActing" @click="sendWikiReminder">提醒词条</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条名</span>
                            <input v-model="wikiNewTitle" placeholder="新词条名称"/>
                            <button :disabled="adminActing" @click="changeWikiTitle">保存词条名</button>
                        </div>
                        <div class="adminOpsRow">
                            <span class="adminOpsLabel">更改词条链接</span>
                            <input v-model="wikiNewUrl" placeholder="新链接路径"/>
                            <button :disabled="adminActing" @click="changeWikiUrl">保存链接</button>
                        </div>
                    </template>
                </div>

                <div v-if="materialRes" class="adminOpsPanel">
                    <h3>素材管理操作</h3>
                    <div v-if="materialRes.Deleted" class="issueEmpty">该素材已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ materialRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleMaterialHidden">{{ materialRes.Hidden ? '取消隐藏素材' : '隐藏素材' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeMaterial">删除素材</button>
                    </div>
                </div>

                <div v-if="fileRes" class="adminOpsPanel">
                    <h3>文件管理操作</h3>
                    <div v-if="fileRes.Deleted" class="issueEmpty">该文件已删除，不能执行管理操作</div>
                    <div v-else class="adminOpsRow">
                        <span class="adminOpsLabel">隐藏状态</span>
                        <span class="adminOpsStatus">当前：{{ fileRes.Status }}</span>
                        <button :disabled="adminActing" @click="toggleFileHidden">{{ fileRes.Hidden ? '取消隐藏文件' : '隐藏文件' }}</button>
                        <button class="dangerBtn" :disabled="adminActing" @click="removeFile">删除文件</button>
                    </div>
                </div>
                </template>
            </div>

            <div v-if="isStationMaster" class="card chatLogCard">
                <div class="cardHeader">
                    <h2>聊天记录查看</h2>
                    <span class="issueTag">仅站长 · 只读</span>
                </div>
                <p class="hint">仅站长可查看全部私聊和用户组群聊记录。聊天记录完整保留，管理端也不提供发送、修改或删除功能；日期不填表示查看全部聊天记录。</p>
                <div class="queryType">
                    <label><input type="radio" value="private" v-model="chatLogMode" @change="resetChatLog"/> 私聊记录</label>
                    <label><input type="radio" value="group" v-model="chatLogMode" @change="resetChatLog"/> 群聊记录</label>
                </div>
                <div v-if="chatLogMode === 'private'" class="chatLogUserRow">
                    <input v-model="chatUser1" placeholder="用户1：用户ID或用户名"/>
                    <span>与</span>
                    <input v-model="chatUser2" placeholder="用户2：用户ID或用户名"/>
                </div>
                <div v-else class="chatLogUserRow">
                    <input v-model="chatGroup" placeholder="用户组ID或用户组名"/>
                </div>
                <div class="chatLogToolbar">
                    <label>日期</label>
                    <input type="date" v-model="chatLogDate" @change="resetChatLog"/>
                    <button class="minor" @click="clearChatLogDate">全部日期</button>
                    <button class="saveBtn" :disabled="chatLogLoading" @click="queryChatLog(false)">{{ chatLogLoading ? '查询中…' : '查询记录' }}</button>
                </div>
                <div v-if="chatLogLoaded" class="chatLogResult">
                    <div v-if="chatLog" class="chatLogTitle">
                        <strong>{{ chatLog.Title }}</strong>
                        <span>共 {{ chatLog.TotalCount }} 条，已显示 {{ chatLog.Items.length }} 条</span>
                    </div>
                    <div v-if="chatLog && chatLog.Items.length" class="chatLogTableWrap">
                        <table class="issueTable chatLogTable">
                            <thead><tr>
                                <th>时间</th><th>发送人</th><th>{{ chatLogMode === 'private' ? '接收人' : '用户组' }}</th><th>内容</th><th>附件与引用</th><th v-if="chatLogMode === 'private'">状态</th>
                            </tr></thead>
                            <tbody>
                                <tr v-for="item in chatLog.Items" :key="item.Id">
                                    <td class="chatLogTime">{{ item.Time }}</td>
                                    <td class="chatLogPerson">
                                        {{ item.SenderName }}
                                        <div>ID:{{ item.SenderId }}</div>
                                    </td>
                                    <td class="chatLogPerson">
                                        {{ item.TargetName }}
                                        <div>ID:{{ item.TargetId }}</div>
                                    </td>
                                    <td class="chatLogContent">
                                        <div>{{ item.Content || '（无文本）' }}</div>
                                        <div v-if="item.Mentions.length" class="chatLogMention">{{ chatMentionText(item) }}</div>
                                    </td>
                                    <td class="chatLogExtra">
                                        <div v-if="item.Attachment">{{ chatAttachmentText(item) }}</div>
                                        <div v-if="item.Quote">{{ chatQuoteText(item) }}</div>
                                        <span v-if="!item.Attachment && !item.Quote">—</span>
                                    </td>
                                    <td v-if="chatLogMode === 'private'" class="chatLogRead">{{ item.Read ? '已读' : '未读' }}</td>
                                </tr>
                            </tbody>
                        </table>
                    </div>
                    <div v-else-if="chatLog" class="issueEmpty">该条件下没有聊天记录</div>
                    <div v-if="chatLog && chatLog.HasMore" class="chatLogMore">
                        <button :disabled="chatLogLoading" @click="queryChatLog(true)">{{ chatLogLoading ? '加载中…' : '加载更多' }}</button>
                    </div>
                </div>
            </div>

            <div class="card">
                <div class="cardHeader">
                    <h2>整合日志</h2>
                    <button class="collapseBtn" @click="dailyLogCollapsed=!dailyLogCollapsed">{{ dailyLogCollapsed ? '展开' : '收起' }}</button>
                </div>
                <div v-show="!dailyLogCollapsed">
                <p class="hint">默认查看当天，可切换任意日期。汇总写入类操作：词条与文件操作记录、评论和举报、聊天举报提交与核实处罚、账号注册、邀请码添加/更改/删除与邀请码注册、邮箱绑定、自助重置密码、公告保存与清除、素材上传修改、用户组操作，以及人机验证开关、邮件服务配置、全部退出登录、限制/取消限制登录等安全操作。</p>
                <div class="dailyLogToolbar">
                    <input type="date" v-model="dailyLogDate" @change="changeDailyLogDate"/>
                    <button @click="goToday">今天</button>
                    <button :disabled="dailyLogLoading" @click="loadDailyLogs">{{ dailyLogLoading ? '加载中…' : '刷新' }}</button>
                    <span class="dailyLogCount">共 {{ dailyLogs.length }} 条 · 当前显示 {{ filteredDailyLogs.length }} 条</span>
                </div>
                <div class="issueTabs">
                    <button v-for="tab in dailyLogTabs" :key="tab.key"
                        :class="{active: dailyLogCategory===tab.key}"
                        @click="dailyLogCategory=tab.key">{{ tab.label }}（{{ tab.count }}）</button>
                </div>
                <div class="issueSearch">
                    <input v-model="dailyLogKeyword" placeholder="按用户、ID、操作、对象或详情关键词筛选"/>
                </div>
                <div class="dailyLogTableWrap">
                    <table v-if="filteredDailyLogs.length" class="issueTable dailyLogTable">
                        <thead><tr>
                            <th>时间</th><th>操作者</th><th>类别</th><th>操作</th><th>对象</th><th>详情</th>
                        </tr></thead>
                        <tbody>
                            <tr v-for="(item, idx) in filteredDailyLogs" :key="idx">
                                <td class="dailyLogTime">{{ item.Time }}</td>
                                <td>{{ item.UserName }}<div class="dailyLogUid">用户ID:{{ item.UserId }}</div></td>
                                <td><span class="issueTag">{{ item.CategoryText }}</span></td>
                                <td>{{ item.Action }}</td>
                                <td>{{ item.Target }}</td>
                                <td class="dailyLogDetail">{{ item.Detail || '—' }}</td>
                            </tr>
                        </tbody>
                    </table>
                    <div v-else class="issueEmpty">{{ dailyLogLoading ? '加载中…' : '当天没有操作记录' }}</div>
                </div>
                </div>
            </div>

            <div class="card">
                <h2>站点状态开放级别</h2>
                <p class="hint">控制站点状态页（版本信息、流量统计、访问排名等）对哪些身份开放。管理 / 超管 / 站长在任何级别下都始终可访问，不受此开关限制。</p>
                <div class="formRow">
                    <label>开放范围</label>
                    <select v-model.number="statusAccessLevel">
                        <option v-for="o in statusAccessOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
                    </select>
                </div>
                <div class="btns">
                    <button class="saveBtn" :disabled="statusAccessSaving" @click="saveStatusAccess">{{ statusAccessSaving ? '保存中…' : '保存开放级别' }}</button>
                </div>
            </div>

            <div class="card">
                <div class="cardHeader">
                    <h2>邮件服务</h2>
                    <span class="issueTag">{{ emailLoading ? '读取中…' : (emailSetting?.Enabled ? '已启用' : '未启用') }}</span>
                </div>
                <p class="hint">用于邮箱绑定、密码重置和高危操作的邮箱验证码。当前生效来源：{{ emailSetting?.Source === 'admin' ? '管理面板' : 'appsettings 配置' }}。授权码加密保存，不会回传明文。</p>
                <div class="mailGrid">
                    <div class="formRow mailCheckRow">
                        <label>启用</label>
                        <input class="mailCheck" type="checkbox" v-model="emailForm.Enabled"/>
                    </div>
                    <div class="formRow mailCheckRow">
                        <label>SSL</label>
                        <input class="mailCheck" type="checkbox" v-model="emailForm.EnableSsl"/>
                    </div>
                    <div class="formRow">
                        <label>SMTP 服务器</label>
                        <input v-model="emailForm.SmtpHost" placeholder="smtp.sina.com" autocomplete="off"/>
                    </div>
                    <div class="formRow">
                        <label>端口</label>
                        <input v-model.number="emailForm.SmtpPort" type="number" min="1" max="65535"/>
                    </div>
                    <div class="formRow">
                        <label>发信账号</label>
                        <input v-model="emailForm.UserName" placeholder="完整邮箱账号" autocomplete="off"/>
                    </div>
                    <div class="formRow">
                        <label>授权码</label>
                        <input v-model="emailForm.Password" type="password" :placeholder="emailSetting?.PasswordSet ? '已设置，留空不修改' : '邮箱客户端授权码'" autocomplete="new-password"/>
                    </div>
                    <div class="formRow">
                        <label>发件地址</label>
                        <input v-model="emailForm.FromAddress" placeholder="应与发信账号一致" autocomplete="off"/>
                    </div>
                    <div class="formRow">
                        <label>发件人名称</label>
                        <input v-model="emailForm.FromDisplayName" placeholder="海岏团队"/>
                    </div>
                </div>
                <p class="hint">授权码不是邮箱登录密码；新浪邮箱需在网页版设置中开启 SMTP 服务并生成客户端授权码。新浪 SMTP 建议先用 587 端口，失败再试 465。</p>
                <div class="queryRow">
                    <button class="saveBtn" :disabled="emailLoading || emailSaving" @click="saveEmailSetting">
                        {{ emailSaving ? '保存中…' : '保存邮件服务配置' }}
                    </button>
                </div>
                <p v-if="emailSetting?.Updated" class="hint">最后修改：{{ emailSetting.Updated }}<span v-if="emailSetting.UpdatedByName">（{{ emailSetting.UpdatedByName }}）</span></p>
            </div>

            <div class="card hvCard">
                <div class="cardHeader">
                    <h2>人机验证</h2>
                    <span class="issueTag">{{ hvSettingLoading ? '读取中…' : (hvSetting?.Enabled ? '已启用' : '已禁用') }}</span>
                </div>
                <p class="hint">控制登录、注册、找回密码和高危操作等组件在不同情况下是否先弹出人机验证。请仅在确认需要时全量关闭。</p>

                <div class="hvTopRow">
                    <button :class="hvSetting?.Enabled ? 'dangerBtn' : 'saveBtn'" class="hvGlobalBtn" :disabled="hvSettingLoading || hvSaving" @click="toggleHvGlobal">
                        {{ hvSetting?.Enabled ? '全量禁用人机验证' : '全量启用人机验证' }}
                    </button>
                    <p v-if="hvSetting?.Updated" class="hint hvUpdated">最后修改：{{ hvSetting.Updated }}<span v-if="hvSetting.UpdatedByName">（{{ hvSetting.UpdatedByName }}）</span></p>
                </div>

                <div v-if="hvSetting" class="hvColumns">
                    <div class="hvCol">
                        <div class="hvColTitle">弹出身份</div>
                        <label v-for="opt in hvIdentityOptions" :key="opt.key" class="hvCheck">
                            <input type="checkbox" :checked="hvSetting.Identities[opt.key]" @change="hvSetting.Identities[opt.key] = ($event.target as HTMLInputElement).checked" />
                            <span>{{ opt.label }}</span>
                        </label>
                    </div>
                    <div class="hvCol">
                        <div class="hvColTitle">验证类型</div>
                        <label v-for="opt in hvTypeOptions" :key="opt.key" class="hvCheck">
                            <input type="checkbox" :checked="hvSetting.Types[opt.key]" @change="hvSetting.Types[opt.key] = ($event.target as HTMLInputElement).checked" />
                            <span>{{ opt.label }}</span>
                        </label>
                    </div>
                    <div class="hvCol">
                        <div class="hvColTitle">验证情况</div>
                        <label v-for="opt in hvOperationOptions" :key="opt.key" class="hvCheck">
                            <input type="checkbox" :checked="hvSetting.Operations[opt.key]" @change="hvSetting.Operations[opt.key] = ($event.target as HTMLInputElement).checked" />
                            <span>{{ opt.label }}</span>
                        </label>
                    </div>
                </div>

                <div v-if="hvSetting" class="hvPresetRow">
                    <button class="saveBtn hvWideBtn" :disabled="hvSaving" @click="saveHvCurrent">保存当前设置并使用</button>
                    <button class="saveBtn hvWideBtn" :disabled="hvSaving" @click="useHvDefault">使用默认预设</button>
                    <div class="hvPresetEdit">
                        <span class="hvPresetTag">保存为预设</span>
                        <input v-model="hvPresetName" placeholder="名称" />
                        <button class="saveBtn" :disabled="hvSaving" @click="saveHvPreset">保存</button>
                    </div>
                    <div class="hvPresetEdit" ref="hvPresetPanelRef">
                        <span class="hvPresetTag">使用预设</span>
                        <div class="hvPresetSelect">
                            <input
                                v-model="hvPresetSearch"
                                placeholder="搜索并选择预设"
                                autocomplete="off"
                                @focus="openHvPresetPanel"
                                @click.stop="openHvPresetPanel"
                            />
                            <div v-if="hvPresetOpen" class="hvPresetDropdown">
                                <div v-if="filteredHvPresets.length === 0" class="hvPresetEmpty">无匹配预设</div>
                                <div
                                    v-for="p in filteredHvPresets"
                                    :key="p.Name"
                                    class="hvPresetItem"
                                    :class="{ active: p.Name === hvUsePresetName }"
                                    @click="pickHvPreset(p.Name)"
                                >{{ p.Name }}</div>
                            </div>
                        </div>
                        <button class="saveBtn" :disabled="hvSaving" @click="useHvPreset">使用</button>
                    </div>
                </div>

                <div v-if="hvSetting" class="hvOverrideRow">
                    <span class="hvOverrideTitle">单独配置</span>
                    <label class="hvRadio">
                        <input type="radio" value="user" v-model="hvOverrideKind" />按用户
                    </label>
                    <input v-if="hvOverrideKind === 'user'" v-model="hvOverrideTargetId" placeholder="输入ID…" />
                    <label class="hvRadio">
                        <input type="radio" value="level" v-model="hvOverrideKind" />按用户等级
                    </label>
                    <select v-if="hvOverrideKind === 'level'" v-model="hvOverrideTargetId">
                        <option value="">请选择等级</option>
                        <option v-for="l in hvLevelOptions" :key="l.value" :value="l.value">{{ l.label }}</option>
                    </select>
                    <span class="hvOverrideLabel">验证类型</span>
                    <label v-for="t in hvTypeOptions" :key="t.key" class="hvCheckInline">
                        <input type="checkbox" :checked="hvOverrideTypes[t.key]" @change="hvOverrideTypes[t.key] = ($event.target as HTMLInputElement).checked" />
                        <span>{{ t.label }}</span>
                    </label>
                    <span class="hvOverrideLabel">验证间隔</span>
                    <input v-model="hvOverrideInterval" class="hvIntervalInput" placeholder="输入10至75的整数" />
                    <span>分钟</span>
                    <button class="saveBtn hvOverrideSave" :disabled="hvSaving" @click="saveHvOverride">保存</button>
                </div>
            </div>

            <div class="card">
                <div class="cardHeader">
                    <h2>人机验证失败</h2>
                    <button class="collapseBtn" @click="hvFailureCollapsed=!hvFailureCollapsed">{{ hvFailureCollapsed ? '展开' : '收起' }}</button>
                </div>
                <div v-show="!hvFailureCollapsed">
                <p class="hint">记录最近 200 次人机验证失败：登录 IP、IP 对应登录地点、验证时尝试打开的操作、当时登录状态、失败时间和验证方式。</p>
                <div class="issueSearch">
                    <input v-model="hvFailureKeyword" placeholder="按 IP、地点、操作、状态或验证方式筛选"/>
                    <button :disabled="hvFailureLoading" @click="loadHvFailures">{{ hvFailureLoading ? '刷新中…' : '刷新' }}</button>
                </div>
                <div class="dailyLogTableWrap">
                    <table v-if="filteredHvFailures.length" class="issueTable hvFailureTable">
                        <thead><tr>
                            <th>登录IP</th><th>对应登录地点</th><th>验证时尝试打开的操作</th><th>状态</th><th>时间</th><th>验证方式</th>
                        </tr></thead>
                        <tbody>
                            <tr v-for="item in filteredHvFailures" :key="item.Id">
                                <td class="hvFailureIp">{{ item.Ip }}</td>
                                <td>{{ item.Location }}</td>
                                <td class="hvFailureOperation">{{ item.Operation }}</td>
                                <td>{{ item.UserState }}</td>
                                <td class="hvFailureTime">{{ item.Time }}</td>
                                <td><span class="issueTag">{{ item.Method }}</span></td>
                            </tr>
                        </tbody>
                    </table>
                    <div v-else class="issueEmpty">{{ hvFailureLoading ? '加载中…' : (hvFailures.length ? '没有匹配的记录' : '暂无失败记录') }}</div>
                </div>
                </div>
            </div>

            <div class="card">
                <div class="cardHeader">
                    <h2>查看问题</h2>
                    <button class="collapseBtn" @click="issueCollapsed=!issueCollapsed">{{ issueCollapsed ? '展开' : '收起' }}</button>
                </div>
                <div v-show="!issueCollapsed">
                <p class="hint">汇总被隐藏的词条、违规词条、被举报的词条和评论、被隐藏的评论，可按类别和关键词筛选。</p>
                <div class="issueTabs">
                    <button v-for="tab in issueTabs" :key="tab.key"
                        :class="{active: issueCategory===tab.key}"
                        @click="issueCategory=tab.key">{{ tab.label }}（{{ tab.count }}）</button>
                </div>
                <div class="issueSearch">
                    <input v-model="issueKeyword" placeholder="按 ID、词条名、评论内容、举报理由筛选"/>
                    <button :disabled="issueLoading" @click="loadIssues">{{ issueLoading ? '刷新中…' : '刷新' }}</button>
                </div>
                <table v-if="filteredIssues.length" class="issueTable">
                    <thead><tr>
                        <th>类别</th><th>ID</th><th>词条 / 评论</th><th>说明</th><th>最后操作时间</th><th>操作</th>
                    </tr></thead>
                    <tbody>
                        <tr v-for="item in filteredIssues" :key="item.Category + '-' + item.Id + '-' + item.RecordId">
                            <td>
                                <span class="issueTag">{{ item.CategoryText }}</span>
                                <div class="issueStatus">{{ item.Status }}</div>
                            </td>
                            <td class="issueId">
                                <div>ID：{{ item.Id }}</div>
                                <div v-if="item.WikiId && item.WikiId !== item.Id">词条ID：{{ item.WikiId }}</div>
                            </td>
                            <td>
                                <div class="issueTitle">{{ item.Title }}</div>
                                <div v-if="item.Content" class="issueContent">{{ item.Content }}</div>
                            </td>
                            <td>
                                <div>{{ item.Detail }}</div>
                                <div v-if="item.Category==='hiddenComment' && item.HiddenById" class="issueUser">
                                    隐藏操作者：{{ item.HiddenBy }}（用户ID:{{ item.HiddenById }}）
                                </div>
                                <div v-else-if="item.User" class="issueUser">相关用户：{{ item.User }}</div>
                            </td>
                            <td class="issueTime">{{ item.LastOperationTime }}</td>
                            <td class="issueOps">
                                <button v-if="item.Category==='hiddenWiki'" @click="unsealWiki(item)">解除隐藏</button>
                                <button v-if="item.Category==='violationWiki'" @click="handleViolation(item, true)">消除</button>
                                <button v-if="item.Category==='violationWiki' && item.Status==='待审核'" @click="handleViolation(item, false)">退回重新更改</button>
                                <button v-if="item.Category==='reportedWiki'" @click="sealWiki(item)">隐藏词条</button>
                                <button v-if="item.Category==='reportedWiki' || item.Category==='reportedComment'" @click="handleReport(item)">处理举报</button>
                                <button v-if="item.Category==='reportedComment'" @click="hideComment(item)">隐藏评论</button>
                                <button v-if="item.Category==='hiddenComment'" @click="unhideComment(item)">取消隐藏</button>
                                <button v-if="item.Category==='reportedWiki' || item.Category==='hiddenWiki' || item.Category==='violationWiki'"
                                    @click="jumpToViewWiki(item.UrlPathName)">查看词条</button>
                                <button v-if="item.Category==='reportedComment' || item.Category==='hiddenComment'"
                                    @click="jumpToViewWikiCmt(item.UrlPathName)">查看评论</button>
                            </td>
                        </tr>
                    </tbody>
                </table>
                <div v-else class="issueEmpty">{{ issueLoading ? '加载中…' : '当前没有需要处理的问题' }}</div>
                </div>
            </div>

            <div v-if="isSuperAdmin" class="card">
                <div class="cardHeader">
                    <h2>聊天举报审核</h2>
                    <button class="collapseBtn" @click="chatReportCollapsed=!chatReportCollapsed">{{ chatReportCollapsed ? '展开' : '收起' }}</button>
                </div>
                <div v-show="!chatReportCollapsed">
                <div v-if="isStationMaster" id="directMuteBox" class="directMuteBox">
                    <div class="directMuteHead">
                        <strong>直接禁言</strong>
                        <span class="directMuteBadge">站长权限</span>
                    </div>
                    <p class="hint">无需经过举报核实，直接对指定用户设置限时禁言，同时作用于私聊和组内群发，不增加违规次数。站长本人和其他站长不能被禁言；若用户已有更长的禁言，将保留更晚的结束时间。</p>
                    <div class="directMuteForm">
                        <input v-model="directMuteTarget" class="muteTarget" placeholder="用户ID或用户名" @keyup.enter="directMute"/>
                        <select v-model="directMuteDuration">
                            <option value="5">5 分钟</option>
                            <option value="30">30 分钟</option>
                            <option value="60">1 小时</option>
                            <option value="360">6 小时</option>
                            <option value="1440">1 天</option>
                            <option value="10080">7 天</option>
                            <option value="43200">30 天</option>
                            <option value="custom">自定义</option>
                        </select>
                        <div v-if="directMuteDuration==='custom'" class="muteCustom">
                            <input v-model.number="muteCustomDay" class="muteNum" type="number" min="0" max="30" @change="clampMutePart('day')"/>
                            <span>天</span>
                            <input v-model.number="muteCustomHour" class="muteNum" type="number" min="0" max="23" @change="clampMutePart('hour')"/>
                            <span>小时</span>
                            <input v-model.number="muteCustomMinute" class="muteNum" type="number" min="0" max="59" @change="clampMutePart('minute')"/>
                            <span>分钟</span>
                            <span class="muteTotal" :class="{ over: customMuteMinutes > 43200 }">
                                合计 {{ customMuteMinutes }} 分钟{{ customMuteMinutes > 43200 ? '，超过 30 天上限' : '' }}
                            </span>
                        </div>
                        <input v-model="directMuteReason" class="muteReason" placeholder="备注（可选，写入操作记录）" maxlength="200"/>
                        <button class="dangerBtn" :disabled="directMuteLoading || directMuteMinutes < 1 || directMuteMinutes > 43200" @click="directMute">{{ directMuteLoading ? '处理中…' : '执行禁言' }}</button>
                        <button class="unmuteBtn" :disabled="directMuteLoading || !directMuteTarget.trim()" @click="directUnmute">解除禁言</button>
                    </div>
                </div>
                <p class="hint">会员举报私聊或组内群发消息后，由超管及以上核实。核实属实按该用户累计违规次数执行：第1次禁言5分钟、第2次1小时、第3次1天、第4次起转为游客。同一消息只处罚一次。超管聊天可被举报处罚，站长聊天不可举报或处罚。</p>
                <div class="issueTabs">
                    <button v-for="tab in chatReportTabs" :key="tab.key"
                        :class="{active: chatReportFilter===tab.key}"
                        @click="selectChatReportFilter(tab.key)">{{ tab.label }}（{{ tab.count }}）</button>
                    <button :disabled="chatReportsLoading" @click="loadChatReports">{{ chatReportsLoading ? '刷新中…' : '刷新' }}</button>
                </div>
                <table v-if="filteredChatReports.length" class="issueTable chatReportTable">
                    <thead><tr>
                        <th>状态</th><th>举报人 / 被举报人</th><th>消息内容</th><th>举报理由</th><th>违规次数</th><th>处理结果</th><th>时间</th><th>操作</th>
                    </tr></thead>
                    <tbody>
                        <tr v-for="item in filteredChatReports" :key="item.Id">
                            <td>
                                <span class="issueTag">{{ chatReportStatusText(item.Status) }}</span>
                                <div class="issueStatus">#{{ item.Id }}</div>
                            </td>
                            <td>
                                <div>举报人：{{ item.ReporterName }}（ID:{{ item.ReporterUserId }}）</div>
                                <div class="issueUser">被举报人：{{ item.TargetName }}（ID:{{ item.TargetUserId }}）</div>
                                <div class="issueUser">类型：{{ item.MessageKind === 2 ? '组内群发' : '私聊' }}<span v-if="item.GroupName"> · {{ item.GroupName }}</span></div>
                            </td>
                            <td><div class="chatReportContent">{{ item.Content }}</div></td>
                            <td><div class="chatReportReason">{{ item.Reason }}</div></td>
                            <td>
                                <div>已核实 {{ item.TargetViolationCount }} 次</div>
                                <div v-if="item.Status === ChatReportStatus.Pending" class="issueUser">本次将为第 {{ item.TargetViolationCount + 1 }} 次</div>
                                <div v-else-if="item.ViolationCount" class="issueUser">本次为第 {{ item.ViolationCount }} 次</div>
                            </td>
                            <td>
                                <div>{{ item.PunishmentText || '待处理' }}</div>
                                <div v-if="item.HandledAt" class="issueUser">{{ item.HandledAt }}</div>
                            </td>
                            <td class="issueTime">{{ item.Created }}</td>
                            <td class="issueOps">
                                <button v-if="item.Status === ChatReportStatus.Pending" @click="handleChatReport(item, true)">核实属实</button>
                                <button v-if="item.Status === ChatReportStatus.Pending" @click="handleChatReport(item, false)">驳回</button>
                                <button v-if="isStationMaster && item.TargetType < UserType.StationMaster" @click="fillDirectMute(item)">设为禁言对象</button>
                                <span v-if="item.Status !== ChatReportStatus.Pending" class="issueUser">已处理</span>
                            </td>
                        </tr>
                    </tbody>
                </table>
                <div v-else class="issueEmpty">{{ chatReportsLoading ? '加载中…' : '当前没有聊天举报记录' }}</div>
                </div>
            </div>

            <div v-if="isAdmin" class="card dangerCard">
                <h2>限制登录</h2>
                <p class="hint">限制指定用户登录。执行后该用户会立即退出，并且在取消限制前无法重新登录。属于高危操作，需要输入操作者密码确认。</p>
                <div class="queryRow">
                    <input v-model="restrictionTarget" placeholder="目标用户ID或用户名" @keyup.enter="restrictLogin"/>
                    <button class="dangerBtn" :disabled="restrictionLoading" @click="restrictLogin">{{ restrictionLoading ? '处理中…' : '限制登录' }}</button>
                </div>
                <table v-if="restrictions.length" class="restrictionTable">
                    <thead><tr><th>目标用户</th><th>用户ID</th><th>操作者</th><th>限制时间</th><th>操作</th></tr></thead>
                    <tbody>
                        <tr v-for="item in restrictions" :key="item.UserId">
                            <td>{{ item.UserName }}</td>
                            <td>{{ item.UserId }}</td>
                            <td>{{ item.RestrictedByName }}（ID:{{ item.RestrictedBy }}）</td>
                            <td>{{ item.RestrictedAt }}</td>
                            <td><button @click="unrestrictLogin(item)">取消限制</button></td>
                        </tr>
                    </tbody>
                </table>
                <div v-else class="issueEmpty">当前没有被限制登录的用户</div>
            </div>

            <div v-if="isAdmin" class="card dangerCard">
                <h2>强制下线</h2>
                <p class="hint">退出指定用户在所有设备上的登录态（包括你本人）。执行后该用户下次访问需重新登录，属于高危操作，需要输入操作者密码确认。</p>
                <div class="queryRow">
                    <input v-model="forceLogoutTarget" placeholder="目标用户ID或用户名" @keyup.enter="forceLogoutUser"/>
                    <button class="dangerBtn" :disabled="forceLogoutLoading" @click="forceLogoutUser">{{ forceLogoutLoading ? '处理中…' : '退出全部设备' }}</button>
                </div>
            </div>

            <div v-if="isSuperAdmin" class="card dangerCard">
                <h2>全部退出登录</h2>
                <p class="hint">让所有已登录用户立即失效并退回登录页。仅超级管理员可用，属于高危操作，需要完成密码或邮箱验证码验证。</p>
                <div class="queryRow">
                    <button class="dangerBtn" :disabled="loggingOutAll" @click="logoutAllUsers">{{ loggingOutAll ? '处理中…' : '全部退出登录' }}</button>
                </div>
            </div>
        </template>
    </div>
    <HighRiskPassword ref="highRisk"></HighRiskPassword>
    <IdentityCheckBox ref="identityCheckBox"></IdentityCheckBox>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.adminPanel{
    max-width: 1150px;
    margin: 0 auto;
    padding: 10px 12px 40px;
}
.adminHead{
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 12px;
    margin-bottom: 8px;
}
.statusEntryBtn{
    background: var(--primary);
    color: var(--text-on-primary);
    border: none;
    border-radius: 6px;
    padding: 6px 14px;
    cursor: pointer;
    font-size: 13px;
}
.statusEntryBtn:hover{ background: var(--primary-hover); }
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
.cardHeader{
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    margin-bottom: 8px;
    h2{
        margin: 0;
    }
}
.collapseBtn{
    background: #fff;
    border: 1px solid #d1d5db;
    color: #555;
    border-radius: 4px;
    padding: 4px 10px;
    cursor: pointer;
    font-size: 13px;
    white-space: nowrap;
    &:hover{
        background: #eef0f3;
    }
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
.queryLinkRow{
    input{
        width: 100%;
        max-width: 720px;
        flex: 1;
    }
}
.nameSearchList{
    display: flex;
    flex-direction: column;
    gap: 6px;
    margin-bottom: 14px;
}
.nameSearchItem{
    display: flex;
    align-items: center;
    gap: 10px;
    text-align: left;
    padding: 7px 10px;
    border: 1px solid #e3e3e3;
    border-radius: 6px;
    background: #fafafa;
    cursor: pointer;
    &:hover{
        border-color: #c9c9c9;
        background: #f2f2f2;
    }
    &.picked{
        border-color: #6c8fd6;
        background: #eef3fc;
    }
}
.nameSearchKind{
    flex-shrink: 0;
    font-size: 12px;
    color: #fff;
    background: #8a8a8a;
    border-radius: 4px;
    padding: 1px 6px;
}
.nameSearchName{
    font-weight: 600;
    color: #222;
}
.nameSearchExtra{
    color: #888;
    font-size: 12px;
}
.nameSearchId{
    margin-left: auto;
    color: #999;
    font-size: 12px;
}
.chatLogUserRow{
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 12px;
    input{
        width: 260px;
        padding: 6px 8px;
    }
    span{
        color: #666;
    }
}
.chatLogToolbar{
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 14px;
    label{
        color: #444;
    }
    input{
        padding: 5px 8px;
    }
}
.chatLogResult{
    border-top: 1px dashed #d8dbe0;
    padding-top: 12px;
}
.chatLogTitle{
    display: flex;
    align-items: baseline;
    gap: 12px;
    margin-bottom: 10px;
    color: #374151;
    span{
        color: #888;
        font-size: 12px;
    }
}
.chatLogTableWrap{
    overflow-x: auto;
}
.chatLogTable{
    min-width: 900px;
    .chatLogTime{
        white-space: nowrap;
        color: #666;
    }
    .chatLogPerson{
        min-width: 120px;
        word-break: break-word;
        div{
            color: #999;
            font-size: 12px;
            margin-top: 3px;
        }
    }
    .chatLogContent{
        min-width: 240px;
        width: 36%;
        white-space: pre-wrap;
        word-break: break-word;
    }
    .chatLogMention{
        color: #2563eb;
        font-size: 12px;
        margin-top: 5px;
    }
    .chatLogExtra{
        min-width: 150px;
        font-size: 12px;
        color: #555;
        word-break: break-word;
    }
    .chatLogRead{
        white-space: nowrap;
        color: #666;
    }
}
.chatLogMore{
    text-align: center;
    margin-top: 12px;
    button{
        padding: 5px 18px;
        border: 1px solid #d1d5db;
        background: white;
        border-radius: 4px;
        cursor: pointer;
    }
}

.adminOpsPanel{
    margin-top: 16px;
    padding-top: 14px;
    border-top: 1px dashed #d8dbe0;
    h3{
        font-size: 15px;
        margin: 0 0 10px;
        color: #333;
    }
}
.adminOpsRow{
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 9px;
    flex-wrap: wrap;
    input{
        width: 260px;
        padding: 6px 8px;
    }
    select{
        padding: 6px 8px;
    }
}
.adminOpsLabel{
    width: 96px;
    color: #555;
    font-size: 13px;
    flex: none;
}
.adminOpsStatus{
    color: #666;
    font-size: 13px;
    min-width: 100px;
}
.inviteExpireRow{
    display: flex;
    align-items: center;
    gap: 16px;
    flex: 1;
}
.permanentCheck{
    width: auto !important;
    display: flex;
    align-items: center;
    gap: 6px;
    color: #475569;
    white-space: nowrap;
}
.permanentCheck input{
    width: auto;
}
.inviteTable{
    width: 100%;
    border-collapse: collapse;
    margin-top: 14px;
    background: white;
    th, td{
        border: 1px solid #e5e7eb;
        padding: 8px 10px;
        font-size: 14px;
        text-align: left;
        word-break: break-all;
    }
    th{
        background-color: #f8fafc;
        color: #475569;
        font-weight: 600;
    }
}
.inviteCodeText{
    font-weight: 700;
    letter-spacing: 1px;
    color: #1d4ed8;
}
.inviteActive{
    color: #15803d;
    font-weight: 600;
}
.inviteExpired{
    color: #b91c1c;
}
.inviteEditing{
    background-color: #eff6ff;
}
.inviteActions{
    white-space: nowrap;
    button{
        margin-right: 6px;
    }
    button:last-child{
        margin-right: 0;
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
.materialPreview{
    max-width: 220px;
    max-height: 160px;
    border-radius: 4px;
    border: 1px solid #e5e7eb;
}
.issueTabs{
    display: flex;
    gap: 8px;
    flex-wrap: wrap;
    margin: 10px 0;
    button{
        padding: 5px 10px;
        border: 1px solid #d1d5db;
        background: white;
        border-radius: 4px;
        cursor: pointer;
        font-size: 13px;
        color: #374151;
        &.active{
            background: #2563eb;
            border-color: #2563eb;
            color: white;
        }
    }
}
.issueSearch{
    display: flex;
    gap: 10px;
    margin-bottom: 12px;
    input{
        flex: 1;
        padding: 6px 8px;
        border: 1px solid #d1d5db;
        border-radius: 4px;
    }
    button{
        padding: 6px 16px;
        cursor: pointer;
    }
}
.dailyLogToolbar{
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 12px;
    input[type=date]{
        padding: 6px 8px;
    }
    .dailyLogCount{
        color: #666;
        font-size: 13px;
    }
}
.dailyLogTableWrap{
    max-height: 520px;
    overflow: auto;
    border-radius: 4px;
}
.dailyLogTable{
    th{
        position: sticky;
        top: 0;
        z-index: 1;
    }
    td{
        vertical-align: top;
    }
    .dailyLogTime{
        white-space: nowrap;
        color: #555;
    }
    .dailyLogUid{
        color: #888;
        font-size: 12px;
    }
    .dailyLogDetail{
        max-width: 320px;
        word-break: break-word;
        color: #555;
    }
}
.hvFailureTable{
    .hvFailureIp{
        white-space: nowrap;
        font-family: monospace;
        color: #374151;
    }
    .hvFailureOperation{
        max-width: 300px;
        word-break: break-word;
    }
    .hvFailureTime{
        white-space: nowrap;
        color: #555;
    }
}
.directMuteBox{
    margin: 12px 0;
    padding: 12px 14px;
    border: 1px solid #fdba74;
    border-radius: 8px;
    background: #fff7ed;
}
.directMuteHead{
    display: flex;
    align-items: center;
    gap: 8px;
}
.directMuteBadge{
    padding: 2px 7px;
    border-radius: 999px;
    background: #ffedd5;
    color: #c2410c;
    font-size: 12px;
}
.directMuteForm{
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    margin-top: 8px;
    input,select{
        padding: 6px 8px;
        border: 1px solid #d6dbe4;
        border-radius: 4px;
        background: #fff;
    }
    .muteTarget{
        width: 180px;
    }
    .muteReason{
        flex: 1;
        min-width: 200px;
    }
    .muteNum{
        width: 64px;
    }
    .muteCustom{
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: 4px;
        padding: 4px 8px;
        border: 1px dashed #fdba74;
        border-radius: 6px;
        background: #fffbeb;
        span{
            font-size: 12px;
            color: #92400e;
        }
        .muteTotal{
            margin-left: 4px;
            color: #475569;
        }
        .muteTotal.over{
            color: #dc2626;
            font-weight: 600;
        }
    }
}
.chatReportContent,.chatReportReason{
    max-width:260px;
    white-space:pre-wrap;
    word-break:break-word;
    line-height:1.5;
}
.issueTable{
    width: 100%;
    border-collapse: collapse;
    background: white;
    font-size: 13px;
    th{
        background: #f3f4f6;
        color: #555;
        font-weight: 500;
        padding: 8px;
        border: 1px solid #e5e7eb;
        text-align: left;
    }
    td{
        border: 1px solid #e5e7eb;
        padding: 8px;
        vertical-align: top;
        word-break: break-all;
    }
}
.issueTag{
    display: inline-block;
    background: #eff6ff;
    color: #1d4ed8;
    border-radius: 3px;
    padding: 1px 6px;
    font-size: 12px;
}
.issueStatus{
    color: #b45309;
    font-size: 12px;
    margin-top: 4px;
}
.issueId{
    color: #374151;
    white-space: nowrap;
}
.issueTitle{
    font-weight: 500;
}
.issueContent{
    color: #555;
    font-size: 12px;
    margin-top: 3px;
}
.issueUser{
    color: #999;
    font-size: 12px;
    margin-top: 4px;
}
.issueTime{
    color: #666;
    white-space: nowrap;
}
.issueOps{
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    min-width: 150px;
    button{
        padding: 3px 8px;
        border: 1px solid #d1d5db;
        background: white;
        border-radius: 3px;
        cursor: pointer;
        font-size: 12px;
        color: #374151;
        &:hover{
            border-color: #2563eb;
            color: #2563eb;
        }
    }
}
.issueEmpty{
    text-align: center;
    color: #888;
    padding: 30px 0;
    background: white;
    border-radius: 6px;
}
.dangerCard{
    border: 1px solid #fecaca;
    background-color: #fff7f7;
}
.restrictionTable{
    width: 100%;
    border-collapse: collapse;
    background: white;
    font-size: 13px;
    th{
        background: #fef2f2;
        color: #7f1d1d;
        font-weight: 500;
        padding: 8px;
        border: 1px solid #fecaca;
        text-align: left;
    }
    td{
        border: 1px solid #fecaca;
        padding: 8px;
        word-break: break-all;
    }
    button{
        padding: 3px 10px;
        border: 1px solid #fca5a5;
        background: white;
        color: #b91c1c;
        border-radius: 3px;
        cursor: pointer;
    }
}
.mailGrid{
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 0 18px;
}
.mailGrid .formRow{
    margin-bottom: 10px;
}
.mailCheckRow input.mailCheck{
    flex: none;
    width: auto;
    margin-top: 7px;
}
@media (max-width: 760px){
    .mailGrid{
        grid-template-columns: 1fr;
    }
    .directMuteForm{
        flex-direction: column;
        align-items: stretch;
        .muteTarget,.muteReason{
            width: 100%;
            min-width: 0;
        }
    }
}
.dangerBtn{
    background-color: #dc2626;
    color: white;
    border: none;
    border-radius: 4px;
    padding: 6px 18px;
    cursor: pointer;
    &:hover{
        background-color: #b91c1c;
    }
    &:disabled{
        opacity: .6;
        cursor: default;
    }
}
.minorBtn{
    background-color: #f1f5f9;
    color: #334155;
    border: 1px solid #cbd5e1;
    border-radius: 4px;
    padding: 6px 14px;
    cursor: pointer;
    &:hover{
        background-color: #e2e8f0;
    }
    &:disabled{
        opacity: .6;
        cursor: default;
    }
}
.unmuteBtn{
    background-color: #16a34a;
    color: white;
    border: none;
    border-radius: 4px;
    padding: 6px 18px;
    cursor: pointer;
    &:hover{
        background-color: #15803d;
    }
    &:disabled{
        opacity: .6;
        cursor: default;
    }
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

/* 人机验证新版面板 */
.hvTopRow{
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 16px;
    margin-bottom: 18px;
    flex-wrap: wrap;
}
.hvGlobalBtn{
    padding: 10px 26px;
    font-size: 15px;
    border-radius: 6px;
}
.hvUpdated{
    margin: 0;
}
.hvColumns{
    display: grid;
    grid-template-columns: repeat(3, minmax(160px, 1fr));
    gap: 24px;
    margin-bottom: 18px;
}
.hvColTitle{
    font-weight: 600;
    margin-bottom: 10px;
}
.hvCheck{
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 10px;
    cursor: pointer;
}
.hvCheck input,
.hvCheckInline input{
    width: 16px;
    height: 16px;
}
.hvPresetRow{
    display: flex;
    align-items: center;
    gap: 14px;
    flex-wrap: wrap;
    margin-bottom: 16px;
}
.hvWideBtn{
    padding: 10px 22px;
}
.hvPresetEdit{
    display: flex;
    align-items: center;
    gap: 8px;
}
.hvPresetTag{
    color: #2563eb;
}
.hvPresetEdit input,
.hvPresetEdit select{
    padding: 6px 8px;
}
.hvPresetSelect{
    position: relative;
}
.hvPresetSelect input{
    width: 150px;
}
.hvPresetDropdown{
    position: absolute;
    top: calc(100% + 4px);
    left: 0;
    min-width: 100%;
    max-height: 180px;
    overflow-y: auto;
    background: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 6px;
    box-shadow: 0 4px 12px var(--shadow-card);
    z-index: 30;
}
.hvPresetItem{
    padding: 7px 10px;
    cursor: pointer;
    white-space: nowrap;
}
.hvPresetItem:hover,
.hvPresetItem.active{
    background: var(--bg-hover);
}
.hvPresetEmpty{
    padding: 8px 10px;
    color: var(--text-secondary);
}
.hvOverrideRow{
    display: flex;
    align-items: center;
    gap: 10px;
    flex-wrap: wrap;
}
.hvOverrideTitle{
    font-weight: 600;
    writing-mode: vertical-rl;
    letter-spacing: 2px;
    margin-right: 12px;
    min-width: 18px;
}
.hvRadio{
    display: flex;
    align-items: center;
    gap: 6px;
    cursor: pointer;
}
.hvOverrideLabel{
    margin-left: 8px;
}
.hvCheckInline{
    display: inline-flex;
    align-items: center;
    gap: 6px;
    cursor: pointer;
}
.hvIntervalInput{
    width: 150px;
    padding: 6px 8px;
}
.hvOverrideSave{
    margin-left: auto;
    padding: 12px 30px;
}
</style>
