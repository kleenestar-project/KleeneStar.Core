var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-related as an editor add-on: the pages that belong to the page it stands on, the
 * most relevant first (EditorRelatedPages): the pages it references or is related to, the pages
 * referencing it, its neighbours in the page tree and the pages sharing its labels.
 */
webexpress.webui.EditorAddOns.register("ks-related", {
    label: kleenestar.core.EditorAddons.t("related.label"),
    description: kleenestar.core.EditorAddons.t("related.description"),
    icon: "diagram-project",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.layoutProperty(),
        { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 5 }
    ],
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-related wx-kleenestar-addon-related", ...kleenestar.core.EditorAddons.layoutAttributes(data), "data-max": data.max || 5 },
        kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The pages that belong to the page the add-on stands on.
 */
kleenestar.core.RelatedAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._load();
    }

    /**
     * Reads the related pages and draws them under the title of the add-on.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const page = addons.currentObject(this._element);
        const max = Math.min(Math.max(parseInt(this._element.dataset.max, 10) || 5, 1), 50);
        const show = (content) => this._element.replaceChildren(
            addons.el("strong", { class: "ks-addon-related-title" }, addons.t("related.label")), content);

        if (!page) {
            show(addons.note(addons.t("related.unsaved")));
            return;
        }

        try {
            const data = await addons.query({ related: page, tiles: addons.showsTiles(this._element) ? "1" : "", max });
            const items = data.items || [];

            if (items.length === 0) {
                show(addons.note(addons.t("related.none")));
                return;
            }

            show(addons.pages(this._element, items));
        } catch {
            show(addons.note(addons.t("error")));
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-related", kleenestar.core.RelatedAddonCtrl);
