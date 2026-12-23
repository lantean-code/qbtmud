if (window.qbt === undefined) {
    window.qbt = {};
}

window.qbt._pwaInstallPrompt = window.qbt._pwaInstallPrompt ?? {
    initialized: false,
    deferredPrompt: null,
    promptInProgress: false,
    subscribers: new Map(),
    nextSubscriberId: 1,
    displayModeMediaQuery: null,
    displayModeChangeHandler: null,
};
window.qbt._notificationPermission = window.qbt._notificationPermission ?? {
    initialized: false,
    subscribers: new Map(),
    nextSubscriberId: 1,
};

window.qbt.getInstallPromptState = () => {
    initializePwaInstallPromptInterop();
    return buildPwaInstallPromptState();
}

window.qbt.subscribeInstallPromptState = (dotNetObjectReference) => {
    if (!dotNetObjectReference) {
        return 0;
    }

    initializePwaInstallPromptInterop();

    const state = window.qbt._pwaInstallPrompt;
    const subscriptionId = state.nextSubscriberId++;

    state.subscribers.set(subscriptionId, dotNetObjectReference);
    tryNotifyPwaInstallPromptSubscriber(subscriptionId, dotNetObjectReference);

    return subscriptionId;
}

window.qbt.unsubscribeInstallPromptState = (subscriptionId) => {
    const state = window.qbt._pwaInstallPrompt;
    if (!state || !state.subscribers.has(subscriptionId)) {
        return;
    }

    state.subscribers.delete(subscriptionId);
}

window.qbt.requestInstallPrompt = async () => {
    initializePwaInstallPromptInterop();

    const state = window.qbt._pwaInstallPrompt;
    const deferredPrompt = state.deferredPrompt;
    if (!deferredPrompt || typeof deferredPrompt.prompt !== "function") {
        return "unavailable";
    }

    state.promptInProgress = true;

    // A beforeinstallprompt event can only be consumed once.
    state.deferredPrompt = null;
    notifyPwaInstallPromptSubscribers();

    let outcome;

    try {
        await deferredPrompt.prompt();
        const userChoice = await deferredPrompt.userChoice;
        outcome = userChoice?.outcome ?? "unknown";
    } catch {
        outcome = "error";
    } finally {
        state.promptInProgress = false;
        notifyPwaInstallPromptSubscribers();
    }

    if (outcome === "accepted") {
        return "accepted";
    }

    if (outcome === "dismissed") {
        return "dismissed";
    }

    return outcome;
}

window.qbt.showInstallPromptTest = () => {
    initializePwaInstallPromptInterop();

    const state = window.qbt._pwaInstallPrompt;
    if (!state.deferredPrompt) {
        state.deferredPrompt = createTestInstallPromptEvent();
    }

    notifyPwaInstallPromptSubscribers();
    return buildPwaInstallPromptState();
}

function initializePwaInstallPromptInterop() {
    const state = window.qbt._pwaInstallPrompt;
    if (state.initialized) {
        return;
    }

    state.initialized = true;

    window.addEventListener("beforeinstallprompt", event => {
        event.preventDefault();
        state.deferredPrompt = event;
        notifyPwaInstallPromptSubscribers();
    });

    window.addEventListener("appinstalled", () => {
        state.deferredPrompt = null;
        notifyPwaInstallPromptSubscribers();
    });

    if (typeof window.matchMedia === "function") {
        const mediaQuery = window.matchMedia("(display-mode: standalone)");
        state.displayModeMediaQuery = mediaQuery;

        const onDisplayModeChanged = () => {
            notifyPwaInstallPromptSubscribers();
        };

        state.displayModeChangeHandler = onDisplayModeChanged;

        if (typeof mediaQuery.addEventListener === "function") {
            mediaQuery.addEventListener("change", onDisplayModeChanged);
        } else if (typeof mediaQuery.addListener === "function") {
            mediaQuery.addListener(onDisplayModeChanged);
        }
    }

    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible") {
            notifyPwaInstallPromptSubscribers();
        }
    });
}

