import type { AiToolCallInfo } from '@/models/ai/aiConversation';

/** 各工具调用展示子组件的统一入参：mode 为 summary（未展开的一行简述）或 detail（展开后的结果内容） */
export interface ToolCallComponentProps {
    info: AiToolCallInfo
    mode: 'summary' | 'detail'
    /** 结果尚未到达时展示的提示：流式期间为"调用中..."，历史数据缺结果时为"工具调用结果无法长期存储" */
    pendingText: string
}

/** 解析工具调用参数 JSON；失败或不是对象时返回空对象 */
export function parseToolCallArgs(json: string | null | undefined): Record<string, unknown> {
    if (!json) return {};
    try {
        const parsed: unknown = JSON.parse(json);
        if (typeof parsed === 'object' && parsed !== null && !Array.isArray(parsed)) {
            return parsed as Record<string, unknown>;
        }
    } catch {
        // 参数可能未完整到达（流式期间），忽略即可
    }
    return {};
}

/** 解析工具结果 JSON；结果未到达或不是合法 JSON 时返回 null（纯文本结果不经过此函数） */
export function parseToolCallResultJson(json: string | null | undefined): unknown {
    if (!json) return null;
    try {
        return JSON.parse(json);
    } catch {
        return null;
    }
}

export function readString(v: unknown): string | null {
    return typeof v === 'string' ? v : null;
}

export function readBool(v: unknown): boolean | null {
    return typeof v === 'boolean' ? v : null;
}

export function readInt(v: unknown): number | null {
    return typeof v === 'number' && Number.isInteger(v) ? v : null;
}

/** 词条目录/词条内搜索命中段落的一行（WikiParaInfo） */
export interface ToolParaInfoRow {
    Index: number
    Name: string
    Type: string
    TextLength: number | null
}

/** 把工具结果解析为段落信息列表（get_wiki_para_list / search_within_wiki 的返回） */
export function asParaInfoRows(v: unknown): ToolParaInfoRow[] {
    if (!Array.isArray(v)) return [];
    const rows: ToolParaInfoRow[] = [];
    for (const item of v) {
        if (typeof item !== 'object' || item === null) continue;
        const o = item as Record<string, unknown>;
        const index = readInt(pickProp(o, 'Index'));
        const name = readString(pickProp(o, 'Name'));
        if (index === null || name === null) continue;
        rows.push({
            Index: index,
            Name: name,
            Type: readString(pickProp(o, 'Type')) ?? '',
            TextLength: readInt(pickProp(o, 'TextLength'))
        });
    }
    return rows;
}

/** 词条搜索结果的一行（WikiSearchResult） */
export interface ToolWikiSearchRow {
    Title: string | null
    UrlPathName: string | null
    ParaCount: number
    TotalTextLength: number
}

/** 把工具结果解析为词条搜索列表（search_wiki 的返回） */
export function asWikiSearchRows(v: unknown): ToolWikiSearchRow[] {
    if (!Array.isArray(v)) return [];
    const rows: ToolWikiSearchRow[] = [];
    for (const item of v) {
        if (typeof item !== 'object' || item === null) continue;
        const o = item as Record<string, unknown>;
        rows.push({
            Title: readString(pickProp(o, 'Title')),
            UrlPathName: readString(pickProp(o, 'UrlPathName')),
            ParaCount: readInt(pickProp(o, 'ParaCount')) ?? 0,
            TotalTextLength: readInt(pickProp(o, 'TotalTextLength')) ?? 0
        });
    }
    return rows;
}

/** 把 int 数组参数（paraIndexes）格式化为「1, 2, 3」 */
export function formatIntList(v: unknown): string {
    if (!Array.isArray(v)) return '';
    const nums = v.map(readInt).filter((x): x is number => x !== null);
    return nums.join(', ');
}

/**
 * 读取结果对象的属性：MEAI 把复杂返回值按 camelCase 编组（index/name/type），
 * 而历史数据可能为 PascalCase（Index/Name/Type），两种都兼容
 */
function pickProp(o: Record<string, unknown>, pascal: string): unknown {
    return o[pascal] ?? o[pascal.charAt(0).toLowerCase() + pascal.slice(1)];
}
