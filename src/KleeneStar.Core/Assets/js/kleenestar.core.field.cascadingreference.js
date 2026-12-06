var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Selects a searchable path of objects and clears descendant choices on a change.
 */
kleenestar.core.CascadingReferenceCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Restores the stored path and creates the selector for each level.
     * @param {HTMLElement} element - The object picker host.
     */
    constructor(element) {
        super(element);
        this.host = element;
        this.input = element.querySelector("input[type=hidden]");
        this.disabled = element.dataset.disabled === "true";
        this.input.disabled = this.disabled;
        this.levels = JSON.parse(element.dataset.levels);
        this.rows = this.levels.map((level, index) => this.createRow(level, index));
        this.input.addEventListener("change", () => { this.value = this.input.value; });
        this.value = this.input.value;
    }

    /**
     * Returns the selected ordered object IDs for submission.
     * @returns {string} The serialized selection.
     */
    get value() {
        return this.input.value;
    }

    /**
     * Loads the path populated by the enclosing form.
     * @param {string|Array<string>} value - The saved object references.
     */
    set value(value) {
        this.path = (Array.isArray(value) ? value : String(value ?? "").split(/[;,]/))
            .map(id => String(id).trim().toLowerCase()).filter(Boolean);
        this.input.value = this.path.join(";");
        this.reload(0);
    }

    /**
     * Reports a partial path before the enclosing form sends it.
     * @returns {Array<object>} The validation errors for the current selection.
     */
    validate() {
        return this.path.length > 0 && this.path.length !== this.levels.length
            ? [{ type: "error", text: this.host.dataset.invalidPath }]
            : [];
    }

    /**
     * Creates the search and selection controls for an individual level.
     * @param {object} level - The configured level label and source.
     * @param {number} index - The zero-based level index.
     * @returns {object} The controls and paging state.
     */
    createRow(level, index) {
        const name = level.name;
        const root = document.createElement("div");
        root.className = "mb-2";
        const label = document.createElement("label");
        label.textContent = name;
        const search = document.createElement("input");
        search.type = "search";
        search.className = "form-control";
        search.placeholder = this.host.dataset.searchLabel;
        search.setAttribute("aria-label", name + " · " + this.host.dataset.searchLabel);
        const select = document.createElement("select");
        select.id = this.host.id + "-level-" + index;
        select.className = "form-select";
        label.htmlFor = select.id;
        const more = document.createElement("button");
        more.type = "button";
        more.className = "btn btn-outline-secondary text-nowrap";
        more.textContent = this.host.dataset.moreLabel;
        more.hidden = true;
        const status = document.createElement("span");
        status.className = "form-text";
        status.setAttribute("role", "status");
        const controls = document.createElement("div");
        controls.className = "d-flex flex-wrap flex-md-nowrap gap-2";
        const source = level.source === "reference" ? document.createElement("select") : null;
        if (source) {
            source.className = "form-select";
            source.setAttribute("aria-label", name + " · " + this.host.dataset.referenceLabel);
            source.addEventListener("change", () => {
                this.selectObject(index, "");
                search.value = "";
                this.load(index, false);
            });
            controls.append(source);
        }
        controls.append(search, select, more);
        root.append(label, controls, status);
        this.host.append(root);
        const row = { source, search, select, more, status, page: 0, timer: null, request: null };
        search.addEventListener("input", () => {
            clearTimeout(row.timer);
            row.timer = setTimeout(() => this.load(index, false), 200);
        });
        search.addEventListener("keydown", event => {
            if (event.key === "Enter" && !event.isComposing) {
                event.preventDefault();
            }
        });
        select.addEventListener("change", () => this.selectObject(index, select.value));
        more.addEventListener("click", () => this.load(index, true));
        return row;
    }

    /**
     * Updates the selected object and clears dependent levels.
     * @param {number} index - The level that changed.
     * @param {string} value - The selected object ID, or an empty value.
     */
    selectObject(index, value) {
        this.path = this.path.slice(0, index);
        if (value) {
            this.path.push(value);
        }
        this.input.value = this.path.join(";");
        this.reload(index + 1);
        this.host.dispatchEvent(new CustomEvent(webexpress.webui.Event.CHANGE_VALUE_EVENT, { bubbles: true, detail: { value: this.value } }));
    }

    /**
     * Clears search state and loads the choices for the affected levels.
     * @param {number} start - The first level to refresh.
     */
    reload(start) {
        this.rows.slice(start).forEach((row, offset) => {
            row.search.value = "";
            row.source?.replaceChildren();
            this.load(start + offset, false);
        });
    }

    /**
     * Fetches the next or first page for the selected prefix and current search.
     * @param {number} index - The affected level.
     * @param {boolean} append - Whether to append another page.
     */
    async load(index, append) {
        const pageSize = 50;
        const row = this.rows[index];
        clearTimeout(row.timer);
        row.request?.abort();
        row.status.textContent = "";
        const selected = this.path[index];
        if (!append) {
            row.page = 0;
            row.select.replaceChildren(new Option(this.host.dataset.selectLabel, ""));
            if (selected) {
                row.select.add(new Option(this.host.dataset.unavailableLabel, selected));
                row.select.value = selected;
            }
        }

        const available = index <= this.path.length;
        row.search.disabled = this.disabled || !available;
        row.select.disabled = this.disabled || !available;
        row.more.hidden = true;
        if (row.source) {
            row.source.disabled = true;
        }
        if (!available) {
            return;
        }

        const request = new AbortController();
        row.request = request;
        const url = new URL(this.host.dataset.uri, document.baseURI);
        const page = append ? row.page + 1 : 0;
        url.searchParams.set("path", this.path.slice(0, index).join(";"));
        url.searchParams.set("g", row.search.value);
        url.searchParams.set("p", String(page));
        url.searchParams.set("l", String(pageSize));
        if (selected && !append) {
            url.searchParams.set("selected", selected);
        }

        try {
            if (row.source) {
                if (row.source.options.length === 0) {
                    const fieldsUrl = new URL(url);
                    fieldsUrl.searchParams.set("sourceFields", "true");
                    const fields = await webexpress.webui.Transport.request(fieldsUrl.toString(), { signal: request.signal, report: false });
                    if (request.signal.aborted) {
                        return;
                    }
                    if (!fields.ok || !Array.isArray(fields.data?.items)) {
                        throw new Error(String(fields.status));
                    }
                    row.source.add(new Option(this.host.dataset.referenceLabel, ""));
                    for (const item of fields.data.items) {
                        row.source.add(new Option(item.text, item.id));
                    }
                    if (fields.data.items.length > 0 && (selected || fields.data.items.length === 1)) {
                        row.source.selectedIndex = 1;
                    }
                }
                row.source.disabled = this.disabled || row.source.options.length <= 1;
                row.search.disabled = this.disabled || !row.source.value;
                row.select.disabled = this.disabled || !row.source.value;
                if (!row.source.value) {
                    return;
                }
                url.searchParams.set("sourceField", row.source.value);
            }
            const result = await webexpress.webui.Transport.request(url.toString(), { signal: request.signal, report: false });
            if (!result.ok || !Array.isArray(result.data?.items)) {
                throw new Error(String(result.status));
            }
            if (request.signal.aborted) {
                return;
            }
            for (const item of result.data.items) {
                const id = String(item.id).toLowerCase();
                const existing = Array.from(row.select.options).find(option => option.value === id);
                if (existing) {
                    existing.textContent = item.text;
                } else {
                    row.select.add(new Option(item.text, id));
                }
            }
            row.select.value = this.path[index] ?? "";
            row.page = page;
            row.more.hidden = this.disabled || result.data.items.length < pageSize;
        } catch (error) {
            if (!request.signal.aborted) {
                row.status.textContent = this.host.dataset.loadError;
            }
        }
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-cascading-reference", kleenestar.core.CascadingReferenceCtrl);