initializePwaInstallPromptInterop();
initializeNotificationPermissionInterop();

const tabVisibleSubscribers = new Map();
let nextTabVisibleSubscriptionId = 0;

window.qbt.subscribeTabVisible = (reference) => {
    const subscriptionId = ++nextTabVisibleSubscriptionId;
    tabVisibleSubscribers.set(subscriptionId, reference);
    return subscriptionId;
};

window.qbt.unsubscribeTabVisible = (subscriptionId) => {
    tabVisibleSubscribers.delete(subscriptionId);
};

document.addEventListener("visibilitychange", () => {
    if (document.visibilityState !== "visible") {
        return;
    }

    for (const [subscriptionId, reference] of tabVisibleSubscribers) {
        reference.invokeMethodAsync("OnTabVisible").catch(error => {
            if (tabVisibleSubscribers.has(subscriptionId)) {
                console.error("Unable to notify qbtmud that the tab is visible.", error);
            }
        });
    }
});

function createTestInstallPromptEvent() {
    return {
        prompt: () => Promise.resolve(),
        userChoice: Promise.resolve({ outcome: "dismissed" }),
    };
}

function buildPwaInstallPromptState() {
    const state = window.qbt._pwaInstallPrompt;

    return {
        isInstalled: isPwaInstalled(),
        canPrompt: !!state.deferredPrompt,
        isIos: isIosDevice(),
        isPromptInProgress: !!state.promptInProgress,
    };
}

function notifyPwaInstallPromptSubscribers() {
    const state = window.qbt._pwaInstallPrompt;
    if (!state || state.subscribers.size === 0) {
        return;
    }

    for (const [subscriptionId, dotNetObjectReference] of state.subscribers.entries()) {
        tryNotifyPwaInstallPromptSubscriber(subscriptionId, dotNetObjectReference);
    }
}

function tryNotifyPwaInstallPromptSubscriber(subscriptionId, dotNetObjectReference) {
    if (!dotNetObjectReference || typeof dotNetObjectReference.invokeMethodAsync !== "function") {
        const state = window.qbt._pwaInstallPrompt;
        if (state) {
            state.subscribers.delete(subscriptionId);
        }

        return;
    }

    dotNetObjectReference
        .invokeMethodAsync("OnInstallPromptStateChanged", buildPwaInstallPromptState())
        .catch(() => {
            const state = window.qbt._pwaInstallPrompt;
            if (state) {
                state.subscribers.delete(subscriptionId);
            }
        });
}

function isPwaInstalled() {
    const navigatorStandalone = window.navigator?.standalone === true;

    if (navigatorStandalone) {
        return true;
    }

    if (typeof window.matchMedia !== "function") {
        return false;
    }

    return window.matchMedia("(display-mode: standalone)").matches;
}

function isIosDevice() {
    const navigatorInstance = window.navigator;
    if (!navigatorInstance) {
        return false;
    }

    const userAgent = navigatorInstance.userAgent ?? "";
    const platform = navigatorInstance.platform ?? "";
    const hasIosUserAgent = /iPad|iPhone|iPod/i.test(userAgent);
    const isMacTouchDevice = platform === "MacIntel" && navigatorInstance.maxTouchPoints > 1;

    return hasIosUserAgent || isMacTouchDevice;
}

window.qbt.subscribeNotificationPermission = (dotNetObjectReference) => {
    if (!dotNetObjectReference) {
        return 0;
    }

    initializeNotificationPermissionInterop();

    const state = window.qbt._notificationPermission;
    const subscriptionId = state.nextSubscriberId++;

    state.subscribers.set(subscriptionId, dotNetObjectReference);
    return subscriptionId;
}

