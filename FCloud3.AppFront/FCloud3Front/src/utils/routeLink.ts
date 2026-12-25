/**
 * 将后端返回的内部引用路径转换为 hash 路由下可在新标签打开的地址。
 * 外链（http/协议相对/已带 hash）原样返回；以 / 开头的内部路径补成 #/ 形式。
 */
export function toInternalRouteUrl(url?: string | null): string | undefined {
    if (!url) return undefined;
    const u = url.trim();
    if (!u) return undefined;
    if (/^(https?:)?\/\//i.test(u) || u.startsWith('#')) return u;
    if (u.startsWith('/')) return '#/' + u.slice(1);
    return u;
}
