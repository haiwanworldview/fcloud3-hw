// 聊天表情包：素材位于 public/stickers，消息内容以 [表情:文件名] 形式存储
export interface StickerItem {
    Key: string
    Name: string
}

export const stickers: StickerItem[] = [
    { Key: "baixie.gif", Name: "baixie" },
    { Key: "bc.png", Name: "bc" },
    { Key: "bianxing.gif", Name: "bianxing" },
    { Key: "bixin.gif", Name: "bixin" },
    { Key: "bs.png", Name: "bs" },
    { Key: "bushuo.gif", Name: "bushuo" },
    { Key: "bx.png", Name: "bx" },
    { Key: "caigou.gif", Name: "caigou" },
    { Key: "cb.png", Name: "cb" },
    { Key: "ce.png", Name: "ce" },
    { Key: "ch.gif", Name: "ch" },
    { Key: "chan.gif", Name: "chan" },
    { Key: "chi.png", Name: "chi" },
    { Key: "chui.gif", Name: "chui" },
    { Key: "chuo.gif", Name: "chuo" },
    { Key: "diaoxian.gif", Name: "diaoxian" },
    { Key: "dyz.gif", Name: "dyz" },
    { Key: "exin.gif", Name: "exin" },
    { Key: "ganga.gif", Name: "ganga" },
    { Key: "gc.png", Name: "gc" },
    { Key: "guai.gif", Name: "guai" },
    { Key: "guiku.gif", Name: "guiku" },
    { Key: "haha.gif", Name: "haha" },
    { Key: "haipa.gif", Name: "haipa" },
    { Key: "hanxiao.gif", Name: "hanxiao" },
    { Key: "hn.png", Name: "hn" },
    { Key: "huaji.png", Name: "huaji" },
    { Key: "js.png", Name: "js" },
    { Key: "kaihua.gif", Name: "kaihua" },
    { Key: "kelian.gif", Name: "kelian" },
    { Key: "kh.png", Name: "kh" },
    { Key: "ks.png", Name: "ks" },
    { Key: "ku.gif", Name: "ku" },
    { Key: "kuangxiao.gif", Name: "kuangxiao" },
    { Key: "kukelian.gif", Name: "kukelian" },
    { Key: "ky.png", Name: "ky" },
    { Key: "liu.png", Name: "liu" },
    { Key: "m.png", Name: "m" },
    { Key: "my.gif", Name: "my" },
    { Key: "nn.png", Name: "nn" },
    { Key: "o.gif", Name: "o" },
    { Key: "qi.png", Name: "qi" },
    { Key: "qidai.gif", Name: "qidai" },
    { Key: "se.gif", Name: "se" },
    { Key: "sese.gif", Name: "sese" },
    { Key: "shengqi.gif", Name: "shengqi" },
    { Key: "shuijiao.gif", Name: "shuijiao" },
    { Key: "st.png", Name: "st" },
    { Key: "t.gif", Name: "t" },
    { Key: "tang.gif", Name: "tang" },
    { Key: "tian.gif", Name: "tian" },
    { Key: "tutou.gif", Name: "tutou" },
    { Key: "wlss.gif", Name: "wlss" },
    { Key: "ws.png", Name: "ws" },
    { Key: "xb.png", Name: "xb" },
    { Key: "xiangcao.gif", Name: "xiangcao" },
    { Key: "xianmu.gif", Name: "xianmu" },
    { Key: "xiaoku.gif", Name: "xiaoku" },
    { Key: "xy.png", Name: "xy" },
    { Key: "yinxian.png", Name: "yinxian" },
    { Key: "yinxiao.gif", Name: "yinxiao" },
    { Key: "zhengyan.gif", Name: "zhengyan" },
    { Key: "zl.png", Name: "zl" },
    { Key: "zm.png", Name: "zm" },
    { Key: "男娘.png", Name: "男娘" },
];

const tokenPattern = /^\[表情:([a-z0-9_.\-一-龥]+)\]$/;

export function stickerToken(key: string): string {
    return `[表情:${key}]`;
}

export function stickerKeyOf(content: string | null | undefined): string {
    const match = tokenPattern.exec((content ?? '').trim());
    if (!match)
        return '';
    return stickers.some(x => x.Key === match[1]) ? match[1] : '';
}

export function stickerSrcOf(content: string | null | undefined): string {
    const key = stickerKeyOf(content);
    return key ? `/stickers/${key}` : '';
}

// 列表预览、引用预览等只显示文字的位置，把表情标记折叠成 [表情]
export function stickerPreviewText(text: string | null | undefined): string {
    const value = (text ?? '').trim();
    if (stickerKeyOf(value))
        return '[表情]';
    return (text ?? '');
}
