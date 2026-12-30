var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-list as an editor add-on: a live list of the objects a filter selects. With
 * columns it is a table of their properties and fields, which is how a page reports the
 * properties of other pages; with the hierarchy a child stands below its parent.
 */
webexpress.webui.EditorAddOns.register("ks-list", {
    label: kleenestar.core.EditorAddons.t("list.label"),
    description: kleenestar.core.EditorAddons.t("list.description"),
    icon: "list-check",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.filterProperty("filter.wql.hint", "Kind = \"issue\" and isOpen()"),
        kleenestar.core.EditorAddons.lookup("columns", "column", kleenestar.core.EditorAddons.t("list.columns"), kleenestar.core.EditorAddons.t("list.columns.none"),
            { multiple: true, separator: "," }),
        { name: "hierarchy", label: kleenestar.core.EditorAddons.t("list.hierarchy"), type: "switch", default: "false" },
        { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 10 }
    ],
    upgrade: (data) => kleenestar.core.EditorAddons.upgradeFilter(data),
    build: (data) => kleenestar.core.EditorAddons.el("div", {
        class: "ks-addon-list wx-kleenestar-addon-list",
        ...kleenestar.core.EditorAddons.filterAttributes(data),
        // a list saved before these settings carries none of them and looks as it did
        "data-columns": data.columns || null,
        "data-hierarchy": String(data.hierarchy) === "true" ? "true" : null,
        "data-max": data.max || 10
    }, kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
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
            const data = await addons.query({
                ...addons.filterOf(this._element),
                columns: this._element.dataset.columns,
                hierarchy: this._element.dataset.hierarchy === "true" ? "1" : "",
                max
            });
            const items = data.items || [];

            if (items.length === 0) {
                addons.quiet(this._element, addons.t("empty"));
                return;
            }

            // the parents a tree shows for its branches are not counted
            const rest = (data.total || 0) - items.filter((x) => !x.context).length;
            const more = rest > 0 ? [addons.more((data.truncated ? "≥ " : "") + rest)] : [];

            if (Array.isArray(data.columns) && data.columns.length > 0) {
                this._element.replaceChildren(this._table(data.columns, items), ...more);
                return;
            }

            const rows = items.map((item) => addons.row(item,
                addons.icon(item),
                addons.el("a", { href: item.uri, class: "ks-addon-row-title" },
                    addons.el("span", { class: "ks-addon-key" }, item.key), " ", item.summary),
                addons.el("span", { class: "ks-addon-row-meta" }, [item.workspace, addons.date(item.updated)].filter(Boolean).join(" · ")),
                addons.chip(item.state)));

            this._element.replaceChildren(addons.el("ul", { class: "ks-addon-rows" }, ...rows), ...more);
        } catch (error) {
            addons.quiet(this._element, error && error.reason ? error.reason : addons.t("error"));
        }
    }

    /**
     * Builds the table of the objects and the columns the author chose.
     * @param {Array<object>} columns - The columns ({ name, label, unknown }).
     * @param {Array<object>} items - The objects, each with a cell per column.
     * @returns {HTMLElement} The table, in a frame that scrolls where it is wider than the page.
     */
    _table(columns, items) {
        const addons = kleenestar.core.EditorAddons;
        const head = addons.el("tr", {},
            addons.el("th", { scope: "col" }, addons.t("list.title")),
            ...columns.map((column) => addons.el("th", {
                scope: "col",
                class: column.unknown ? "ks-addon-missing" : null
            }, column.label, column.unknown ? addons.el("span", { class: "ks-addon-quiet" }, " (" + addons.t("list.unknown") + ")") : null)));

        const rows = items.map((item) => {
            const title = addons.el("th", { scope: "row", class: "ks-addon-table-title" },
                addons.icon(item), " ", addons.el("a", { href: item.uri }, item.summary || item.key));

            addons.indent(title, item.depth);

            return addons.el("tr", { class: item.context ? "ks-addon-context" : null }, title,
                ...(item.cells || []).map((cell) => this._cell(cell)));
        });

        return addons.el("div", { class: "ks-addon-table-wrap" },
            addons.el("table", { class: "ks-addon-table" }, addons.el("thead", {}, head), addons.el("tbody", {}, ...rows)));
    }

    /**
     * Builds the cell of a column.
     * @param {object|null} cell - What the column shows ({ text, date, links, tone }), or null.
     * @returns {HTMLElement} The cell.
     */
    _cell(cell) {
        const addons = kleenestar.core.EditorAddons;

        if (!cell) {
            return addons.el("td", {});
        }

        if (cell.links) {
            return addons.el("td", {}, ...cell.links.flatMap((link, index) => [
                index > 0 ? ", " : null,
                link.uri ? addons.el("a", { href: link.uri }, link.summary || link.key) : link.summary || link.key
            ]));
        }

        if (cell.tone) {
            return addons.el("td", {}, addons.chip({ label: cell.text, tone: cell.tone }));
        }

        return addons.el("td", {}, cell.date ? addons.date(cell.date) : cell.text);
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-list", kleenestar.core.ListAddonCtrl);