window.qbt.unsubscribeNotificationPermission = (subscriptionId) => {
    const state = window.qbt._notificationPermission;
    if (!state || !state.subscribers.has(subscriptionId)) {
        return;
    }

    state.subscribers.delete(subscriptionId);
}

function initializeNotificationPermissionInterop() {
    const state = window.qbt._notificationPermission;
    if (state.initialized) {
        return;
    }

    state.initialized = true;

    window.addEventListener("focus", () => {
        notifyNotificationPermissionSubscribers();
    });

    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible") {
            notifyNotificationPermissionSubscribers();
        }
    });
}

function notifyNotificationPermissionSubscribers() {
    const state = window.qbt._notificationPermission;
    if (!state || state.subscribers.size === 0) {
        return;
    }

    for (const [subscriptionId, dotNetObjectReference] of state.subscribers.entries()) {
        tryNotifyNotificationPermissionSubscriber(subscriptionId, dotNetObjectReference);
    }
}

function tryNotifyNotificationPermissionSubscriber(subscriptionId, dotNetObjectReference) {
    if (!dotNetObjectReference || typeof dotNetObjectReference.invokeMethodAsync !== "function") {
        const state = window.qbt._notificationPermission;
        if (state) {
            state.subscribers.delete(subscriptionId);
        }

        return;
    }

    dotNetObjectReference
        .invokeMethodAsync("OnNotificationPermissionChanged")
        .catch(() => {
            const state = window.qbt._notificationPermission;
            if (state) {
                state.subscribers.delete(subscriptionId);
            }
        });
}

function scheduleNotificationPermissionSubscribers() {
    window.setTimeout(() => {
        notifyNotificationPermissionSubscribers();
    }, 0);
}

window.qbt.triggerFileDownload = (url, fileName) => {
    const anchorElement = document.createElement('a');
    anchorElement.href = url;
    anchorElement.download = fileName ?? '';
    anchorElement.click();
    anchorElement.remove();
}

window.qbt.loadGoogleFont = (url, id) => {
    if (!url) {
        return;
    }

    if (id) {
        const existing = document.getElementById(id);
        if (existing) {
            return;
        }
    }

    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = url;

    if (id) {
        link.id = id;
    }

    document.head.appendChild(link);
}

window.qbt.removeBootstrapTheme = () => {
    const style = document.getElementById("qbt-bootstrap-theme");
    if (style) {
        style.remove();
    }
}

window.qbt.getBoundingClientRect = (selector) => {
    const element = getElementBySelector(selector);

    if (!element) {
        return null;
    }

    const rect = element.getBoundingClientRect();
    return rect;
}

window.qbt.getInnerDimensions = (selector) => {
    const element = getElementBySelector(selector);

    if (!element) {
        return null;
    }

    const computedStyle = getComputedStyle(element);

    const paddingX = parseFloat(computedStyle.paddingLeft) + parseFloat(computedStyle.paddingRight);
    const paddingY = parseFloat(computedStyle.paddingTop) + parseFloat(computedStyle.paddingBottom);

    const borderX = parseFloat(computedStyle.borderLeftWidth) + parseFloat(computedStyle.borderRightWidth);
    const borderY = parseFloat(computedStyle.borderTopWidth) + parseFloat(computedStyle.borderBottomWidth);

    // Element width and height minus padding and border

    return {
        height: element.offsetHeight - paddingY - borderY,
        width: element.offsetWidth - paddingX - borderX,
    };
}

window.qbt.getWindowSize = () => {
    return {
        height: window.innerHeight,
        width: window.innerWidth,
    };
}

