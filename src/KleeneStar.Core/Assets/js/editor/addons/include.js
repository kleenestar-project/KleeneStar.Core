var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-include as an editor add-on: the content of a document or a blog post, which the
 * author looks for and picks, within this page. The content is read anew for every reader
 * (EditorInclude), so it is as current as the page it comes from and shows nobody more than that
 * page does.
 */
webexpress.webui.EditorAddOns.register("ks-include", {
    label: kleenestar.core.EditorAddons.t("include.label"),
    description: kleenestar.core.EditorAddons.t("include.description"),
    icon: "file-import",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [kleenestar.core.EditorAddons.lookup("key", "page", kleenestar.core.EditorAddons.t("include.key"), kleenestar.core.EditorAddons.t("object.search"))],
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-include wx-kleenestar-addon-include", "data-key": data.key || "" },
        kleenestar.core.EditorAddons.note(data.key ? kleenestar.core.EditorAddons.t("loading") : kleenestar.core.EditorAddons.t("include.nokey")))
});

/**
 * The content of another page. It is drawn by the reading view of the framework, so the add-ons
 * it holds come to life too, this one among them: every page shown names itself on its element
 * (data-ks-page), which is how the next one tells the server the pages around it.
 */
kleenestar.core.IncludeAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._content = null;
        this._destroyed = false;
        this._load();
    }

    /**
     * Reads the page and draws its content.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const key = (this._element.dataset.key || "").trim();

        if (!key) {
            addons.quiet(this._element, addons.t("include.nokey"));
            return;
        }

        try {
            const data = await addons.query({ key, page: addons.currentObject(), around: this._around().join(",") }, addons.INCLUDE_META_NAME);

            if (!this._destroyed) {
                this._draw(data, key);
            }
        } catch {
            addons.quiet(this._element, addons.t("error"));
        }
    }

    /**
     * Returns the ids of the pages this one is shown in, the outermost first; the page itself,
     * which the reader has opened, is not among them.
     * @returns {Array<string>} The ids.
     */
    _around() {
        const ids = [];

        for (let host = this._element.parentElement?.closest("[data-ks-page]"); host; host = host.parentElement?.closest("[data-ks-page]")) {
            ids.unshift(host.dataset.ksPage);
        }

        return ids;
    }

    /**
     * Draws the content of the page, or tells why it is not shown.
     * @param {object} data - The answer ({ state, id, key, summary, uri, document }).
     * @param {string} key - The key the document stores.
     */
    _draw(data, key) {
        const addons = kleenestar.core.EditorAddons;

        if (data.state === "missing") {
            // told like a reference to an object that is not there: by its key alone
            this._element.replaceChildren(addons.el("span", { class: "ks-addon-object ks-addon-missing", title: addons.t("notfound") }, key),
                " ", addons.note(addons.t("notfound")));
            return;
        }

        if (data.state !== "shown" || !data.document) {
            const reason = data.state === "shown" ? "empty" : data.state;

            this._element.replaceChildren(addons.el("a", { href: data.uri }, data.summary || data.key), " ",
                addons.note(addons.t("include." + reason)));
            return;
        }

        const host = addons.el("div", {});

        // named before the content is drawn, because the pages within it look for it at once
        this._element.dataset.ksPage = data.id;
        this._element.replaceChildren(host);
        this._content = new webexpress.webui.ContentCtrl(host);
        this._content.value = data.document;

        // a table of contents that is meant for its own page alone (toc.js)
        host.querySelectorAll(".wx-document-toc[data-hide-included]").forEach((x) => (x.closest(".wx-content-addon") || x).remove());

        // the numbering of headings counts through the page it stands on, not into another one
        host.querySelectorAll(".wx-document-toc[data-numbered]").forEach((x) => x.removeAttribute("data-numbered"));
    }

    /**
     * Releases the content together with the add-on.
     */
    destroy() {
        this._destroyed = true;
        this._content?.destroy();
        super.destroy();
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-include", kleenestar.core.IncludeAddonCtrl);
