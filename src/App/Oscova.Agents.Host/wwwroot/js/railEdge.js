// Opens and closes the desktop navigation rail from its edge, by click, drag or arrow key.
// Listens on the document because every page renders its own shell.
(() => {
    const html = document.documentElement;
    const STORAGE_KEY = "oscova.navigation.expanded";
    // Dragging past this point opens the rail. Its open width depends on the language.
    const DRAG_OPEN_AT = 100;
    let drag;

    const findEdge = event => event.target.closest?.("[data-rail-edge]");
    const isOpen = () => html.hasAttribute("data-rail-open");
    const setOpen = (edge, open) => {
        html.toggleAttribute("data-rail-open", open);
        edge.setAttribute("aria-expanded", String(open));
        try {
            if (open) { localStorage.setItem(STORAGE_KEY, "1"); }
            else { localStorage.removeItem(STORAGE_KEY); }
        } catch {
            // Storage can be unavailable in private browsing or locked-down browsers.
        }
    };

    document.addEventListener("pointerdown", event => {
        const edge = findEdge(event);
        if (!edge || event.button !== 0) { return; }
        drag = { edge, x: event.clientX, moved: false };
        edge.setPointerCapture(event.pointerId);
    });
    document.addEventListener("pointermove", event => {
        if (!drag) { return; }
        drag.moved ||= Math.abs(event.clientX - drag.x) > 4;
        if (!drag.moved) { return; }
        const x = html.dir === "rtl" ? innerWidth - event.clientX : event.clientX;
        setOpen(drag.edge, x > DRAG_OPEN_AT);
    });
    document.addEventListener("pointercancel", () => { drag = undefined; });
    // Click follows pointerup and also covers Enter and Space, so a finished drag is ignored here.
    document.addEventListener("click", event => {
        const edge = findEdge(event);
        if (edge && !drag?.moved) { setOpen(edge, !isOpen()); }
        drag = undefined;
    });
    document.addEventListener("keydown", event => {
        const edge = findEdge(event);
        if (!edge || (event.key !== "ArrowLeft" && event.key !== "ArrowRight")) { return; }
        setOpen(edge, (event.key === "ArrowRight") !== (html.dir === "rtl"));
        event.preventDefault();
    });
    // Each page renders a new edge, so refresh its state before assistive technology reads it.
    document.addEventListener("focusin", event => findEdge(event)?.setAttribute("aria-expanded", String(isOpen())));
})();