window.qbt.constrainContextMenuPopover = (popoverNode, classSelector) => {
    if (!popoverNode || !popoverNode.id || !popoverNode.id.startsWith('popover-')) {
        return;
    }

    const id = popoverNode.id.substring(8);
    const contextMenu = document.getElementById(`popovercontent-${id}`);
    if (!contextMenu || !contextMenu.classList.contains('context-menu-popover') || !contextMenu.classList.contains('mud-popover-open')) {
        return;
    }

    if (classSelector && !contextMenu.classList.contains(classSelector)) {
        return;
    }

    const appBar = document.querySelector('.mud-appbar.mud-appbar-fixed-top');
    const statusBar = document.querySelector('.app-shell__status-bar.mud-appbar');

    let topBoundary = 0;
    let bottomBoundary = window.innerHeight;

    if (appBar instanceof HTMLElement) {
        topBoundary = Math.max(topBoundary, Math.round(appBar.getBoundingClientRect().bottom));
    }

    if (statusBar instanceof HTMLElement) {
        bottomBoundary = Math.min(bottomBoundary, Math.round(statusBar.getBoundingClientRect().top));
    }

    const usableHeight = Math.max(72, Math.floor(bottomBoundary - topBoundary));
    const maxHeight = `${usableHeight}px`;

    contextMenu.style.setProperty('max-height', maxHeight, 'important');

    const wrapper = contextMenu.firstElementChild;
    if (wrapper instanceof HTMLElement) {
        wrapper.style.setProperty('max-height', maxHeight, 'important');
    }

    const list = contextMenu.querySelector('.context-menu-list, .mud-list');
    if (list instanceof HTMLElement) {
        list.style.setProperty('max-height', maxHeight, 'important');
    }

    const rect = contextMenu.getBoundingClientRect();
    let targetTop = rect.top;

    if (rect.bottom > bottomBoundary) {
        targetTop -= rect.bottom - bottomBoundary;
    }

    if (targetTop < topBoundary) {
        targetTop = topBoundary;
    }

    if (Math.abs(targetTop - rect.top) > 0.5) {
        contextMenu.style.setProperty('top', `${Math.round(targetTop)}px`, 'important');
    }
};

window.qbt.elevatePwaInstallPromptPopover = (popoverNode, classSelector) => {
    if (!popoverNode || !popoverNode.id || !popoverNode.id.startsWith('popover-')) {
        return;
    }

    const id = popoverNode.id.substring(8);
    const promptPopover = document.getElementById(`popovercontent-${id}`);
    if (!promptPopover
        || !promptPopover.classList.contains('pwa-install-prompt-popover')
        || !promptPopover.classList.contains('mud-popover-open')) {
        return;
    }

    if (classSelector && !promptPopover.classList.contains(classSelector)) {
        return;
    }

    const appBar = document.querySelector('.mud-appbar.mud-appbar-fixed-top');
    const appBarZIndex = appBar instanceof HTMLElement
        ? Number.parseInt(window.getComputedStyle(appBar).getPropertyValue('z-index'), 10)
        : Number.parseInt(getComputedStyle(document.documentElement).getPropertyValue('--mud-zindex-appbar'), 10);
    const promptZIndex = Number.isNaN(appBarZIndex)
        ? 1101
        : appBarZIndex + 1;

    promptPopover.style.setProperty('z-index', `${promptZIndex}`, 'important');
};

window.qbt.installContextMenuPopoverPatch = () => {
    if (window.qbt._contextMenuPopoverPatchInstalled) {
        return true;
    }

    if (!window.mudpopoverHelper || typeof window.mudpopoverHelper.placePopover !== 'function') {
        return false;
    }

    const originalPlacePopover = window.mudpopoverHelper.placePopover.bind(window.mudpopoverHelper);

    window.mudpopoverHelper.placePopover = function (popoverNode, classSelector) {
        originalPlacePopover(popoverNode, classSelector);
        window.qbt.constrainContextMenuPopover(popoverNode, classSelector);
        window.qbt.elevatePwaInstallPromptPopover(popoverNode, classSelector);
    };

    window.qbt._contextMenuPopoverPatchInstalled = true;
    return true;
};

window.qbt.open = (url, target) => {
    window.open(url, target);
}

