var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * A slim form editor for the request form of a service request: which fields a customer sees,
 * in which order, whether they can be entered and what they start with. It is one input of the
 * surrounding form, so it is saved together with the master data.
 */
kleenestar.core.PortalFormCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Creates the editor.
     * @param {HTMLElement} element - The editor host.
     */
    constructor(element) {
        super(element);
        element.setAttribute("data-wx-changed", "off");

        this._endpoint = element.dataset.endpoint;
        this._serviceRequest = element.dataset.serviceRequest || "";
        this._labels = JSON.parse(element.dataset.labels || "{}");
        this._form = element.closest("form");
        this._classId = element.dataset.classId || "";
        this._entries = [];
        this._catalog = [];
        this._drag = null;
        this._revision = 0;

        this._hidden = document.createElement("input");
        this._hidden.type = "hidden";
        this._hidden.name = element.getAttribute("name") || "form";
        element.removeAttribute("name");

        this._builtins = this._node("ul", "list-group mb-2");
        this._list = this._node("ol", "list-group mb-2 ks-portal-form-list");
        this._empty = this._node("p", "text-secondary small", this._labels.empty);
        this._picker = this._node("div", "");
        element.replaceChildren(this._hidden, this._builtins, this._list, this._empty, this._picker);

        // the selections inside report their own values; the form hears the hidden input only
        element.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (event) => event.stopPropagation());

        if (this._form) {
            // the request type is chosen in the same form and decides which fields exist
            this._listener = () => {
                const classId = this._readClass();
                if (classId && classId !== this._classId) {
                    this._classId = classId;
                    this._load();
                }
            };
            this._form.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, this._listener);
            this._form.addEventListener("change", this._listener);
        }

        this._load();
    }

    /**
     * Reads the chosen request type from the form.
     * @returns {string} The id, or an empty string.
     */
    _readClass() {
        const input = this._form ? this._form.querySelector("[name='classId']") : null;
        return input ? String(input.value || "") : "";
    }

    /**
     * Fetches the fields of the request type with their settings.
     * @returns {Promise<void>} Resolves once the editor is drawn.
     */
    async _load() {
        const revision = ++this._revision;
        const url = new URL(this._endpoint, window.location.href);
        url.searchParams.set("classId", this._classId);
        if (this._serviceRequest) {
            url.searchParams.set("id", this._serviceRequest);
        }

        // nothing is sent while the fields are unknown, so a failed load changes nothing
        this._hidden.value = "";
        const response = await fetch(url, { headers: { "Accept": "application/json" } });
        if (!response.ok || revision !== this._revision) {
            return;
        }
        const data = await response.json();

        this._description = data.descriptionMode;
        this._priority = data.priorityMode;
        this._catalog = data.fields || [];
        this._entries = this._catalog.filter((field) => field.listed).map((field) => ({ ...field }));
        this._render();
        this._write();
    }

    /**
     * Draws the fixed entries, the added fields and the search that adds further ones.
     */
    _render() {
        this._builtins.replaceChildren(
            this._builtin(this._labels.title, "required", null),
            this._builtin(this._labels.details, this._description, (mode) => this._description = mode),
            this._builtin(this._labels.priority, this._priority, (mode) => this._priority = mode));
        this._list.replaceChildren(...this._entries.map((entry, index) => this._row(entry, index)));
        this._empty.hidden = this._entries.length > 0;

        const offered = this._catalog.filter((field) => !this._entries.some((entry) => entry.id === field.id));
        this._picker.replaceChildren();
        if (offered.length > 0) {
            const picker = kleenestar.core.Choice.create({
                choices: offered.map((field) => ({ value: field.id, text: field.label })),
                label: this._labels.add,
                optional: true
            });
            picker.addEventListener("change", () => {
                const field = offered.find((candidate) => candidate.id === picker.value);
                if (field) {
                    this._entries.push({ ...field, mode: "optional" });
                    this._commit();
                }
            });
            this._picker.appendChild(picker);
        }
    }

    /**
     * Draws one of the entries every request form has.
     * @param {string} label - The name of the entry.
     * @param {string} mode - Its mode.
     * @param {Function|null} assign - Takes a new mode; null for an entry that cannot change.
     * @returns {HTMLElement} The row.
     */
    _builtin(label, mode, assign) {
        const row = this._node("li", "list-group-item d-flex align-items-center gap-2 bg-light");
        row.appendChild(this._node("span", "fw-semibold flex-grow-1", label));
        if (assign) {
            row.appendChild(this._modes(label, mode, (value) => {
                assign(value);
                this._write();
            }));
        } else {
            row.appendChild(this._node("span", "badge text-bg-secondary", this._labels.modes.required));
        }
        return row;
    }

    /**
     * Draws an added field with its order handle, mode, default value and removal.
     * @param {object} entry - The field.
     * @param {number} index - Its position.
     * @returns {HTMLElement} The row.
     */
    _row(entry, index) {
        const row = this._node("li", "list-group-item");
        const head = this._node("div", "d-flex align-items-center gap-2 flex-wrap");
        const handle = this._node("span", "text-secondary ks-portal-form-handle", "\u2630");
        handle.draggable = true;
        handle.setAttribute("aria-hidden", "true");
        head.append(
            handle,
            this._node("span", "fw-semibold flex-grow-1", entry.label),
            this._modes(entry.label, entry.mode, (mode) => {
                entry.mode = mode;
                this._write();
            }),
            this._button("\u2191", this._labels.up, index === 0, () => this._move(index, index - 1)),
            this._button("\u2193", this._labels.down, index === this._entries.length - 1, () => this._move(index, index + 1)),
            this._button("\u00d7", this._labels.remove, false, () => {
                this._entries.splice(index, 1);
                this._commit();
            }));

        const value = this._node("div", "mt-2");
        value.append(this._node("div", "small text-secondary", this._labels.value), this._value(entry));
        row.append(head, value);

        handle.addEventListener("dragstart", (event) => {
            this._drag = index;
            event.dataTransfer.effectAllowed = "move";
            event.dataTransfer.setData("text/plain", entry.label);
        });
        row.addEventListener("dragover", (event) => {
            if (this._drag !== null) {
                event.preventDefault();
            }
        });
        row.addEventListener("drop", (event) => {
            if (this._drag !== null) {
                event.preventDefault();
                this._move(this._drag, index);
                this._drag = null;
            }
        });

        return row;
    }

    /**
     * Creates the choice of the mode of an entry.
     * @param {string} label - The name of the entry.
     * @param {string} mode - The mode chosen.
     * @param {Function} assign - Takes a new mode.
     * @returns {HTMLElement} The choice.
     */
    _modes(label, mode, assign) {
        const icons = { hidden: "fas fa-eye-slash", readonly: "fas fa-eye", optional: "fas fa-pen", required: "fas fa-asterisk" };
        const choice = kleenestar.core.Choice.create({
            choices: Object.keys(icons).map((key) => ({ value: key, text: this._labels.modes[key], icon: icons[key] })),
            value: mode,
            label: label,
            className: "ks-portal-form-mode"
        });
        choice.addEventListener("change", () => assign(choice.value));
        return choice;
    }

    /**
     * Creates the input of the default value of a field, after its type.
     * @param {object} entry - The field.
     * @returns {HTMLElement} The input.
     */
    _value(entry) {
        const assign = (value) => {
            entry.value = value;
            this._write();
        };

        // a reference names objects, whose value is not what is shown
        const offered = entry.choices || (entry.options || []).map((option) => ({ value: option, text: option }));

        if (offered.length > 0 && entry.multiple) {
            const chosen = new Set(String(entry.value || "").split(";").filter(Boolean));
            const host = this._node("div", "d-flex flex-wrap gap-3");
            offered.forEach((option) => {
                const label = this._node("label", "form-check form-check-label d-flex align-items-center gap-1");
                const box = this._node("input", "form-check-input");
                box.type = "checkbox";
                box.checked = chosen.has(option.value);
                box.addEventListener("change", () => {
                    box.checked ? chosen.add(option.value) : chosen.delete(option.value);
                    assign([...chosen].join(";"));
                });
                label.append(box, document.createTextNode(option.text));
                host.appendChild(label);
            });
            return host;
        }

        if (offered.length > 0 || entry.choices || entry.type === "Boolean") {
            const choices = entry.type === "Boolean"
                ? [{ value: "true", text: this._labels.yes }, { value: "false", text: this._labels.no }]
                : offered;
            const value = entry.type === "Boolean" ? String(entry.value || "").toLowerCase() : entry.value;
            const choice = kleenestar.core.Choice.create({ choices: choices, value: value || "", label: entry.label, optional: true });
            choice.addEventListener("change", () => assign(choice.value));
            return choice;
        }

        const long = entry.type === "Multiline" || entry.type === "RichText";
        const input = this._node(long ? "textarea" : "input", "form-control");
        if (!long) {
            input.type = entry.type === "Date" ? "date" : entry.type === "Number" ? "number" : "text";
        }
        input.value = entry.type === "Date" ? String(entry.value || "").slice(0, 10) : entry.value || "";
        input.setAttribute("aria-label", entry.label);
        input.addEventListener("input", () => assign(input.value));
        // an enter key in a single line must not send the whole form
        input.addEventListener("keydown", (event) => {
            if (event.key === "Enter" && !long) {
                event.preventDefault();
            }
        });
        return input;
    }

    /**
     * Moves a field to another position.
     * @param {number} from - The position it has.
     * @param {number} to - The position it gets.
     */
    _move(from, to) {
        const [entry] = this._entries.splice(from, 1);
        this._entries.splice(to, 0, entry);
        this._commit();
    }

    /**
     * Draws the editor anew and writes its value.
     */
    _commit() {
        this._render();
        this._write();
    }

    /**
     * Writes the settings into the input the form sends.
     */
    _write() {
        this._hidden.value = JSON.stringify({
            description: this._description,
            priority: this._priority,
            fields: this._entries.map((entry) => ({ id: entry.id, mode: entry.mode, value: entry.value || "" }))
        });
    }

    /**
     * Creates an element.
     * @param {string} tag - The tag.
     * @param {string} className - Its classes.
     * @param {string} [text] - Its text.
     * @returns {HTMLElement} The element.
     */
    _node(tag, className, text) {
        const node = document.createElement(tag);
        if (className) {
            node.className = className;
        }
        if (text !== undefined) {
            node.textContent = text;
        }
        return node;
    }

    /**
     * Creates a small button of a row.
     * @param {string} symbol - The visible sign.
     * @param {string} label - The accessible name.
     * @param {boolean} disabled - Whether it can be used.
     * @param {Function} action - What it does.
     * @returns {HTMLButtonElement} The button.
     */
    _button(symbol, label, disabled, action) {
        const button = this._node("button", "btn btn-sm btn-outline-secondary", symbol);
        button.type = "button";
        button.title = label;
        button.setAttribute("aria-label", label);
        button.disabled = disabled;
        button.addEventListener("click", action);
        return button;
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-portal-form", kleenestar.core.PortalFormCtrl);
