var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * The relation administration of a class with a search box and a quickfilter bar, like the other
 * class structure pages. The framework's search and quickbar binds call search() and filter();
 * both read the types again with the term as q and the quickfilters as f, which the relation
 * types endpoint applies. While the rows are narrowed they cannot be reordered, because an order
 * written from a part of the catalog would rank the hidden types arbitrarily.
 */
kleenestar.core.RelationEditorCtrl = class extends webexpress.webapp.RelationEditorCtrl {
    /**
     * Applies the term of the bound search box.
     * @param {string} term The searched text; empty shows every type again.
     */
    search(term) {
        this._term = String(term || "").trim();
        this._load();
    }

    /**
     * Applies the selection of the bound quickfilter bar.
     * @param {string} filters The active quickfilters, comma separated.
     */
    filter(filters) {
        this._filters = String(filters || "");
        this._load();
    }

    /**
     * Tells whether a search or a quickfilter narrows the rows.
     * @returns {boolean} True while the table shows a part of the catalog.
     */
    get _narrowed() {
        return !!this._term || !!this._filters;
    }

    /**
     * Loads the types with the class, the search term and the quickfilters. A later load wins:
     * the answer of an earlier one that arrives after it is dropped.
     * @returns {Promise<void>} Resolves when the load completed.
     */
    async _load() {
        if (!this._service) {
            return;
        }

        const params = {};
        if (this._class) { params.class = this._class; }
        if (this._term) { params.q = this._term; }
        if (this._filters) { params.f = this._filters; }

        const sequence = this._sequence = (this._sequence || 0) + 1;
        this._element.classList.toggle("ks-relation-editor-narrowed", this._narrowed);

        const result = await this._service.query(params);

        if (sequence !== this._sequence) {
            return;
        }

        if (!result.ok) {
            if (result.error.kind !== "abort") {
                console.warn("kleenestar.core.RelationEditorCtrl: load failed", webexpress.webapp.ServiceResult.describe(result));
            }
            return;
        }

        this.setState(webexpress.webapp.relationEditorModel.normalizeResult(result.data));
    }

    /**
     * Refuses to start a reorder while the rows are narrowed.
     * @param {DragEvent} e The drag start event.
     */
    _onDragStart(e) {
        if (this._narrowed) {
            e.preventDefault();
            return;
        }

        super._onDragStart(e);
    }
};

// register the class in the controller registry
webexpress.webui.Controller.registerClass("wx-kleenestar-relation-editor", kleenestar.core.RelationEditorCtrl);
