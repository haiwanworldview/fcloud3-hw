<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import { useRouter } from 'vue-router';
import { injectApi, injectPop } from '@/provides';
import { useIdentityInfoStore } from '@/utils/globalStores/identityInfo';
import { useIdentityRoutesJump } from '../Identities/routes/routesJump';
import { UserType } from '@/models/identities/user';
import { formatMessageTime } from '@/utils/timeStamp';
import type { AdminStatusData, AdminStatusMomentData } from '@/models/etc/adminPanel';

const api = injectApi();
const pop = injectPop();
const router = useRouter();
const { jumpToLogin } = useIdentityRoutesJump();
const idenStore = useIdentityInfoStore();

const isLoggedIn = computed(() => idenStore.iden.Id > 0);
const isAdmin = computed(() => (idenStore.iden.Type ?? 0) >= UserType.Admin);

// 站点状态页开放级别：0 仅管理及以上 / 1 会员及以上 / 2 已登录 / 3 所有人
const accessLevel = ref(0);
const accessLoaded = ref(false);

const level = computed(() => accessLevel.value);

const allowAccess = computed(() => {
    if (isAdmin.value) return true;
    switch (level.value) {
        case 3: return true;
        case 2: return isLoggedIn.value;
        case 1: return (idenStore.iden.Type ?? 0) >= UserType.Member;
        default: return false;
    }
});

const guardMessage = computed(() => {
    if (isAdmin.value) return '';
    if (!isLoggedIn.value) return '请先登录后再查看站点状态';
    if (level.value === 1) return '会员及以上身份可查看站点状态';
    return '当前身份无权查看站点状态';
});

const ranges = [
    { key: '1h', label: '1小时' },
    { key: '3h', label: '3小时' },
    { key: '12h', label: '12小时' },
    { key: '1d', label: '1天' },
    { key: '3d', label: '3天' },
    { key: '7d', label: '7天' },
    { key: '1m', label: '1月' },
    { key: '3m', label: '3月' },
    { key: '6m', label: '6月' },
    { key: '1y', label: '1年' },
    { key: 'all', label: '全部' },
];
const dayBucketRanges = ['1m', '3m', '6m', '1y', 'all'];

const range = ref('all');
const status = ref<AdminStatusData | null>(null);
const loading = ref(false);

async function loadAccess() {
    try {
        const res = await api.etc.adminStatus.access();
        accessLevel.value = res.level ?? 0;
    } catch {
        accessLevel.value = 0;
    } finally {
        accessLoaded.value = true;
    }
}

async function load() {
    if (!allowAccess.value) return;
    loading.value = true;
    try {
        const data = await api.etc.adminStatus.status(range.value);
        status.value = data ?? null;
    } catch (e) {
        pop.value?.show('站点状态加载失败', 'warning');
    } finally {
        loading.value = false;
    }
}

onMounted(async () => {
    await loadAccess();
    await load();
});
watch(range, load);
watch(allowAccess, load);

function fmtBytes(n: number | undefined): string {
    const v = n ?? 0;
    if (v <= 0) return '0 B';
    if (v < 1024) return `${v} B`;
    if (v < 1024 * 1024) return `${(v / 1024).toFixed(1)} KB`;
    if (v < 1024 * 1024 * 1024) return `${(v / 1024 / 1024).toFixed(1)} MB`;
    return `${(v / 1024 / 1024 / 1024).toFixed(2)} GB`;
}

const pad2 = (n: number) => String(n).padStart(2, '0');
function fmtAxis(raw: string | undefined): string {
    if (!raw) return '';
    const d = new Date(raw.includes('T') ? raw : raw.replace(' ', 'T'));
    if (Number.isNaN(d.getTime())) return raw;
    const day = `${d.getMonth() + 1}/${pad2(d.getDate())}`;
    if (dayBucketRanges.includes(range.value)) return day;
    return `${day} ${pad2(d.getHours())}:${pad2(d.getMinutes())}`;
}

