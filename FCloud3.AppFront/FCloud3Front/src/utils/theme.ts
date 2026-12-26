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

export function setTheme(theme: ThemeName): void {
    try {
        localStorage.setItem(themeKey, theme);
    } catch {
        // 存储不可用时仅保持当前会话生效
    }
    applyTheme(theme);
}

export function toggleTheme(): ThemeName {
    const next: ThemeName = getTheme() === 'dark' ? 'light' : 'dark';
    setTheme(next);
    return next;
}
