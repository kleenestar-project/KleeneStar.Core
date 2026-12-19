var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Saved searches on the global search page.
 *
 * The page's advanced search is the framework's SearchCtrl (WebControl/SavedSearchAdvancedSearch.cs),
 * which opens on the running saved search through data-wql and carries the save and share buttons
 * in its extended content. The search element belongs to the framework's controller, so this is
 * no control of its own but a singleton listening on the document.
 *
 * 1. Saving what is on screen. A dialog address is fixed when the page renders, while the query
 *    to save is whatever the user typed since. A button marked data-ks-savedsearch-carry gets the
 *    current expression appended to its dialog address on click, in the capture phase, before the
 *    framework's action handler reads the address. The expression is read from the controller,
 *    else from the change events the search emits; a basic term is saved as the WQL the basic
 *    search stands for, a match on the summary.
 *
 * 2. Showing the result. The sidebar and the headline are rendered once; after an edit, permission
 *    or delete dialog succeeds the page is reloaded, after a delete without the deleted search's id.
 *    A create answers data.created and is followed by its dialog (success action follow-uri).
 *
 * 3. Favorites in the sidebar. The own saved searches carry the star of the search menu in the
 *    header: shown on hover, kept in the warning colour for a favorite. A click marks the search
 *    at once, posts { id, favorite } to the favorite address and moves the link among the
 *    favorites (favorites first, then by name, the order the sidebar is rendered in); a refusal
 *    restores the previous state. The framework's sidebar rebuilds its links and keeps no data of
 *    its own, so the address and the own searches come from the meta tags the sidebar fragment
 *    writes (SearchSidebarSavedFragment), and the links are found by their id, ss-{id}.
 */
