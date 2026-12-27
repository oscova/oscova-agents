{
    const dialog = document.getElementById("components-reconnect-modal");
    const title = document.getElementById("custom-reconnect-title");
    const defaultTitle = title.textContent;
    const status = document.getElementById("custom-reconnect-status");
    const countdown = document.getElementById("custom-reconnect-countdown");
    const spinner = document.getElementById("custom-reconnect-spinner");
    const retryButton = document.getElementById("custom-reconnect-retry");
    const reloadButton = document.getElementById("custom-reconnect-reload");
    let state = "hide";
    let inFlight = false;
    let previousFocus;

    function retryWhenVisible() {
        if (document.visibilityState === "visible") {
            recover();
        }
    }

    function display(nextState, secondsToNextAttempt = 0) {
        state = nextState;
        document.removeEventListener("visibilitychange", retryWhenVisible);
        if (state === "hide") {
            if (dialog.open) {
                dialog.close();
                if (previousFocus?.isConnected) {
                    previousFocus.focus();
                }
            }
            previousFocus = undefined;
            return;
        }

        if (!dialog.open) {
            previousFocus = document.activeElement;
            dialog.showModal();
        }

        // An application update restarts the server, and its monitor reloads the page once it returns.
        const update = dialog.dataset.updateMessage;
        if (update) {
            const failed = dialog.dataset.updateFailed === "true";
            title.textContent = update;
            status.hidden = false;
            status.textContent = dialog.dataset.updating;
            countdown.hidden = true;
            spinner.hidden = failed;
            retryButton.hidden = true;
            reloadButton.hidden = !failed;
            return;
        }

        const retrying = state === "retrying" && secondsToNextAttempt > 0;
        const connecting = state === "show" || state === "retrying";
        title.textContent = connecting ? dialog.dataset.connecting : defaultTitle;
        status.hidden = connecting;
        const action = state === "failed" ? retryButton
            : state === "rejected" ? reloadButton : null;
        const wasAvailable = action && !action.hidden && !action.disabled;

        status.textContent = state === "failed" ? dialog.dataset.failed
            : state === "rejected" ? dialog.dataset.expired
                : "";
        countdown.hidden = !retrying;
        countdown.textContent = retrying
            ? dialog.dataset.countdown.replace("{0}", secondsToNextAttempt)
            : "";
        spinner.hidden = !connecting;
        retryButton.hidden = action !== retryButton;
        reloadButton.hidden = action !== reloadButton;
        retryButton.disabled = inFlight;

        if (state === "failed") {
            document.addEventListener("visibilitychange", retryWhenVisible);
        }
        if (action && !inFlight && (!wasAvailable || !dialog.contains(document.activeElement))) {
            action.focus();
        }
    }

    async function recover() {
        if (inFlight) {
            return;
        }

        inFlight = true;
        display("show");
        try {
            // A lost circuit can still be resumed after a reconnect returns false.
            const connected = await Blazor.reconnect();
            const recovered = connected || await Blazor.resumeCircuit();
            display(recovered ? "hide" : "rejected");
        } catch (error) {
            console.error("Reconnect failed", error);
            if (state !== "hide") {
                display("failed");
            }
        } finally {
            inFlight = false;
            if (state !== "hide") {
                display(state);
            }
        }
    }

    dialog.addEventListener("cancel", event => { event.preventDefault(); });
    dialog.addEventListener("oscova-update-message", () => {
        if (state !== "hide") {
            display(state);
        }
    });
    dialog.addEventListener("components-reconnect-state-changed", event => {
        // Blazor owns attempts and timing. This updates presentation only.
        display(event.detail.state, event.detail.secondsToNextAttempt);
    });
    retryButton.addEventListener("click", () => { recover(); });
    reloadButton.addEventListener("click", () => { location.reload(); });
}