window.qbt.registerMagnetHandler = (templateUrl, handlerName) => {
    if (typeof navigator.registerProtocolHandler !== "function") {
        if (window.location.protocol !== "https:") {
            return { status: "insecure" };
        }

        return { status: "unsupported" };
    }

    try {
        navigator.registerProtocolHandler("magnet", templateUrl, handlerName);
        return { status: "success" };
    } catch (error) {
        if (window.location.protocol !== "https:") {
            return { status: "insecure" };
        }

        return { status: "error", message: error?.message ?? null };
    }
};

function isSecureNotificationContext() {
    return window.isSecureContext === true;
}

window.qbt.isNotificationSupported = () => {
    return typeof window.Notification !== "undefined";
}

window.qbt.getNotificationPermission = () => {
    if (typeof window.Notification === "undefined") {
        return "unsupported";
    }

    if (!isSecureNotificationContext()) {
        return "insecure";
    }

    return window.Notification.permission ?? "default";
}

window.qbt.requestNotificationPermission = async () => {
    if (typeof window.Notification === "undefined" || typeof window.Notification.requestPermission !== "function") {
        scheduleNotificationPermissionSubscribers();
        return "unsupported";
    }

    if (!isSecureNotificationContext()) {
        scheduleNotificationPermissionSubscribers();
        return "insecure";
    }

    const currentPermission = window.Notification.permission ?? "default";
    if (currentPermission !== "default") {
        scheduleNotificationPermissionSubscribers();
        return currentPermission;
    }

    try {
        const permission = await window.Notification.requestPermission();
        return permission ?? window.Notification.permission ?? "default";
    } catch {
        return window.Notification.permission ?? "default";
    } finally {
        scheduleNotificationPermissionSubscribers();
    }
}

window.qbt.showNotification = (title, body) => {
    if (typeof window.Notification === "undefined") {
        return false;
    }

    if (window.Notification.permission !== "granted") {
        return false;
    }

    try {
        const options = {};
        if (body) {
            options.body = body;
        }

        new window.Notification(title ?? "", options);
        return true;
    } catch {
        return false;
    }
}

window.qbt.getLocalStorageEntriesByPrefix = (prefix) => {
    const normalizedPrefix = typeof prefix === "string" ? prefix : "";
    const entries = [];

    for (let index = 0; index < localStorage.length; index++) {
        const key = localStorage.key(index);
        if (!key || !key.startsWith(normalizedPrefix)) {
            continue;
        }

        entries.push({
            key: key,
            value: localStorage.getItem(key),
        });
    }

    entries.sort((left, right) => left.key.localeCompare(right.key));
    return entries;
}

window.qbt.removeLocalStorageEntry = (key) => {
    if (!key) {
        return;
    }

    localStorage.removeItem(key);
}

window.qbt.clearLocalStorageEntriesByPrefix = (prefix) => {
    const normalizedPrefix = typeof prefix === "string" ? prefix : "";
    const keysToRemove = [];

    for (let index = 0; index < localStorage.length; index++) {
        const key = localStorage.key(index);
        if (key && key.startsWith(normalizedPrefix)) {
            keysToRemove.push(key);
        }
    }

    for (const key of keysToRemove) {
        localStorage.removeItem(key);
    }

    return keysToRemove.length;
}

window.qbt.renderPiecesBar = (id, hash, pieces, downloadingColor, haveColor, borderColor) => {
    const parentElement = document.getElementById(id);
    if (!parentElement) {
        return;
    }
    if (window.qbt.hash !== hash) {
        if (parentElement) {
            while (parentElement.lastElementChild) {
                parentElement.removeChild(parentElement.lastElementChild);
            }
        }
        window.qbt.hash = hash;
        const options = {
            height: 24
        };
        if (downloadingColor) {
            options.downloadingColor = downloadingColor;
        }
        if (haveColor) {
            options.haveColor = haveColor;
        }
        if (borderColor) {
            options.borderColor = borderColor;
        }
        window.qbt.piecesBar = new window.qbt.PiecesBar([], options);
        window.qbt.piecesBar.clear();
    }

    if (!parentElement.hasChildNodes()) {
        const el = window.qbt.piecesBar.createElement();
        parentElement.appendChild(el);
    }

    window.qbt.piecesBar.setPieces(pieces);
}

