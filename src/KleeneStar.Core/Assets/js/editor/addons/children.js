var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-children as an editor add-on: the pages directly below the page it stands on.
 */
webexpress.webui.EditorAddOns.register("ks-children", {
    label: kleenestar.core.EditorAddons.t("children.label"),
    description: kleenestar.core.EditorAddons.t("children.description"),
    icon: "sitemap",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    build: () => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-children wx-kleenestar-addon-children" }, kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The pages directly below the page the add-on stands on.
 */
kleenestar.core.ChildrenAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._load();
    }

    /**
     * Reads the child pages and draws them.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const parent = addons.currentObject();

        if (!parent) {
            addons.quiet(this._element, addons.t("children.unsaved"));
            return;
        }

        try {
            const data = await addons.query({ parent, max: 50 });
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("children.none"));
                return;
            }

            this._element.replaceChildren(addons.rows(items));
        } catch {
            addons.quiet(this._element, addons.t("error"));
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-children", kleenestar.core.ChildrenAddonCtrl);
