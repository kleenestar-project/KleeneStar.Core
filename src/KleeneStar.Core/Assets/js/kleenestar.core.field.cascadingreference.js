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
     * Creates the choice for an individual level. It shows the first objects; its search asks the
     * server for the others.
     * @param {object} level - The configured level label and source.
     * @param {number} index - The zero-based level index.
     * @returns {object} The controls and the state of the search.
     */
    createRow(level, index) {
        const name = level.name;
        const root = document.createElement("div");
        root.className = "mb-2";
        const label = document.createElement("div");
        label.className = "form-label mb-1";
        label.textContent = name;
        const status = document.createElement("span");
        status.className = "form-text";
        status.setAttribute("role", "status");
        const controls = document.createElement("div");
        controls.className = "d-flex flex-wrap flex-md-nowrap gap-2";
        const row = { source: null, select: null, status, term: "", timer: null, request: null };
        if (level.source === "reference") {
            row.source = kleenestar.core.Choice.create({
                label: name + " · " + this.host.dataset.referenceLabel,
                placeholder: this.host.dataset.referenceLabel,
                optional: true
            });
            row.source.addEventListener("change", () => {
                this.selectObject(index, "");
                this.load(index, true);
            });
            controls.append(row.source);
        }
        row.select = kleenestar.core.Choice.create({
            label: name,
            placeholder: this.host.dataset.selectLabel,
            optional: true,
            search: (term) => {
                if (term === row.term) {
                    return;
                }
                row.term = term;
                clearTimeout(row.timer);
                row.timer = setTimeout(() => this.load(index), 200);
            }
        });
        row.select.addEventListener("change", () => this.selectObject(index, row.select.value));
        controls.append(row.select);
        root.append(label, controls, status);
        this.host.append(root);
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
            row.term = "";
            if (row.source) {
                row.source.choices = [];
                row.source.value = "";
            }
            this.load(start + offset, true);
        });
    }

    /**
     * Fetches the first objects for the selected prefix and the current search.
     * @param {number} index - The affected level.
     * @param {boolean} [changed] - Whether what the level depends on changed: its old choices then
     * belong to another parent and go at once. A search keeps them until the answer is there.
     */
    async load(index, changed = false) {
        const pageSize = 50;
        const row = this.rows[index];
        clearTimeout(row.timer);
        row.request?.abort();
        row.status.textContent = "";
        const selected = this.path[index];
        const known = row.select.choices.find((x) => x.value === selected);
        // the chosen object keeps its name while it is loaded, or until the server names it
        const kept = selected ? [known ?? { value: selected, text: this.host.dataset.unavailableLabel }] : [];
        const offer = (choices) => {
            row.select.choices = [...choices, ...kept.filter((x) => !choices.some((y) => y.value === x.value))];
            row.select.value = this.path[index] ?? "";
        };
        const available = index <= this.path.length;

        if (changed || !available || (selected && !known) || !selected && row.select.value) {
            offer([]);
        }
        row.select.disabled = this.disabled || !available;
        if (row.source) {
            row.source.disabled = true;
        }
        if (!available) {
            return;
        }

        const request = new AbortController();
        row.request = request;
        const url = new URL(this.host.dataset.uri, document.baseURI);
        url.searchParams.set("path", this.path.slice(0, index).join(";"));
        url.searchParams.set("g", row.term);
        url.searchParams.set("p", "0");
        url.searchParams.set("l", String(pageSize));
        if (selected) {
            url.searchParams.set("selected", selected);
        }

        try {
            if (row.source) {
                if (row.source.choices.length === 0) {
                    const fieldsUrl = new URL(url);
                    fieldsUrl.searchParams.set("sourceFields", "true");
                    const fields = await webexpress.webui.Transport.request(fieldsUrl.toString(), { signal: request.signal, report: false });
                    if (request.signal.aborted) {
                        return;
                    }
                    if (!fields.ok || !Array.isArray(fields.data?.items)) {
                        throw new Error(String(fields.status));
                    }
                    row.source.choices = fields.data.items.map((item) => ({ value: String(item.id), text: item.text }));
                    if (fields.data.items.length > 0 && (selected || fields.data.items.length === 1)) {
                        row.source.value = String(fields.data.items[0].id);
                    }
                }
                row.source.disabled = this.disabled || row.source.choices.length === 0;
                row.select.disabled = this.disabled || !row.source.value;
                if (!row.source.value) {
                    offer([]);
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
            offer(result.data.items.map((item) => ({ value: String(item.id).toLowerCase(), text: item.text })));
        } catch (error) {
            if (!request.signal.aborted) {
                // nothing says that the old choices still hold
                offer([]);
                row.status.textContent = this.host.dataset.loadError;
            }
        }
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-cascading-reference", kleenestar.core.CascadingReferenceCtrl);