window.qbt.renderPiecesCanvas = (canvasId, width, height, columns, cellSize, pieces, downloadedColor, downloadingColor, pendingColor) => {
    const canvas = document.getElementById(canvasId);
    if (!canvas) {
        return;
    }

    const ctx = canvas.getContext('2d');
    if (!ctx) {
        return;
    }

    const dpr = window.devicePixelRatio || 1;
    const w = Math.max(1, Math.round(width));
    const h = Math.max(1, Math.round(height));
    canvas.width = w * dpr;
    canvas.height = h * dpr;
    canvas.style.width = `${width}px`;
    canvas.style.height = `${height}px`;

    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.scale(dpr, dpr);

    const gap = Math.max(0, Math.floor(Math.max(1, cellSize) * 0.08));
    const drawSize = Math.max(1, cellSize - gap);
    const offset = gap > 0 ? gap / 2 : 0;

    for (let index = 0; index < pieces.length; index++) {
        const state = pieces[index];
        let fillStyle;
        switch (state) {
            case 2:
                fillStyle = downloadedColor;
                break;
            case 1:
                fillStyle = downloadingColor;
                break;
            default:
                fillStyle = pendingColor;
                break;
        }

        const column = index % columns;
        const row = Math.floor(index / columns);
        const x = (column * cellSize) + offset;
        const y = (row * cellSize) + offset;

        ctx.fillStyle = fillStyle;
        ctx.fillRect(x, y, drawSize, drawSize);
    }
}

window.qbt.copyTextToClipboard = (text) => {
    if (!navigator.clipboard) {
        return fallbackCopyTextToClipboard(text);
    }
    return navigator.clipboard.writeText(text);
}

window.qbt.clearSelection = () => {
    if (window.getSelection) {
        if (window.getSelection().empty) {
            // Chrome
            window.getSelection().empty();
        } else if (window.getSelection().removeAllRanges) {
            // Firefox
            window.getSelection().removeAllRanges();
        }
    } else if (document.selection) {
        // IE
        document.selection.empty();
    }
}

window.qbt.scrollElementToEnd = (selector) => {
    const element = getElementBySelector(selector);
    if (!element) {
        return;
    }

    ensureUserScrollTracking(element);

    if (element.dataset.qbtUserScrolledStatusBar === "true") {
        return;
    }

    requestAnimationFrame(() => {
        element.scrollLeft = element.scrollWidth;
    });
}

