export { isDesktop } from "./utils.js";

export function getCategoryState(storageKey) {
    try {
        const raw = localStorage.getItem(storageKey);
        if (!raw) {
            return null;
        }

        return JSON.parse(raw);
    } catch {
        return null;
    }
}

export function setCategoryState(storageKey, state) {
    try {
        localStorage.setItem(storageKey, JSON.stringify(state));
    } catch {
        // Storage can be unavailable in private browsing or locked-down browsers.
    }
}