function fmtTime(raw: string | undefined): string {
    if (!raw) return '—';
    const d = new Date(raw.includes('T') ? raw : raw.replace(' ', 'T'));
    if (Number.isNaN(d.getTime())) return raw;
    return formatMessageTime(raw);
}

const trendMax = computed(() => {
    if (!status.value || status.value.Trend.length === 0) return 1;
    return Math.max(1, ...status.value.Trend.map(t => t.Count));
});

function fmtPct(count: number | undefined): string {
    const total = totals.value?.RequestCount ?? 0;
    const c = count ?? 0;
    if (total <= 0) return '—';
    return `${(c / total * 100).toFixed(1)}%`;
}

const totals = computed(() => status.value?.Totals);
const deploy = computed(() => status.value?.Deploy);

// 时刻查询（精确到秒）
const momentInput = ref('');
const momentWindow = ref(10);
const momentData = ref<AdminStatusMomentData | null>(null);
const momentLoading = ref(false);

async function loadMoment() {
    momentLoading.value = true;
    try {
        const data = await api.etc.adminStatus.moment(momentInput.value, momentWindow.value);
        momentData.value = data ?? null;
    } catch (e) {
        pop.value?.show('时刻查询失败', 'warning');
    } finally {
        momentLoading.value = false;
    }
}

function fmtSec(raw: string | undefined): string {
    if (!raw) return '—';
    const d = new Date(raw.includes('T') ? raw : raw.replace(' ', 'T'));
    if (Number.isNaN(d.getTime())) return raw;
    return `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())} ` +
        `${pad2(d.getHours())}:${pad2(d.getMinutes())}:${pad2(d.getSeconds())}`;
}

function fmtMomentPct(count: number | undefined): string {
    const total = momentData.value?.Totals.RequestCount ?? 0;
    const c = count ?? 0;
    if (total <= 0) return '—';
    return `${(c / total * 100).toFixed(1)}%`;
}
</script>