window.qbt.updatePendingClientDataJournal = (storageKey, action, value) => new Promise((resolve, reject) => {
    const opening = indexedDB.open("QbtMud.StorageCoordination", 1);
    opening.onupgradeneeded = () => opening.result.createObjectStore("journal");
    opening.onerror = () => reject(opening.error);
    opening.onsuccess = () => {
        const database = opening.result;
        // Overlapping readwrite transactions serialise these localStorage mutations across tabs, including HTTP hosts.
        let transaction;
        try {
            transaction = database.transaction("journal", "readwrite");
        } catch (error) {
            database.close();
            reject(error);
            return;
        }
        let pending;
        let mutationError;
        transaction.oncomplete = () => {
            database.close();
            resolve(pending);
        };
        transaction.onabort = () => {
            database.close();
            reject(mutationError || transaction.error);
        };
        transaction.objectStore("journal").get(0).onsuccess = () => {
            try {
                const journalKey = "QbtMud." + storageKey;
                pending = JSON.parse(localStorage.getItem(journalKey) ?? localStorage.getItem(storageKey) ?? "{}");
                if (pending === null || typeof pending !== "object" || Array.isArray(pending)) {
                    throw new Error("The pending-change journal must contain an object.");
                }
                if (action === "set") {
                    Object.assign(pending, value);
                } else if (action === "complete") {
                    for (const [key, expected] of Object.entries(value)) {
                        if (Object.hasOwn(pending, key) && JSON.stringify(pending[key]) === JSON.stringify(expected)) {
                            delete pending[key];
                        }
                    }
                } else if (action === "remove") {
                    delete pending[value];
                } else if (action === "clear") {
                    pending = {};
                } else if (action === "removeLocalSource") {
                    const sourceKey = value.startsWith("QbtMud.") ? value : "QbtMud." + value;
                    if (!Object.hasOwn(pending, sourceKey)) {
                        localStorage.removeItem(sourceKey);
                        localStorage.removeItem(sourceKey.substring("QbtMud.".length));
                    }
                } else if (action !== "read") {
                    throw new Error("Unknown pending-change journal operation.");
                }
                if (Object.keys(pending).length) {
                    localStorage.setItem(journalKey, JSON.stringify(pending));
                } else {
                    localStorage.removeItem(journalKey);
                }
                localStorage.removeItem(storageKey);
            } catch (error) {
                mutationError = error;
                transaction.abort();
            }
        };
    };
});

let supportedEvents = new Map();
let focusInstances = [];

document.addEventListener('keydown', event => {
    // MudBlazor clears its selection checkbox on keydown. Give the active shortcut first chance.
    if (isTorrentSelectionDelete(event)) {
        preventShortcutKeyDown(event);
    }
}, true);

document.addEventListener('keydown', event => {
    if (!shouldIgnoreKeyPress(event)) {
        preventShortcutKeyDown(event);
    }
});

function preventShortcutKeyDown(event) {
    const key = getKeyWithoutRepeat(event);
    const references = supportedEvents.get(key);
    if (!references || references.size === 0) {
        return;
    }

    const focusInstance = focusInstances[focusInstances.length - 1];
    if (focusInstance && !references.has(focusInstance._id)) {
        return;
    }

    event.preventDefault();
    event.stopPropagation();
}

document.addEventListener('keyup', event => {
    if (!isTorrentSelectionDelete(event) && shouldIgnoreKeyPress(event)) {
        return;
    }

    const key = getKey(event);

    const references = supportedEvents.get(key);
    if (!references) {
        return;
    }

    references.forEach(dotNetObjectReference => {
        const focusInstance = focusInstances[focusInstances.length - 1];
        if (focusInstance && dotNetObjectReference._id != focusInstance._id) {
            return;
        }
        dotNetObjectReference.invokeMethodAsync('HandleKeyPressEvent', {
            key: event.key,
            code: event.code,
            altKey: event.altKey,
            ctrlKey: event.ctrlKey,
            metaKey: event.metaKey,
            shiftKey: event.shiftKey,
        }).catch(error => {
            console.error("Error handling key press:", error);
        });
    });
});

window.qbt.registerKeypressEvent = (keyboardEventArgs, dotNetObjectReference) => {
    const key = getKey(keyboardEventArgs);

    const references = supportedEvents.get(key);
    if (references) {
        references.set(dotNetObjectReference._id, dotNetObjectReference);
    }
    else {
        const references = new Map();
        references.set(dotNetObjectReference._id, dotNetObjectReference);
        supportedEvents.set(key, references);
    }
}

window.qbt.unregisterKeypressEvent = (keyboardEventArgs, dotNetObjectReference) => {
    const key = getKey(keyboardEventArgs);

    const references = supportedEvents.get(key);
    if (!references) {
        return;
    }

    references.delete(dotNetObjectReference._id);
}

