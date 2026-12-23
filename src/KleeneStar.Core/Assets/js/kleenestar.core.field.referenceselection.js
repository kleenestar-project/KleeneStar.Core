var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Keeps selected reference targets visible when the user searches for more objects.
 */
kleenestar.core.FieldReferenceSelectionCtrl = class extends webexpress.webapp.InputSelectionCtrl {
    /**
     * Reloads choices when an enclosing form supplies references outside the first page.
     * @param {HTMLElement} element - The reference selection element.
     */
    constructor(element) {
        super(element);
        element.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (event) => {
            if (event.target === element && this.value.some(id => !this.options.some(item => item.id === id))) {
                this.receiveData(this._filterInput?.value ?? "");
            }
        });
    }

    /**
     * Returns the rendered choices, including chips for stored values that are no longer offered.
     * @returns {Array<object>} The current choices.
     */
    get options() {
        return super.options;
    }

    /**
     * Keeps existing values removable when a target is deleted or excluded by the filter.
     * @param {Array<object>} items - The current readable choices returned by the server.
     */
    set options(items) {
        const offered = new Set(items.map(item => item.id));
        const missing = this.value.filter(id => !offered.has(id)).map(id => {
            const label = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id) ? "—" : id;
            return { id, label, content: webexpress.webui.Html.escape(label), disabled: true };
        });
        super.options = [...items, ...missing];
    }

    /**
     * Supplies the selected IDs so search results can include their labels.
     * @param {string} term - The search text.
     * @returns {string} The selection request URL.
     */
    _buildUrl(term) {
        const url = new URL(super._buildUrl(term), document.baseURI);
        if (this.value.length > 0) {
            url.searchParams.set("selected", this.value.join(";"));
        }
        return url.toString();
    }

    /**
     * Returns the object label as text in both the options list and the selected chip.
     * @param {object} apiItem - The target returned by the reference selection endpoint.
     * @returns {object} The selection item.
     */
    _mapApiItem(apiItem) {
        const item = super._mapApiItem(apiItem);
        item.content = webexpress.webui.Html.escape(item.label);
        return item;
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-field-reference-selection", kleenestar.core.FieldReferenceSelectionCtrl);