<template>
    <div class="statusPage">
        <div class="head">
            <button class="backBtn" @click="router.push('/AdminPanel')">← 返回管理面板</button>
            <button class="refreshBtn" :disabled="loading" @click="load">
                <svg class="refreshIcon" viewBox="0 0 24 24" width="15" height="15" aria-hidden="true">
                    <path fill="currentColor" d="M17.65 6.35A7.95 7.95 0 0 0 12 4a8 8 0 1 0 7.73 10h-2.08A6 6 0 1 1 12 6c1.66 0 3.14.69 4.22 1.78L13 11h7V4l-2.35 2.35Z"/>
                </svg>
                刷新
            </button>
            <h1>站点状态</h1>
            <div class="rangeBox">
                <button
                    v-for="r in ranges"
                    :key="r.key"
                    class="rangeBtn"
                    :class="{ active: range === r.key }"
                    @click="range = r.key"
                >{{ r.label }}</button>
            </div>
        </div>

        <div v-if="!accessLoaded" class="guard">加载中…</div>
        <div v-else-if="!allowAccess" class="guard">
            <div>{{ guardMessage }}</div>
            <button v-if="!isLoggedIn" @click="jumpToLogin()">前往登录</button>
        </div>
        <template v-else>
            <div v-if="loading" class="loading">加载中…</div>

            <!-- 版本信息 -->
            <div class="card">
                <h2>版本信息</h2>
                <div class="infoGrid">
                    <div class="infoItem"><span class="k">分支</span><span class="v">{{ deploy?.Branch ?? '—' }}</span></div>
                    <div class="infoItem"><span class="k">构建提交</span><span class="v">{{ deploy?.Commit ?? '—' }}</span></div>
                    <div class="infoItem"><span class="k">构建提交时间</span><span class="v">{{ fmtTime(deploy?.CommitTime) }}</span></div>
                    <div class="infoItem"><span class="k">服务器更新时间</span><span class="v">{{ fmtTime(deploy?.ServerStartTime) }}</span></div>
                </div>
            </div>

            <!-- 总量 -->
            <div class="card">
                <h2>流量概览</h2>
                <div class="statGrid">
                    <div class="statBox"><div class="num">{{ totals?.RequestCount ?? 0 }}</div><div class="label">请求次数</div></div>
                    <div class="statBox"><div class="num">{{ fmtBytes(totals?.ReqBytes) }}</div><div class="label">请求流量</div></div>
                    <div class="statBox"><div class="num">{{ fmtBytes(totals?.RespBytes) }}</div><div class="label">响应流量</div></div>
                    <div class="statBox"><div class="num">{{ fmtBytes(totals?.TotalBytes) }}</div><div class="label">总流量</div></div>
                    <div class="statBox"><div class="num">{{ totals?.PathCount ?? 0 }}</div><div class="label">访问路径数</div></div>
                </div>
            </div>

            <!-- 访问趋势 -->
            <div class="card">
                <h2>访问趋势（访问量）</h2>
                <div v-if="!status || status.Trend.length === 0" class="empty">暂无数据</div>
                <div v-else class="trend">
                    <div
                        v-for="t in status.Trend"
                        :key="t.Time"
                        class="trendCol"
                        :title="`${fmtAxis(t.Time)}：${t.Count} 次`"
                    >
                        <div class="trendCount">{{ t.Count }}</div>
                        <div class="trendBar" :style="{ height: `${Math.max(2, (t.Count / trendMax) * 108)}px` }"></div>
                        <div class="trendAxis">{{ fmtAxis(t.Time) }}</div>
                    </div>
                </div>
            </div>

            <!-- 访问排名 Top30 -->
            <div class="card">
                <h2>访问排名（前 30）</h2>
                <div v-if="!status || status.TopPaths.length === 0" class="empty">暂无数据</div>
                <table v-else class="tbl">
                    <thead>
                        <tr>
                            <th class="c-rank">#</th>
                            <th>路径</th>
                            <th class="c-num">请求次数</th>
                            <th class="c-num">流量</th>
                            <th class="c-num">平均耗时</th>
                        </tr>
                    </thead>
                    <tbody>
                        <tr v-for="(p, i) in status.TopPaths" :key="p.Path + i">
                            <td class="c-rank">{{ i + 1 }}</td>
                            <td class="c-path" :title="p.Path">{{ p.Path }}</td>
                            <td class="c-num">{{ p.Count }}</td>
                            <td class="c-num">{{ fmtBytes(p.Bytes) }}</td>
                            <td class="c-num">{{ p.AvgMs }} ms</td>
                        </tr>
                    </tbody>
                </table>
            </div>

            <!-- 状态码分布 -->
            <div class="card">
                <h2>HTTP 状态码分布</h2>
                <div v-if="!status || status.StatusCodes.length === 0" class="empty">暂无数据</div>
                <table v-else class="tbl">
                    <thead>
                        <tr>
                            <th>状态码</th>
                            <th class="c-num">发生次数</th>
                            <th class="c-num">概率</th>
                            <th class="c-num">流量</th>
                        </tr>
                    </thead>
                    <tbody>
                        <tr v-for="c in status.StatusCodes" :key="c.Code">
                            <td class="c-code">{{ c.Code }}</td>
                            <td class="c-num">{{ c.Count }}</td>
                            <td class="c-num">{{ fmtPct(c.Count) }}</td>
                            <td class="c-num">{{ fmtBytes(c.Bytes) }}</td>
                        </tr>
                    </tbody>
                </table>
            </div>

            <!-- 时刻查询（精确到秒） -->
            <div class="card">
                <h2>时刻查询（精确到秒）</h2>
                <div class="momentBar">
                    <input type="datetime-local" step="1" v-model="momentInput" class="momentInput" />
                    <label class="winLabel">前后窗口
                        <input type="number" min="1" max="300" v-model.number="momentWindow" class="winInput" /> 秒
                    </label>
                    <button class="momentBtn" :disabled="momentLoading" @click="loadMoment">查询</button>
                </div>
                <div v-if="momentLoading" class="loading">查询中…</div>
                <div v-else-if="momentData" class="momentResult">
                    <div class="momentMeta">
                        查询时刻：{{ fmtSec(momentData.Moment) }}　｜　窗口：{{ fmtSec(momentData.WindowStart) }} ~ {{ fmtSec(momentData.WindowEnd) }}
                    </div>
                    <div class="statGrid">
                        <div class="statBox"><div class="num">{{ momentData.Totals.RequestCount }}</div><div class="label">请求次数</div></div>
                        <div class="statBox"><div class="num">{{ fmtBytes(momentData.Totals.ReqBytes) }}</div><div class="label">请求流量</div></div>
                        <div class="statBox"><div class="num">{{ fmtBytes(momentData.Totals.RespBytes) }}</div><div class="label">响应流量</div></div>
                        <div class="statBox"><div class="num">{{ fmtBytes(momentData.Totals.TotalBytes) }}</div><div class="label">总流量</div></div>
                        <div class="statBox"><div class="num">{{ momentData.Totals.PathCount }}</div><div class="label">访问路径数</div></div>
                        <div class="statBox"><div class="num">{{ momentData.Totals.AvgMs }} ms</div><div class="label">平均耗时</div></div>
                    </div>

                    <h3 class="subTitle">状态码分布</h3>
                    <div v-if="momentData.StatusCodes.length === 0" class="empty">暂无数据</div>
                    <table v-else class="tbl">
                        <thead>
                            <tr>
                                <th>状态码</th>
                                <th class="c-num">发生次数</th>
                                <th class="c-num">概率</th>
                                <th class="c-num">流量</th>
                            </tr>
                        </thead>
                        <tbody>
                            <tr v-for="c in momentData.StatusCodes" :key="c.Code">
                                <td class="c-code">{{ c.Code }}</td>
                                <td class="c-num">{{ c.Count }}</td>
                                <td class="c-num">{{ fmtMomentPct(c.Count) }}</td>
                                <td class="c-num">{{ fmtBytes(c.Bytes) }}</td>
                            </tr>
                        </tbody>
                    </table>

                    <h3 class="subTitle">请求明细（最多 200 条）</h3>
                    <div v-if="momentData.Items.length === 0" class="empty">该时刻窗口内暂无请求记录</div>
                    <table v-else class="tbl">
                        <thead>
                            <tr>
                                <th>时间</th>
                                <th>方法</th>
                                <th>路径</th>
                                <th class="c-num">状态码</th>
                                <th class="c-num">耗时</th>
                                <th class="c-num">响应流量</th>
                            </tr>
                        </thead>
                        <tbody>
                            <tr v-for="(it, i) in momentData.Items" :key="i">
                                <td class="c-time">{{ fmtSec(it.Time) }}</td>
                                <td class="c-method">{{ it.Method }}</td>
                                <td class="c-path" :title="it.Path">{{ it.Path }}</td>
                                <td class="c-num">{{ it.StatusCode }}</td>
                                <td class="c-num">{{ it.ElapsedMs }} ms</td>
                                <td class="c-num">{{ fmtBytes(it.RespBytes) }}</td>
                            </tr>
                        </tbody>
                    </table>
                </div>
                <div v-else class="empty">选择时间点（留空为最近一条请求）后查询当时的请求信息</div>
            </div>
        </template>
    </div>
