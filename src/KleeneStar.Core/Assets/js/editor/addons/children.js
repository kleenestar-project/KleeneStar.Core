var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-children as an editor add-on: the pages below the page it stands on, by default
 * the ones directly below it.
 */
webexpress.webui.EditorAddOns.register("ks-children", {
    label: kleenestar.core.EditorAddons.t("children.label"),
    description: kleenestar.core.EditorAddons.t("children.description"),
    icon: "sitemap",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        {
            name: "depth", label: kleenestar.core.EditorAddons.t("children.depth"), type: "select", default: "1",
            options: [1, 2, 3, 4, 5, 6].map((depth) => ({ value: String(depth), label: String(depth) }))
        },
        kleenestar.core.EditorAddons.layoutProperty(),
        { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 50 }
    ],
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-children wx-kleenestar-addon-children", "data-depth": data?.depth || 1, ...kleenestar.core.EditorAddons.layoutAttributes(data), "data-max": data?.max || 50 },
        kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The pages below the page the add-on stands on, each level indented below the one above. As
 * tiles a page of a lower level names the one above.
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
        const parent = addons.currentObject(this._element);

        if (!parent) {
            addons.quiet(this._element, addons.t("children.unsaved"));
            return;
        }

        try {
            const data = await addons.query({
                parent,
                depth: addons.number(this._element.dataset.depth, 1, 6),
                tiles: addons.showsTiles(this._element) ? "1" : "",
                max: addons.number(this._element.dataset.max, 50, 200)
            });
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("children.none"));
                return;
            }

            this._element.replaceChildren(addons.pages(this._element, items),
                ...(data.truncated ? [addons.note(addons.t("children.truncated").replace("{0}", String(items.length)))] : []));
        } catch {
            addons.quiet(this._element, addons.t("error"));
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-children", kleenestar.core.ChildrenAddonCtrl);
