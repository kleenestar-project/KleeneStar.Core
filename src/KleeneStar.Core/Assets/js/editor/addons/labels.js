var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-labels as an editor add-on: the labels of the objects a filter selects, by default
 * those of the workspace of the page, each leading to the search for it.
 */
webexpress.webui.EditorAddOns.register("ks-labels", {
    label: kleenestar.core.EditorAddons.t("labels.label"),
    description: kleenestar.core.EditorAddons.t("labels.description"),
    icon: "tags",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.filterProperty("filter.wql.hint.own"),
        {
            name: "sort", label: kleenestar.core.EditorAddons.t("labels.sort"), type: "select", default: "name",
            options: ["name", "recent"].map((value) => ({ value, label: kleenestar.core.EditorAddons.t("labels.sort." + value) }))
        },
        { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 50 }
    ],
    upgrade: (data) => kleenestar.core.EditorAddons.upgradeFilter(data),
    build: (data) => kleenestar.core.EditorAddons.el("div", {
        class: "ks-addon-labels wx-kleenestar-addon-labels",
        ...kleenestar.core.EditorAddons.filterAttributes(data),
        "data-sort": data.sort || "name", "data-max": data.max || 50
    }, kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The labels of the selected objects. Their numbers count only what the reader may read.
 */
kleenestar.core.LabelsAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._load();
    }

    /**
     * Reads the labels and draws them.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const { workspace, wql } = addons.filterOf(this._element);
        const object = workspace || wql ? null : addons.currentObject(this._element);

        if (!workspace && !wql && !object) {
            addons.quiet(this._element, addons.t("labels.unsaved"));
            return;
        }

        try {
            const data = await addons.query({
                workspace, wql, object,
                sort: this._element.dataset.sort === "recent" ? "recent" : "",
                max: addons.number(this._element.dataset.max, 50, 200)
            }, addons.LABELS_META_NAME);
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("labels.none"));
                return;
            }

            const rest = (data.total || 0) - items.length;

            this._element.replaceChildren(
                addons.el("ul", { class: "ks-addon-label-list" }, ...items.map((item) => addons.el("li", {},
                    addons.el("a", { href: item.uri, class: "ks-addon-label" }, item.name, " ",
                        addons.el("span", { class: "ks-addon-label-count" }, item.count))))),
                ...(rest > 0 ? [addons.more(rest)] : []));
        } catch (error) {
            addons.quiet(this._element, error && error.reason ? error.reason : addons.t("error"));
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-labels", kleenestar.core.LabelsAddonCtrl);
