import { reactive } from 'vue';

export type HumanVerificationRequest = {
    id: number
    reason: string
    resolve: (ticket: string) => void
    reject: (reason?: unknown) => void
};

/**
 * 登录、注册等敏感操作可调用 requestHumanVerification() 主动拉起验证，
 * 验证通过后由全局 HumanVerification 组件把一次性票据交还给调用方。
 * 管理员在管理面板关闭人机验证后，requestHumanVerification() 直接返回空票据。
 */
export const humanVerificationGate = reactive<{
    request: HumanVerificationRequest | null
}>({
    request: null
});

export const humanVerificationSetting = reactive({
    enabled: true,
    loaded: false,
    checkedAt: 0
});

const SettingCacheMs = 30 * 1000;
let settingPromise: Promise<boolean> | null = null;
let nextRequestId = 0;

export function applyHumanVerificationEnabled(enabled: boolean) {
    humanVerificationSetting.enabled = enabled;
    humanVerificationSetting.loaded = true;
    humanVerificationSetting.checkedAt = Date.now();
}

async function fetchHumanVerificationEnabled(): Promise<boolean> {
    const base = import.meta.env.VITE_ApiUrlBase || '';
    try {
        const resp = await fetch(`${base}/api/HumanVerification/Status`, {
            method: 'GET',
            cache: 'no-store',
            credentials: 'same-origin'
        });
        if (!resp.ok)
            throw new Error(`status ${resp.status}`);
        const body = await resp.json();
        const enabled = body?.data?.enabled;
        if (typeof enabled === 'boolean') {
            applyHumanVerificationEnabled(enabled);
            return enabled;
        }
    }
    catch {
        // 接口不可用时保持上一次状态；从未成功读取时按默认启用处理，避免绕过验证
    }
    const fallback = humanVerificationSetting.loaded ? humanVerificationSetting.enabled : true;
    applyHumanVerificationEnabled(fallback);
    return fallback;
}

export async function ensureHumanVerificationSetting(force = false): Promise<boolean> {
    if (!force && humanVerificationSetting.loaded
        && Date.now() - humanVerificationSetting.checkedAt < SettingCacheMs)
        return humanVerificationSetting.enabled;
    if (!force && settingPromise)
        return settingPromise;
    settingPromise = fetchHumanVerificationEnabled().finally(() => {
        settingPromise = null;
    });
    return settingPromise;
}

export async function requestHumanVerification(reason: string): Promise<string> {
    if (!(await ensureHumanVerificationSetting()))
        return '';

    const previous = humanVerificationGate.request;
    if (previous)
        previous.reject('superseded');

    return new Promise<string>((resolve, reject) => {
        humanVerificationGate.request = {
            id: ++nextRequestId,
            reason,
            resolve,
            reject
        };
    });
}

export function completeHumanVerification(ticket?: string) {
    const request = humanVerificationGate.request;
    humanVerificationGate.request = null;
    if (!request)
        return;
    if (ticket)
        request.resolve(ticket);
    else
        request.reject('no-ticket');
}
