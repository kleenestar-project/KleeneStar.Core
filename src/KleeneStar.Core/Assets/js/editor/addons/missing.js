var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Shows the picture or the formula of an add-on whose plugin is not installed or not active.
 *
 * A document stores the name and the settings of an add-on, and only its plugin can draw it: one the
 * registry does not know is drawn as nothing. An add-on that keeps its picture as a file of the
 * installation stores the path as its setting image, and the file outlives the plugin. Such an add-on
 * is shown by that picture, placed by its settings alt, width and align. One that keeps a formula as its
 * setting latex is shown by that LaTeX as it was written, on a line of its own or within the text. The
 * document is not touched, so the add-on is itself again as soon as its plugin is back.
 *
 * No plugin is named here; what counts are the settings (kleenestar.editoraddons.md).
 */
kleenestar.core.MissingAddons = new class {
    /**
     * The block add-ons with a picture or a formula, in the reading view and in the editor.
     */
    BLOCK = ".wx-content-addon[data-image], .wx-addon-frame[data-image], .wx-content-addon[data-latex], .wx-addon-frame[data-latex]";

    /**
     * The add-ons with a formula within a text, in the reading view and in the editor.
     */
    INLINE = ".wx-content-inline[data-latex], .wx-addon-inline-frame[data-latex]";

    /**
     * How many pixels of the file stand for one of the page; the files are kept sharp for dense screens.
     */
    SCALE = 2;

    /**
     * Watches the page: the editor draws an add-on anew with every change of the text around it.
     */
    constructor() {
        new MutationObserver(() => this._update()).observe(document.documentElement, { childList: true, subtree: true });
    }

    /**
     * Fills the add-ons nobody has drawn.
     */
    _update() {
        for (const addon of document.querySelectorAll(`${this.BLOCK}, ${this.INLINE}`)) {
            // the reading view drops the frame the editor draws around the body of a block
            const body = addon.classList.contains("wx-content-addon")
                ? addon
                : Array.from(addon.children).find((x) => x.classList.contains("wx-addon-body-widget"));

            if (body?.childNodes.length === 0 && !webexpress.webui.EditorAddOns.get(addon.dataset.addonId)) {
                if (addon.dataset.image) {
                    this._show(body, addon.dataset);
                } else if (addon.dataset.latex?.trim()) {
                    this._write(body, addon.dataset, addon.matches(this.INLINE));
                }
            }
        }
    }

    /**
     * Shows the picture of an add-on.
     * @param {HTMLElement} body - The empty element the add-on would be drawn in.
     * @param {DOMStringMap} settings - The settings of the add-on.
     */
    _show(body, settings) {
        // a document may come from anywhere: only a path of this installation is read. A browser drops
        // tabs and line breaks from an address, so "/<tab>/host" would be another host
        if (!/^\/(?![/\\])[^\t\n\r]*$/.test(settings.image)) {
            return;
        }

        const addons = kleenestar.core.EditorAddons;
        const picture = addons.el("img", { src: settings.image, alt: (settings.alt || "").trim() || addons.t("missing.alt") });

        picture.addEventListener("load", () => {
            // a share of the line is the width of the block, which the framework sets
            if (!settings.width) {
                picture.width = Math.max(1, Math.round(picture.naturalWidth / this.SCALE));
            }
        });
        picture.addEventListener("error", () => addons.quiet(body, addons.t("missing.gone")));

        body.appendChild(addons.el("div", {
            class: "ks-addon-picture",
            "data-width": settings.width || null,
            "data-align": settings.align || null
        }, picture));
    }

    /**
     * Writes the formula of an add-on as its LaTeX, a block with the number beside it.
     * @param {HTMLElement} body - The empty element the add-on would be drawn in.
     * @param {DOMStringMap} settings - The settings of the add-on.
     * @param {boolean} inline - Whether the add-on stands within a text.
     */
    _write(body, settings, inline) {
        const { el } = kleenestar.core.EditorAddons;
        const latex = el("code", { class: "ks-addon-latex" }, settings.latex.trim());
        const number = settings.tag?.trim();

        body.appendChild(inline ? latex : el("div", { class: "ks-addon-formula", "data-align": settings.align || null },
            latex, number ? el("span", {}, `(${number})`) : null));
    }
};
