var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Edits the ordered levels and writes their configuration to the field wizard.
 */
kleenestar.core.ReferenceLevelsCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Creates the level editor around the wizard's existing hidden answer.
     * @param {HTMLElement} element - The editor host.
     */
    constructor(element) {
        super(element);
        // a structure editor, not a value: its inputs are not tinted as changed fields
        element.setAttribute("data-wx-changed", "off");
        this.host = element;
        this.input = element.querySelector("input[type=hidden]");
        this.table = document.createElement("table");
        this.table.className = "table table-sm align-middle";
        this.rows = this.table.createTBody();
        this.add = this.button(element.dataset.addLabel, () => {
            this.levels.push(this.emptyLevel());
            this.render();
        });
        element.append(this.table, this.add);
        this.input.addEventListener("change", () => { this.value = this.input.value; });
        this.value = this.input.value;
    }

    /**
     * Returns the serialized level configuration.
     * @returns {string} The current answer.
     */
    get value() {
        return this.input.value;
    }

    /**
     * Restores an existing or draft configuration.
     * @param {string} value - The serialized levels.
     */
    set value(value) {
        try {
            const levels = JSON.parse(value || "[]");
            this.levels = Array.isArray(levels) ? levels.filter(level => level && typeof level === "object") : [];
        } catch {
            this.levels = [];
        }
        while (this.levels.length < 2) {
            this.levels.push(this.emptyLevel());
        }
        this.render();
    }

    /**
     * Returns a blank level ready to configure.
     * @returns {object} The empty level.
     */
    emptyLevel() {
        return { name: "", wql: "", source: null };
    }

    /**
     * Creates a button that belongs to the editor without submitting its form.
     * @param {string} label - The action label.
     * @param {Function} action - The click handler.
     * @param {string} [icon] - The icon of the action.
     * @returns {HTMLButtonElement} The action button.
     */
    button(label, action, icon = "plus") {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm btn-outline-secondary text-nowrap";
        button.append(webexpress.webui.Icon.create(icon, "me-1"), label);
        button.addEventListener("click", action);
        return button;
    }

    /**
     * Renders the ordered rows and synchronizes the stored answer.
     */
    render() {
        this.rows.replaceChildren();
        const labels = this.host.dataset;
        this.levels.forEach((level, index) => {
            const row = this.rows.insertRow();
            row.insertCell().textContent = String(index + 1);
            row.insertCell().append(this.text(level, "name", labels.nameLabel));
            row.insertCell().append(this.text(level, "wql", labels.filterLabel));
            const sourceCell = row.insertCell();
            if (index > 0) {
                sourceCell.append(this.source(level));
            }

            if (this.levels.length > 2) {
                const actions = row.insertCell();
                actions.className = "text-end text-nowrap";
                if (index > 1) {
                    actions.append(this.button(labels.deleteLabel, () => {
                        this.levels.splice(index, 1);
                        this.render();
                    }, "trash"));
                }
            }
        });
        this.store();
    }

    /**
     * Creates a text input for the level name or WQL expression.
     * @param {object} level - The editable level.
     * @param {string} property - The property that the input changes.
     * @param {string} label - The available label and placeholder.
     * @returns {HTMLInputElement} The text input.
     */
    text(level, property, label) {
        const input = document.createElement("input");
        input.type = "text";
        input.className = "form-control";
        input.placeholder = label;
        input.setAttribute("aria-label", label);
        input.value = level[property] ?? "";
        input.addEventListener("input", () => {
            level[property] = input.value;
            this.store();
        });
        input.addEventListener("keydown", event => {
            if (event.key === "Enter" && !event.isComposing) {
                event.preventDefault();
            }
        });
        return input;
    }

    /**
     * Creates the selector for the object hierarchy, class inheritance or outgoing references.
     * @param {object} level - The level that receives the selected source.
     * @returns {HTMLElement} The source selector.
     */
    source(level) {
        const select = kleenestar.core.Choice.create({
            label: this.host.dataset.sourceLabel,
            optional: true,
            choices: [
                { value: "children", text: this.host.dataset.childrenLabel },
                { value: "derivedClasses", text: this.host.dataset.derivedClassesLabel },
                { value: "reference", text: this.host.dataset.referenceLabel }
            ],
            value: level.source ?? (level.referenceFieldId ? "reference" : "")
        });
        select.addEventListener("change", () => {
            level.source = select.value || null;
            this.store();
        });
        return select;
    }

    /**
     * Writes the canonical answer without a source on the first level.
     */
    store() {
        this.input.value = JSON.stringify(this.levels.map((level, index) => ({
            name: level.name,
            wql: level.wql,
            source: index === 0 ? null : level.source ?? (level.referenceFieldId ? "reference" : null)
        })));
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-reference-levels", kleenestar.core.ReferenceLevelsCtrl);
