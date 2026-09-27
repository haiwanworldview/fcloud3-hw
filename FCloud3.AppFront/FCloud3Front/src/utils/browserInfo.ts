import Bowser from "bowser";

const browserInfo = Bowser.parse(window.navigator.userAgent);
const isFireFox = browserInfo.browser.name?.toLowerCase() === "firefox";
const isWindows = browserInfo.os.name === "Windows";
// macOS 上 ⌘ 为发送快捷键（Safari 为 WebKit 引擎，Chrome 虽为 Blink 但 UA 同样基于 AppleWebKit，
// 一律按系统判断即可）
const isMacOS = browserInfo.os.name === "macOS";

export {
    browserInfo, isFireFox, isWindows, isMacOS
};