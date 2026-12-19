var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * The export menu of an object overview (ObjectTableExportControl): a dropdown whose entries
 * download the rows of the view as CSV or as an Excel workbook. The menu sits in the footer the
 * table and the list of a view share, so it exports the one that is shown: its query - search,
 * advanced search, chips, hierarchy path and order - lives in the browser and is read on the
 * click. The file always comes from the table's endpoint (export=csv or export=xlsx), with the
 * columns of the user's table layout, since a list has no columns of its own; the table's
 * service address also carries the tab of an insight. The entries are drawn by the framework's
 * dropdown controller, possibly after this one starts, so the click is caught on the host; the
 * entry gets the download attribute, so the browser saves the answer and the page stays.
 */
kleenestar.core.TableExportCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Listens for clicks on the entries of the menu.
     * @param {HTMLElement} element - The host of the menu.
     */
    constructor(element) {
        super(element);
        this._host = element;
        this._fallback = {};

        // capture, so the address is in place before the link is followed
        element.addEventListener("click", (event) => this._complete(event), true);
    }

    /**
     * Writes the address of the current query into the clicked entry before the browser
     * follows it.
     * @param {MouseEvent} event - The click.
     */
    _complete(event) {
        const link = event.target instanceof Element ? event.target.closest("a[href]") : null;
        const format = link && this._host.contains(link) ? this._format(link) : null;

        if (!format) {
            return;
        }

        // the first click keeps the rendered address as the fallback of the format
        this._fallback[format] ??= link.getAttribute("href");

        const uri = this._address(format) || this._fallback[format];

        if (uri) {
            link.setAttribute("href", uri);
            link.setAttribute("download", "");
        }
    }

    /**
     * Reads the format an entry asks for from its address.
     * @param {HTMLAnchorElement} link - The entry.
     * @returns {string|null} csv, xlsx or null for a link that exports nothing.
     */
    _format(link) {
        try {
            return new URL(link.getAttribute("href"), document.baseURI).searchParams.get("export") || null;
        } catch {
            return null;
        }
    }

    /**
     * Builds the export address from the query of the view that is shown: the list's when the
     * list is visible, else the table's.
     * @param {string} format - csv or xlsx.
     * @returns {string|null} The address, or null without a table.
     */
    _address(format) {
        const { table, list } = this._views();
        const service = table && table._service;

        if (!service || typeof service._buildUrl !== "function") {
            return null;
        }

        const source = list && this._visible(list._element) && !this._visible(table._element) ? list : table;
        const store = source._store || source._queryStore;
        const state = store && typeof store.getState === "function" ? store.getState() : {};
        const params = source === list
            ? webexpress.webapp.listModel.queryParams(state)
            : webexpress.webapp.tableModel.queryParams(state);

        // the export holds every row, so the page is no part of its query
        delete params.page;
        delete params.pageSize;
        params.export = format;

        return service._buildUrl(params);
    }

    /**
     * Finds the table and the list of the view the menu sits in: the nearest ancestor that
     * holds one of them, so a pane of a tab never exports the view of another pane. The
     * controllers are recognized by their class, because the framework takes the marker
     * classes off the elements it adopts.
     * @returns {{table: object|null, list: object|null}} The controllers.
     */
    _views() {
        const controller = webexpress.webui.Controller;
        const TableCtrl = webexpress.webapp.TableCtrl;
        const ListCtrl = webexpress.webapp.ListCtrl;

        for (let node = this._host.parentElement; node; node = node.parentElement) {
            let table = null;
            let list = null;

            for (const element of node.querySelectorAll("*")) {
                const instance = controller.getInstanceByElement(element);

                if (!table && TableCtrl && instance instanceof TableCtrl) {
                    table = instance;
                } else if (!list && ListCtrl && instance instanceof ListCtrl) {
                    list = instance;
                }
            }

            if (table || list) {
                return { table, list };
            }
        }

        return { table: null, list: null };
    }

    /**
     * Tells whether an element is shown.
     * @param {HTMLElement} element - The element.
     * @returns {boolean} True when it is rendered.
     */
    _visible(element) {
        if (!element) {
            return false;
        }

        return typeof element.checkVisibility === "function"
            ? element.checkVisibility()
            : element.getClientRects().length > 0;
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-table-export", kleenestar.core.TableExportCtrl);