kleenestar.core.SavedSearch = new class {
    /**
     * The attribute marking a button that carries the current expression into its dialog; its
     * value is the query parameter the expression travels in.
     */
    CARRY_ATTRIBUTE = "data-ks-savedsearch-carry";

    /**
     * The meta tag naming the address the favorite mark is stored at.
     */
    FAVORITE_META = "kleenestar.savedsearch.favorite";

    /**
     * The meta tag listing the own saved searches as {id}:1 or {id}:0, joined by semicolons.
     */
    OWN_META = "kleenestar.savedsearch.own";

    /**
     * The expression last announced by a search host, keyed by the host.
     */
    _current = new WeakMap();

    /**
     * The favorite mark of the own saved searches, keyed by id.
     */
    _favorites = new Map();

    /**
     * Constructor
     */
    constructor() {
        // the search re-emits every change as one unified event on its host; the last one is
        // what the table shows and therefore what a save stores
        document.addEventListener(webexpress.webui.Event.CHANGE_FILTER_EVENT, (event) => {
            const host = event.target?.closest?.("[data-ks-savedsearch-host]");

            if (host && event.detail && !event.detail._fromAdvanced) {
                this._current.set(host, { value: event.detail.value || "", searchType: event.detail.searchType || "basic" });
            }
        });

        // capture phase: the address has to be rewritten before the action handler reads it
        document.addEventListener("click", (event) => {
            const button = event.target?.closest?.("[" + this.CARRY_ATTRIBUTE + "]");

            if (button) {
                this.carry(button);
            }
        }, true);

        document.addEventListener(webexpress.webui.Event.UPLOAD_SUCCESS_EVENT, (event) => this._onSuccess(event));

        // the framework builds the sidebar on DOMContentLoaded, in a listener registered before
        // this one, so the links exist once this one runs. A deferred script already finds the
        // page parsed ("interactive") while DOMContentLoaded is still to come: decorating then
        // would put the stars on the server's placeholders, which the sidebar replaces when it
        // builds - so a deferred script waits as well, as the framework's controller does
        if (document.readyState === "loading" || document.currentScript?.defer === true) {
            document.addEventListener("DOMContentLoaded", () => this.decorateSidebar());
        } else {
            this.decorateSidebar();
        }
    }

    /**
     * Adds the favorite star to the sidebar link of every own saved search.
     */
    decorateSidebar() {
        const uri = this._meta(this.FAVORITE_META);
        const own = this._meta(this.OWN_META);

        if (!uri || !own) {
            return;
        }

        this._favoriteUri = uri;

        for (const entry of own.split(";")) {
            const [id, mark] = entry.split(":");

            if (id) {
                this._favorites.set(id, mark === "1");
            }
        }

        for (const id of this._favorites.keys()) {
            const link = document.getElementById("ss-" + id);

            if (link && !link.querySelector(".ks-sidebar-favorite")) {
                link.classList.add("ks-sidebar-favorite-row");
                link.appendChild(this._createStar(id));
            }
        }
    }

    /**
     * Creates the star of a sidebar link, as the search menu draws it.
     * @param {string} id - The id of the saved search.
     * @returns {HTMLElement} The star.
     */
    _createStar(id) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "ks-sidebar-favorite btn btn-sm";
        button.dataset.item = id;
        button.appendChild(webexpress.webui.Icon.create("star"));
        this._paintStar(button, this._favorites.get(id) === true);

        // the link runs the search on a click and opens its dialog on a double click; the star
        // does neither
        for (const type of ["mousedown", "pointerdown", "dblclick"]) {
            button.addEventListener(type, (e) => e.stopPropagation());
        }
        button.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            this.toggleFavorite(id);
        });

        return button;
    }

    /**
     * Shows the favorite state on a star.
     * @param {HTMLElement} button - The star.
     * @param {boolean} on - Whether the search is a favorite.
     */
    _paintStar(button, on) {
        button.classList.toggle("active", on);
        button.title = on
            ? this._i18n("webexpress.webapp:dropdown.favorite.remove", "Remove from favorites")
            : this._i18n("webexpress.webapp:dropdown.favorite.add", "Add to favorites");
        button.setAttribute("aria-label", button.title);
        button.setAttribute("aria-pressed", on ? "true" : "false");
    }

    /**
     * Marks an own saved search as favorite or removes the mark: shows it at once, posts it and
     * restores the previous state when it is refused.
     * @param {string} id - The id of the saved search.
     * @returns {Promise<boolean>} Whether the change was stored.
     */
    async toggleFavorite(id) {
        if (!this._favoriteUri || !this._favorites.has(id)) {
            return false;
        }

        const next = !this._favorites.get(id);
        const apply = (value) => {
            this._favorites.set(id, value);
            const link = document.getElementById("ss-" + id);
            const button = link?.querySelector(".ks-sidebar-favorite");

            if (button) {
                this._paintStar(button, value);
            }

            this._arrange();
            button?.focus({ preventScroll: true });
        };

        apply(next);

        let ok = false;
        try {
            const response = await webexpress.webapp.ServiceRegistry.request(this._favoriteUri, {
                method: "POST",
                headers: { "Content-Type": "application/json", "Accept": "application/json" },
                body: JSON.stringify({ id: id, favorite: next })
            });
            ok = Boolean(response && response.ok);
        } catch (err) {
            console.error("failed to store the favorite of the saved search:", err);
        }

        if (!ok) {
            apply(!next);
        }

        return ok;
    }

    /**
     * Orders the links of the own saved searches as the sidebar is rendered: favorites first,
     * then by name. The links stand together, so they are put back in their place in the new
     * order.
     */
    _arrange() {
        const links = [...this._favorites.keys()]
            .map((id) => ({ id: id, element: document.getElementById("ss-" + id) }))
            .filter((x) => x.element);

        if (links.length < 2) {
            return;
        }

        const parent = links[0].element.parentElement;

        if (!parent || links.some((x) => x.element.parentElement !== parent)) {
            return;
        }

        const name = (x) => (x.element.querySelector(".wx-label")?.textContent || "").trim();
        const anchor = links
            .map((x) => x.element)
            .reduce((last, element) => (last.compareDocumentPosition(element) & Node.DOCUMENT_POSITION_FOLLOWING) ? element : last)
            .nextSibling;

        links
            .sort((a, b) => (this._favorites.get(b.id) === true) - (this._favorites.get(a.id) === true)
                || name(a).localeCompare(name(b), undefined, { sensitivity: "base" }))
            .forEach((x) => parent.insertBefore(x.element, anchor));
    }

    /**
     * Reads a meta tag of the page.
     * @param {string} name - The name of the tag.
     * @returns {string} Its content, empty when the page has none.
     */
    _meta(name) {
        return (document.querySelector(`meta[name="${name}"]`)?.getAttribute("content") || "").trim();
    }

    /**
     * Translates a key, falling back to a text where the key is unknown.
     * @param {string} key - The key.
     * @param {string} fallback - The text without a translation.
     * @returns {string} The text.
     */
    _i18n(key, fallback) {
        const text = webexpress?.webui?.I18N?.translate(key);

        return text != null && text !== key ? text : fallback;
    }

    /**
     * Quotes a term as a WQL string literal.
     * @param {string} term - The term.
     * @returns {string} The literal.
     */
    quote(term) {
        return "\"" + String(term).replace(/\\/g, "\\\\").replace(/"/g, "\\\"") + "\"";
    }

    /**
     * Turns what a search announced into the WQL expression it stands for.
     * @param {{value: string, searchType: string}} state - The announced search.
     * @returns {string} The expression, empty when there is none.
     */
    toWql(state) {
        const value = (state?.value || "").trim();

        if (!value) {
            return "";
        }

        // the basic search matches the summary (Objects/Table.Filter); saved as WQL it is the
        // same question the search page answered
        return state.searchType === "wql" ? value : "Summary ~ " + this.quote(value);
    }

    /**
     * Returns the search host a button belongs to. The buttons stand in the host's extended
     * content; an entry of the "..." menu may be drawn outside it, and the page has one search.
     * @param {HTMLElement} button - The button.
     * @returns {HTMLElement|null} The host.
     */
    hostOf(button) {
        return button.closest("[data-ks-savedsearch-host]")
            || document.querySelector("[data-ks-savedsearch-host]");
    }

    /**
     * Reads what a search host shows right now - including a term typed but not yet submitted -
     * from its controller, falling back to the last change it announced.
     * @param {HTMLElement} host - The search host.
     * @returns {{value: string, searchType: string}|undefined} The search on screen.
     */
    onScreen(host) {
        const instance = webexpress.webui.Controller.getInstanceByElement(host);

        if (instance && instance._initialMode === "wql" && instance._wqlCtrl) {
            return { value: instance._wqlCtrl.value || "", searchType: "wql" };
        }

        if (instance && instance._initialMode === "basic" && instance._basicCtrl && typeof instance._basicCtrl.value === "string") {
            return { value: instance._basicCtrl.value, searchType: "basic" };
        }

        return this._current.get(host);
    }

    /**
     * Appends the current expression to the dialog address of a carrying button.
     * @param {HTMLElement} button - The button.
     */
    carry(button) {
        const parameter = button.getAttribute(this.CARRY_ATTRIBUTE) || "wql";
        const host = this.hostOf(button);
        const wql = host ? this.toWql(this.onScreen(host)) : "";

        ["primary", "secondary"].forEach((prefix) => {
            const attribute = "data-wx-" + prefix + "-uri";
            const uri = button.getAttribute(attribute);

            if (!uri) {
                return;
            }

            const url = new URL(uri, window.location.origin);
            url.searchParams.delete(parameter);

            if (wql) {
                url.searchParams.set(parameter, wql);
            }

            button.setAttribute(attribute, url.pathname + url.search);
        });
    }

    /**
     * Shows the result of a saved-search dialog: reloads the page, or leaves a deleted search.
     * @param {CustomEvent} event - The upload success event of a form.
     */
    _onSuccess(event) {
        const form = event?.detail?.form;

        // a create is followed by its dialog; a form outside a dialog reports where it stands
        if (event?.detail?.response?.data?.created === true || !form || !form.closest) {
            return;
        }

        if (!form.closest(".modal, .wx-webui-modal") && !form.querySelector(".modal, .wx-webui-modal")) {
            return;
        }

        // a deleted saved search cannot be run any more; the plain search page is what is
        // left of it (a reload would do the same, but keep its id in the address)
        const instance = webexpress.webui.Controller.getInstanceByElement(form);

        if (instance && instance.mode === "delete") {
            window.setTimeout(() => window.location.assign(window.location.pathname), 0);
            return;
        }

        window.setTimeout(() => window.location.reload(), 0);
    }
};
