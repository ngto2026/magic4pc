(() => {
    const OK = 13;
    const scrollUp = 0x10001;
    const scrollDown = 0x10002;
    const suppressSyntheticClickMs = 200;
    const surfaceId = 'magic4pc-remote-surface';
    let send = () => {};
    let settingsOpen = () => false;
    let pointerVisible = false;
    let mouseHeld = false;
    let keyHeld = false;
    let releaseTimer = null;
    let mouseReleasedAt = -Infinity;
    let keyReleasedAt = -Infinity;
    let lastWheelEvent = null;

    function onRemoteSurface(event) {
        const surface = document.getElementById(surfaceId);
        const video = document.getElementById('vidElem');
        return !settingsOpen() && (event.target === surface || event.target === video);
    }

    function releaseClick() {
        if (releaseTimer !== null) {
            clearTimeout(releaseTimer);
            releaseTimer = null;
            send(OK, false);
        }
    }

    document.addEventListener('cursorStateChange', event => {
        pointerVisible = !!event.detail.visibility;
    });

    document.addEventListener('mousedown', event => {
        if (event.button !== 0 || !onRemoteSurface(event) || keyHeld || mouseHeld)
            return;
        releaseClick();
        mouseHeld = true;
        send(OK, true);
    }, true);

    document.addEventListener('mouseup', event => {
        if (event.button !== 0 || !mouseHeld)
            return;
        mouseHeld = false;
        mouseReleasedAt = Date.now();
        send(OK, false);
    }, true);

    document.addEventListener('click', event => {
        if (event.button !== 0 || !onRemoteSurface(event) || keyHeld || mouseHeld ||
            Date.now() - Math.max(mouseReleasedAt, keyReleasedAt) < suppressSyntheticClickMs)
            return;
        releaseClick();
        send(OK, true);
        releaseTimer = setTimeout(releaseClick, 45);
    }, true);

    function forwardWheel(event) {
        if (!onRemoteSurface(event))
            return;

        const delta = event.deltaY ?? -(event.wheelDeltaY ?? event.wheelDelta);
        if (!Number.isFinite(delta) || delta === 0)
            return;

        event.preventDefault();
        const code = delta < 0 ? scrollUp : scrollDown;
        const now = Date.now();
        // Chromium can emit both event types for one physical step.
        if (lastWheelEvent && event.type !== lastWheelEvent.type && code === lastWheelEvent.code &&
            now - lastWheelEvent.time < 16)
            return;

        lastWheelEvent = {type: event.type, code, time: now};
        send(code, true);
    }

    document.addEventListener('wheel', forwardWheel, {capture: true, passive: false});
    document.addEventListener('mousewheel', forwardWheel, {capture: true, passive: false});

    function releaseHeldButtons() {
        if (mouseHeld || keyHeld)
            send(OK, false);
        mouseHeld = false;
        keyHeld = false;
        releaseClick();
    }

    window.addEventListener('blur', releaseHeldButtons);
    document.addEventListener('visibilitychange', () => {
        if (document.hidden)
            releaseHeldButtons();
    });

    function isSettingsControl(element) {
        return element instanceof Element &&
            element.closest('button, a, input, select, textarea, [role="button"], [role="dialog"]');
    }

    window.magic4pcConfirm = {
        attach(callback, isSettingsOpen) {
            send = callback;
            settingsOpen = isSettingsOpen;
        },
        forwardKey(event, isDown) {
            if (event.keyCode !== OK)
                return true;

            if (!isDown && keyHeld) {
                keyHeld = false;
                keyReleasedAt = Date.now();
                send(OK, false);
            } else if (isDown && !keyHeld && !event.repeat && !pointerVisible && !mouseHeld &&
                !settingsOpen() && !isSettingsControl(event.target) && !isSettingsControl(document.activeElement)) {
                releaseClick();
                keyHeld = true;
                send(OK, true);
            }
            return false;
        }
    };
})();
