var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-history as an editor add-on: when the page was changed last, the table of its
 * changes or who made them. It tells that something was changed, never what.
 */
webexpress.webui.EditorAddOns.register("ks-history", {
    label: kleenestar.core.EditorAddons.t("history.label"),
    description: kleenestar.core.EditorAddons.t("history.description"),
    icon: "clock-rotate-left",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        {
            name: "view", label: kleenestar.core.EditorAddons.t("history.view"), type: "select", default: "changes",
            options: ["latest", "changes", "contributors"].map((value) => ({ value, label: kleenestar.core.EditorAddons.t("history.view." + value) }))
        },
        { name: "max", label: kleenestar.core.EditorAddons.t("history.max"), type: "number", default: 10 }
    ],
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-history wx-kleenestar-addon-history", "data-view": data.view || "changes", "data-max": data.max || 10 },
        kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The history of the page the add-on stands on.
 */
kleenestar.core.HistoryAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._load();
    }

    /**
     * Reads the history and draws the view the author chose.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const object = addons.currentObject(this._element);
        const view = this._element.dataset.view || "changes";

        if (!object) {
            addons.quiet(this._element, addons.t("history.unsaved"));
            return;
        }

        try {
            const data = await addons.query({
                object,
                view: view === "contributors" ? view : "",
                max: view === "latest" ? 1 : addons.number(this._element.dataset.max, 10, 100)
            }, addons.HISTORY_META_NAME);
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("history.none"));
                return;
            }

            this._element.replaceChildren(view === "latest"
                ? this._latest(items[0])
                : view === "contributors" ? this._contributors(items) : this._changes(items));
        } catch (error) {
            addons.quiet(this._element, addons.t(error?.status === 404 ? "history.refused" : "error"));
        }
    }

    /**
     * Builds the sentence telling the last change.
     * @param {object} item - The change.
     * @returns {HTMLElement} The sentence.
     */
    _latest(item) {
        const addons = kleenestar.core.EditorAddons;

        return addons.el("p", { class: "ks-addon-history-latest" },
            addons.t("history.latest").replace("{0}", addons.moment(item.date)).replace("{1}", () => item.author));
    }

    /**
     * Builds the table of the changes. The column of the comments is there only when a change
     * carries one.
     * @param {Array<object>} items - The changes, the last one first.
     * @returns {HTMLElement} The table.
     */
    _changes(items) {
        const addons = kleenestar.core.EditorAddons;
        const commented = items.some((x) => x.message);

        return addons.table(
            [addons.t("history.number"), addons.t("history.date"), addons.t("history.author"), addons.t("history.type"),
                ...(commented ? [addons.t("history.comment")] : [])],
            items.map((x) => [String(x.number), addons.moment(x.date), x.author, addons.chip({ label: x.type, tone: x.tone }),
                ...(commented ? [x.message] : [])]));
    }

    /**
     * Builds the table of the people.
     * @param {Array<object>} items - The people, the one with the most changes first.
     * @returns {HTMLElement} The table.
     */
    _contributors(items) {
        const addons = kleenestar.core.EditorAddons;

        return addons.table(
            [addons.t("history.name"), addons.t("history.changes"), addons.t("history.last")],
            items.map((x) => [x.name, String(x.changes), addons.moment(x.last)]));
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-history", kleenestar.core.HistoryAddonCtrl);
