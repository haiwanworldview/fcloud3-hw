export type ThemeName = 'light' | 'dark';

const themeKey = 'fcloud3-theme';

export function getTheme(): ThemeName {
    try {
        return localStorage.getItem(themeKey) === 'dark' ? 'dark' : 'light';
    } catch {
        return 'light';
    }
}

export function applyTheme(theme: ThemeName): void {
    document.documentElement.dataset.theme = theme;
}

export function setTheme(theme: ThemeName): ThemeName {
    try {
        localStorage.setItem(themeKey, theme);
    } catch {
        // 存储不可用时仅保持当前会话生效
    }
    applyTheme(theme);
    return theme;
}

/** 清除本地主题偏好（不改动当前页面已应用的主题）。 */
export function clearThemePreference(): void {
    try {
        localStorage.removeItem(themeKey);
    } catch {
        // 忽略
    }
}

export function toggleTheme(): ThemeName {
    const next: ThemeName = getTheme() === 'dark' ? 'light' : 'dark';
    return setTheme(next);
}