</template>

<style scoped lang="scss">
@use '@/styles/globalValues';

.statusPage {
    max-width: 1150px;
    margin: 0 auto;
    padding: 10px 12px 40px;
}
.head {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 12px;
    margin-bottom: 16px;
}
.head h1 {
    font-size: 20px;
    flex: 1;
    min-width: 120px;
}
.backBtn {
    background: var(--bg-surface);
    border: 1px solid var(--border-strong);
    color: var(--text-primary);
    border-radius: 6px;
    padding: 6px 12px;
    cursor: pointer;
    font-size: 13px;
}
.backBtn:hover { background: var(--bg-hover); }
.refreshBtn {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    background: var(--bg-surface);
    border: 1px solid var(--border-strong);
    color: var(--text-primary);
    border-radius: 6px;
    padding: 6px 12px;
    cursor: pointer;
    font-size: 13px;
}
.refreshBtn:hover { background: var(--bg-hover); }
.refreshBtn:disabled { opacity: .6; cursor: not-allowed; }
.refreshIcon { flex: none; }
.rangeBox {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
}
.rangeBtn {
    background: var(--bg-surface);
    border: 1px solid var(--border);
    color: var(--text-secondary);
    border-radius: 6px;
    padding: 5px 10px;
    cursor: pointer;
    font-size: 13px;
}
.rangeBtn.active {
    background: var(--primary);
    border-color: var(--primary);
    color: var(--text-on-primary);
}
.card {
    background: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 10px;
    padding: 16px;
    margin-bottom: 18px;
}
.card h2 {
    font-size: 17px;
    margin: 0 0 12px;
}
.guard {
    text-align: center;
    padding: 60px 0;
    color: var(--text-secondary);
}
.loading, .empty {
    color: var(--text-secondary);
    padding: 16px 0;
}
.infoGrid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
    gap: 12px;
}
.infoItem {
    display: flex;
    gap: 10px;
    align-items: baseline;
    .k {
        color: var(--text-secondary);
        width: 90px;
        flex-shrink: 0;
    }
    .v {
        color: var(--text-primary);
        word-break: break-all;
    }
}
.statGrid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
    gap: 12px;
}
.statBox {
    background: var(--bg-surface-2);
    border-radius: 8px;
    padding: 14px;
    text-align: center;
    .num {
        font-size: 20px;
        font-weight: 600;
        color: var(--text-primary);
        word-break: break-all;
    }
    .label {
        margin-top: 6px;
        font-size: 13px;
        color: var(--text-secondary);
    }
}
.trend {
    display: flex;
    align-items: flex-end;
    gap: 3px;
    height: 170px;
    overflow-x: auto;
    padding-top: 10px;
}
.trendCol {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: flex-end;
    min-width: 28px;
    height: 100%;
}
.trendCount {
    font-size: 10px;
    color: var(--text-primary);
    white-space: nowrap;
    margin-bottom: 2px;
    line-height: 1;
}
.trendBar {
    width: 100%;
    max-width: 22px;
    background: var(--primary);
    border-radius: 3px 3px 0 0;
}
.trendAxis {
    margin-top: 4px;
    font-size: 10px;
    color: var(--text-secondary);
    white-space: nowrap;
    transform: rotate(-20deg);
    transform-origin: top left;
}
.tbl {
    width: 100%;
    border-collapse: collapse;
    font-size: 13px;
}
.tbl th, .tbl td {
    padding: 8px 10px;
    border-bottom: 1px solid var(--border);
    text-align: left;
}
.tbl th {
    color: var(--text-secondary);
    font-weight: 600;
}
.c-num { text-align: right; }
.c-rank { text-align: center; width: 48px; }
.c-path { color: var(--text-primary); word-break: break-all; }
.c-code { font-weight: 600; }

.momentBar {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 12px;
    margin-bottom: 14px;
}
.momentInput, .winInput {
    background: var(--bg-surface-2);
    border: 1px solid var(--border);
    border-radius: 6px;
    color: var(--text-primary);
    padding: 6px 10px;
    font-size: 13px;
}
.winLabel {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    color: var(--text-secondary);
    font-size: 13px;
}
.winInput { width: 64px; text-align: center; }
.momentBtn {
    background: var(--primary);
    border: 1px solid var(--primary);
    color: var(--text-on-primary);
    border-radius: 6px;
    padding: 6px 16px;
    cursor: pointer;
    font-size: 13px;
}
.momentBtn:disabled { opacity: .6; cursor: not-allowed; }
.momentMeta {
    color: var(--text-secondary);
    font-size: 13px;
    margin-bottom: 12px;
}
.subTitle {
    font-size: 14px;
    margin: 16px 0 10px;
    color: var(--text-primary);
}
.c-time { white-space: nowrap; color: var(--text-secondary); }
.c-method { white-space: nowrap; color: var(--text-secondary); }
</style>
