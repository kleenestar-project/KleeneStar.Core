var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-list as an editor add-on: a live list of the objects a filter selects.
 */
webexpress.webui.EditorAddOns.register("ks-list", {
    label: kleenestar.core.EditorAddons.t("list.label"),
    description: kleenestar.core.EditorAddons.t("list.description"),
    icon: "list-check",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [...kleenestar.core.EditorAddons.filterProperties(), { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 10 }],
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-list wx-kleenestar-addon-list", ...kleenestar.core.EditorAddons.filterAttributes(data), "data-max": data.max || 10 },
        kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The live list of the objects a filter selects.
 */
kleenestar.core.ListAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._load();
    }

    /**
     * Reads the objects and draws the list.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const max = parseInt(this._element.dataset.max, 10) || 10;

        try {
            const data = await addons.query({ ...addons.filterOf(this._element), max });
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("empty"));
                return;
            }

            const rows = items.map((item) => addons.el("li", { class: "ks-addon-row" },
                addons.icon(item),
                addons.el("a", { href: item.uri, class: "ks-addon-row-title" },
                    addons.el("span", { class: "ks-addon-key" }, item.key), " ", item.summary),
                addons.el("span", { class: "ks-addon-row-meta" }, [item.workspace, addons.date(item.updated)].filter(Boolean).join(" · ")),
                addons.chip(item.state)));

            const rest = (data.total || 0) - items.length;
            const more = rest > 0
                ? [addons.el("div", { class: "ks-addon-quiet" }, addons.t("more").replace("{0}", (data.truncated ? "≥ " : "") + rest))]
                : [];

            this._element.replaceChildren(addons.el("ul", { class: "ks-addon-rows" }, ...rows), ...more);
        } catch (error) {
            addons.quiet(this._element, error && error.reason ? error.reason : addons.t("error"));
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-list", kleenestar.core.ListAddonCtrl);
