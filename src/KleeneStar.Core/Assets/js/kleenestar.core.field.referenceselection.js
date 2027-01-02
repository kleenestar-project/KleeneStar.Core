var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Keeps selected reference targets visible when the user searches for more objects, and follows
 * the fields the filter of the reference depends on: another choice there loads the objects that
 * belong to it and drops a selection that does not.
 *
 * A reference edited in place (ObjectFieldSheet) is saved on its own, and so are the fields its
 * filter depends on. Its choices follow what the object stores (data-source-values): another
 * field counts once it is saved, not while it is being edited.
 */
kleenestar.core.FieldReferenceSelectionCtrl = class extends webexpress.webapp.InputSelectionCtrl {
    /** The parameters by the names of the fields the filter depends on. */
    _sources = {};

    /** The stored values of those fields by parameter, or null where the form holds them. */
    _stored = null;

    /** The stored objects by id, named by the server whatever the filter offers. */
    _known = new Map();

    /** The values of those fields the current choices were loaded for. */
    _sourceState = "";

    /** Where the fields of the form are found. */
    _sourceRoot = null;

    /** Follows a change in the form. */
    _sourceListener = null;

    /**
     * Reloads choices when an enclosing form supplies references outside the first page.
     * @param {HTMLElement} element - The reference selection element.
     */
    constructor(element) {
        super(element);

        // the base constructor already asked once, without the fields read here
        this._known = new Map(this.options.map(item => [item.id, item]));
        this._sources = JSON.parse(element.dataset.sources || "{}");
        this._stored = element.dataset.sourceValues ? JSON.parse(element.dataset.sourceValues) : null;
        element.removeAttribute("data-sources");
        element.removeAttribute("data-source-values");
        this._followSources(element);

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
     * Keeps existing values removable when a target is deleted or excluded by the filter. A
     * stored object keeps its name; only one the reader may not read has none.
     * @param {Array<object>} items - The current readable choices returned by the server.
     */
    set options(items) {
        const offered = new Set(items.map(item => item.id));
        const missing = this.value.filter(id => !offered.has(id)).map(id => {
            if (this._known.has(id)) {
                return this._known.get(id);
            }

            const label = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id) ? "—" : id;
            return { id, label, content: webexpress.webui.Html.escape(label), disabled: true };
        });
        super.options = [...items, ...missing];
    }

    /**
     * Subscribes to the form, because the fields the filter depends on may follow this one and
     * may be filled by a service later on.
     * @param {HTMLElement} element - The reference selection element.
     */
    _followSources(element) {
        if (Object.keys(this._sources).length === 0) {
            return;
        }

        if (this._stored) {
            this._followSaves(element.parentElement);
        } else {
            this._sourceRoot = element.closest("form") || document;
            this._sourceListener = (event) => {
                if (event.target !== this._element) {
                    this._reconcileSources();
                }
            };
            this._sourceRoot.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, this._sourceListener);
            this._sourceRoot.addEventListener("change", this._sourceListener);
        }

        this._sourceState = this._readSources();
        this.receiveData("");
    }

    /**
     * Subscribes to the saves of the fields edited in place beside this one. The server refuses
     * a value there that leaves this reference outside its filter, so a save loads the choices
     * and drops nothing.
     * @param {HTMLElement} host - The field edited in place this selection is the editor of.
     */
    _followSaves(host) {
        this._sourceRoot = document;
        this._sourceListener = (event) => {
            // the host takes its editor out of the page and nobody tears it down with the host
            if (!host.isConnected) {
                this._unfollowSources();
                return;
            }

            const parameter = event.target.dataset?.sourceField;
            if (!Object.values(this._sources).includes(parameter)) {
                return;
            }

            const value = event.detail?.value;

            this._stored[parameter] = Array.isArray(value) ? value.join(";") : String(value ?? "");
            this._sourceState = this._readSources();
            this._asked = null;
            this.receiveData("");
        };
        this._sourceRoot.addEventListener(webexpress.webui.Event.SAVED_EVENT, this._sourceListener);
    }

    /**
     * Reads the fields the filter depends on.
     * @returns {string} Their values as the parameters of a request.
     */
    _readSources() {
        const values = new URLSearchParams();

        for (const [name, parameter] of Object.entries(this._sources || {})) {
            if (this._stored) {
                values.set(parameter, String(this._stored[parameter] || "").trim());
                continue;
            }

            // a selection carries its value in the input it builds, and on its host before
            const field = (this._sourceRoot || document).querySelector(`[name="${CSS.escape(name)}"]`);
            const value = field ? (field.matches("input, select, textarea") ? field.value : field.dataset.value) : "";

            values.set(parameter, String(value || "").trim());
        }

        return values.toString();
    }

    /**
     * Loads the choices for the current values of the fields the filter depends on, and asks
     * whether the selection still belongs to them.
     */
    _reconcileSources() {
        const state = this._readSources();
        if (state === this._sourceState) {
            return;
        }

        // a form that is being filled is no new choice: what the object refers to stays, even
        // when the filter no longer offers it
        const settled = [...new URLSearchParams(this._sourceState).values()].every(value => value !== "");

        this._sourceState = state;
        this._asked = null;
        this.receiveData("");

        if (settled && this.value.length > 0) {
            this._dropExcluded(state);
        }
    }

    /**
     * Drops the selected objects the filter does not offer for the values it depends on.
     * @param {string} state - The values the question is asked for.
     * @returns {Promise<void>} Resolves when the selection is settled.
     */
    async _dropExcluded(state) {
        const url = new URL(this._apiEndpoint, document.baseURI);
        const asked = [...this.value];

        url.searchParams.set(this._selectedParam, asked.join(";"));
        this._addSources(url);

        const answer = await webexpress.webapp.ServiceRegistry.request(url.toString(), { method: "GET", headers: { "Accept": "application/json" } });

        // a newer choice asks again, and without an answer the server decides on saving
        if (state !== this._sourceState || !answer.ok || !Array.isArray(answer.data?.items)) {
            return;
        }

        const offered = new Set(answer.data.items.map(item => this._mapApiItem(item).id));
        const kept = this.value.filter(id => !asked.includes(id) || offered.has(id));

        if (kept.length !== this.value.length) {
            this.value = kept;
        }
    }

    /**
     * Adds the values of the fields the filter depends on to a request.
     * @param {URL} url - The address of the request.
     */
    _addSources(url) {
        new URLSearchParams(this._sourceState || "").forEach((value, name) => url.searchParams.set(name, value));
    }

    /**
     * Stops following the fields the filter depends on.
     */
    _unfollowSources() {
        if (this._sourceRoot && this._sourceListener) {
            this._sourceRoot.removeEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, this._sourceListener);
            this._sourceRoot.removeEventListener("change", this._sourceListener);
            this._sourceRoot.removeEventListener(webexpress.webui.Event.SAVED_EVENT, this._sourceListener);
            this._sourceRoot = null;
            this._sourceListener = null;
        }
    }

    /**
     * Stops following the fields and releases the selection.
     */
    destroy() {
        this._unfollowSources();

        super.destroy();
    }

    /**
     * Supplies the selected IDs so search results can include their labels, and the values of
     * the fields the filter depends on.
     * @param {string} term - The search text.
     * @returns {string} The selection request URL.
     */
    _buildUrl(term) {
        const url = new URL(super._buildUrl(term), document.baseURI);
        this._addSources(url);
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
