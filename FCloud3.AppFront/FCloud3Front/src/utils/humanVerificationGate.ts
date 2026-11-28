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
 */
export const humanVerificationGate = reactive<{
    request: HumanVerificationRequest | null
}>({
    request: null
});

let nextRequestId = 0;

export function requestHumanVerification(reason: string): Promise<string> {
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