window.qbt.keyPressFocusInstance = dotNetObjectReference => {
    focusInstances = focusInstances.filter(instance => instance._id !== dotNetObjectReference._id);
    focusInstances.push(dotNetObjectReference);
}

window.qbt.keyPressUnFocusInstance = dotNetObjectReference => {
    focusInstances = focusInstances.filter(instance => instance._id !== dotNetObjectReference._id);
}

function isTorrentSelectionDelete(event) {
    const target = event.target;
    return event.key === 'Delete' && target instanceof HTMLInputElement
        && target.matches('.torrent-list .mud-table-cell-checkbox input[type="checkbox"]');
}

function shouldIgnoreKeyPress(event) {
    const target = event.target;
    if (!(target instanceof HTMLElement)) {
        return false;
    }

    if ((event.key === 'Enter' || event.key === ' ')
        && !event.ctrlKey && !event.shiftKey && !event.altKey && !event.metaKey
        && target.closest('button') !== null) {
        return true;
    }

    const isEditable = target.isContentEditable
        || target.closest('input, textarea, select, [contenteditable="true"]') !== null;
    if (!isEditable) {
        return false;
    }

    return !(event.key === 'Enter' && event.ctrlKey);
}

function getKey(keyboardEvent) {
    return keyboardEvent.key + (keyboardEvent.ctrlKey ? '1' : '0') + (keyboardEvent.shiftKey ? '1' : '0') + (keyboardEvent.altKey ? '1' : '0') + (keyboardEvent.metaKey ? '1' : '0') + (keyboardEvent.repeat ? '1' : '0');
}

function getKeyWithoutRepeat(keyboardEvent) {
    return keyboardEvent.key + (keyboardEvent.ctrlKey ? '1' : '0') + (keyboardEvent.shiftKey ? '1' : '0') + (keyboardEvent.altKey ? '1' : '0') + (keyboardEvent.metaKey ? '1' : '0') + '0';
}

function ensureUserScrollTracking(element) {
    if (element.dataset.qbtUserScrollTrackingEnabled === "true") {
        return;
    }

    const scrollState = {
        userIntent: false,
        resetIntentTimeout: null,
    };

    const setUserScrollIntent = () => {
        scrollState.userIntent = true;

        if (scrollState.resetIntentTimeout !== null) {
            clearTimeout(scrollState.resetIntentTimeout);
        }

        scrollState.resetIntentTimeout = window.setTimeout(() => {
            scrollState.userIntent = false;
            scrollState.resetIntentTimeout = null;
        }, 500);
    };

    const lockUserScrollPosition = () => {
        if (scrollState.userIntent) {
            element.dataset.qbtUserScrolledStatusBar = "true";
        }
    };

    element.addEventListener("wheel", setUserScrollIntent, { passive: true });
    element.addEventListener("touchstart", setUserScrollIntent, { passive: true });
    element.addEventListener("pointerdown", setUserScrollIntent, { passive: true });
    element.addEventListener("scroll", lockUserScrollPosition, { passive: true });

    element.dataset.qbtUserScrollTrackingEnabled = "true";
}

function fallbackCopyTextToClipboard(text) {
    const textArea = document.createElement("textarea");
    textArea.value = text;

    // Avoid scrolling to bottom
    textArea.style.top = "0";
    textArea.style.left = "0";
    textArea.style.position = "fixed";

    document.body.appendChild(textArea);
    textArea.focus();
    textArea.select();

    let error;
    try {
        document.execCommand('copy');
    } catch (err) {
        error = err;
    }

    document.body.removeChild(textArea);

    return new Promise((resolve, reject) => {
        if (error) {
            reject(error);
        } else {
            resolve();
        }
    })
}

function getElementBySelector(selector) {
    const identifier = selector[0];
    let element;

    if (identifier == '#') {
        element = document.getElementById(selector.substring(1));
    } else if (identifier == '.') {
        element = document.getElementsByClassName(selector.substring(1))[0];
    }

    return element;
}
