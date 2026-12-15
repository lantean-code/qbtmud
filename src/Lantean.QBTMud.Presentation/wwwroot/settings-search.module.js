const focusableControl = "input:not([type=hidden]):not(:disabled), select:not(:disabled), textarea:not(:disabled), [role=combobox]:not([aria-disabled=true])";

export function initializeSearchNavigation(inputId, listId) {
    for (const id of [inputId, listId]) {
        document.getElementById(id)?.addEventListener("keydown", event => {
            const handled = event.key === "ArrowUp" || event.key === "ArrowDown" || event.key === "Enter"
                || (id === listId && event.key === " ");
            if (!event.isComposing && handled) {
                event.preventDefault();
            }
        });
    }
}

export function revealSearchOption(id, focus) {
    const option = document.getElementById(id);
    if (focus) {
        option?.focus({ preventScroll: true });
    }
    option?.scrollIntoView({ block: "nearest", inline: "nearest" });
}

export async function focusSetting(field, resultsId) {
    // MudDialog restores the opener's focus when its focus trap is disposed.
    if (!field?.isConnected || !await waitFor(() => !document.getElementById(resultsId))) {
        return false;
    }

    await nextFrame();
    if (!await waitFor(() => field.getClientRects().length > 0)) {
        return false;
    }

    const associatedControl = field.querySelector("label")?.control;
    const control = associatedControl?.matches(focusableControl)
        ? associatedControl
        : field.querySelector(focusableControl);
    const focusOptions = { preventScroll: true, focusVisible: true };
    control?.focus(focusOptions);
    if (!field.contains(document.activeElement)) {
        field.focus(focusOptions);
    }
    field.scrollIntoView({ block: "center", inline: "nearest" });
    return field.contains(document.activeElement);
}

function nextFrame() {
    return new Promise(resolve => requestAnimationFrame(resolve));
}

async function waitFor(condition) {
    const deadline = performance.now() + 1000;
    while (!condition() && performance.now() < deadline) {
        await nextFrame();
    }
    return condition();
}
