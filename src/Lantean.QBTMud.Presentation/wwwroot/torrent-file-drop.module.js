export function initialize(input, overlay) {
    const controller = new AbortController();
    const options = { capture: true, signal: controller.signal };
    let dragTarget;
    let busy = false;

    function resetOverlay() {
        overlay.hidden = true;
        dragTarget = null;
    }

    function canDrop() {
        return !busy && input.isConnected && !document.querySelector(".mud-dialog-container");
    }

    function onDrag(event) {
        if (!event.dataTransfer?.types.includes("Files")) {
            return;
        }

        event.preventDefault();
        const allowed = canDrop();
        event.dataTransfer.dropEffect = allowed ? "copy" : "none";
        overlay.hidden = !allowed;
        dragTarget = event.target;
    }

    function onDragLeave(event) {
        if (event.target === dragTarget) {
            resetOverlay();
        }
    }

    function onDrop(event) {
        resetOverlay();
        if (!event.dataTransfer?.types.includes("Files")) {
            return;
        }

        event.preventDefault();
        if (!canDrop() || event.dataTransfer.files.length === 0) {
            return;
        }

        busy = true;
        input.files = event.dataTransfer.files;
        input.dispatchEvent(new Event("change", { bubbles: true }));
    }

    window.addEventListener("dragenter", onDrag, options);
    window.addEventListener("dragover", onDrag, options);
    window.addEventListener("dragleave", onDragLeave, options);
    window.addEventListener("drop", onDrop, options);
    window.addEventListener("blur", resetOverlay, options);

    return {
        reset() {
            input.value = "";
            busy = false;
        },
        dispose() {
            controller.abort();
        }
    };
}
