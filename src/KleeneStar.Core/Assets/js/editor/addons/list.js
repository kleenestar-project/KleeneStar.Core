var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-list as an editor add-on: a live list of the objects a filter selects. With
 * columns it is a table of their properties and fields, which is how a page reports the
 * properties of other pages; with the hierarchy a child stands below its parent. As tiles the
 * objects stand side by side, each with its picture and its text or the chosen columns.
 */
webexpress.webui.EditorAddOns.register("ks-list", {
    label: kleenestar.core.EditorAddons.t("list.label"),
    description: kleenestar.core.EditorAddons.t("list.description"),
    icon: "list-check",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.filterProperty(),
        kleenestar.core.EditorAddons.lookup("columns", "column", kleenestar.core.EditorAddons.t("list.columns"), kleenestar.core.EditorAddons.t("list.columns.none"),
            { multiple: true, separator: "," }),
        { name: "hierarchy", label: kleenestar.core.EditorAddons.t("list.hierarchy"), type: "switch", default: "false" },
        kleenestar.core.EditorAddons.layoutProperty(),
        { name: "max", label: kleenestar.core.EditorAddons.t("filter.max"), type: "number", default: 10 }
    ],
    upgrade: (data) => kleenestar.core.EditorAddons.upgradeFilter(data),
    build: (data) => kleenestar.core.EditorAddons.el("div", {
        class: "ks-addon-list wx-kleenestar-addon-list",
        ...kleenestar.core.EditorAddons.filterAttributes(data),
        // a list saved before these settings carries none of them and looks as it did
        "data-columns": data.columns || null,
        "data-hierarchy": String(data.hierarchy) === "true" ? "true" : null,
        ...kleenestar.core.EditorAddons.layoutAttributes(data),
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
        const tiles = addons.showsTiles(this._element);

        try {
            const data = await addons.query({
                ...addons.filterOf(this._element),
                columns: this._element.dataset.columns,
                hierarchy: this._element.dataset.hierarchy === "true" ? "1" : "",
                tiles: tiles ? "1" : "",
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

            const columns = Array.isArray(data.columns) ? data.columns : [];

            if (tiles) {
                this._element.replaceChildren(this._tiles(columns, items), ...more);
                return;
            }

            if (columns.length > 0) {
                this._element.replaceChildren(this._table(columns, items), ...more);
                return;
            }

            const rows = items.map((item) => addons.row(item,
                addons.icon(item),
                addons.el("a", { href: item.uri, class: "ks-addon-row-title" },
                    addons.el("span", { class: "ks-addon-key" }, item.key), " ", item.summary),
                addons.el("span", { class: "ks-addon-row-meta" }, addons.meta(item)),
                addons.chip(item.state)));

            this._element.replaceChildren(addons.el("ul", { class: "ks-addon-rows" }, ...rows), ...more);
        } catch (error) {
            addons.quiet(this._element, error && error.reason ? error.reason : addons.t("error"));
        }
    }

    /**
     * Builds the tiles of the objects. The columns the author chose stand in place of the text,
     * the key and the state; one without a value is left out.
     * @param {Array<object>} columns - The columns ({ name, label, unknown }), none for the
     *     description.
     * @param {Array<object>} items - The objects, each with a cell per column.
     * @returns {HTMLElement} The tiles.
     */
    _tiles(columns, items) {
        const addons = kleenestar.core.EditorAddons;

        if (columns.length === 0) {
            return addons.tiles(items, (item) => ({ above: addons.el("span", { class: "ks-addon-key" }, item.key), state: item.state, meta: addons.meta(item) }));
        }

        return addons.tiles(items, (item) => ({
            text: null,
            cells: columns
                .map((column, index) => [column.label, column.unknown ? [addons.note(addons.t("list.unknown"))] : this._content(item.cells?.[index])])
                .filter(([, content]) => content.length > 0)
        }));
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
                ...(item.cells || []).map((cell) => addons.el("td", {}, ...this._content(cell))));
        });

        return addons.el("div", { class: "ks-addon-table-wrap" },
            addons.el("table", { class: "ks-addon-table" }, addons.el("thead", {}, head), addons.el("tbody", {}, ...rows)));
    }

    /**
     * Builds what a column shows of an object.
     * @param {object|null} cell - What the column shows ({ text, date, links, tone }), or null.
     * @returns {Array<Node|string|null>} The content, empty for none.
     */
    _content(cell) {
        const addons = kleenestar.core.EditorAddons;

        if (!cell) {
            return [];
        }

        if (cell.links) {
            return cell.links.flatMap((link, index) => [
                index > 0 ? ", " : null,
                link.uri ? addons.el("a", { href: link.uri }, link.summary || link.key) : link.summary || link.key
            ]);
        }

        if (cell.tone) {
            return [addons.chip({ label: cell.text, tone: cell.tone })];
        }

        return [cell.date ? addons.date(cell.date) : cell.text];
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-list", kleenestar.core.ListAddonCtrl);
