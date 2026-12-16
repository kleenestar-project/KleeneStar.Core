var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Manages the order and labels of the options in the field wizard.
 */
kleenestar.core.FieldOptionsCtrl = class extends webexpress.webui.InputTagCtrl {
    /**
     * Creates the options table and the entry for adding options.
     * @param {HTMLElement} element - The options editor host.
     */
    constructor(element) {
        super(element);
        // a structure editor, not a value: its inputs are not tinted as changed fields
        element.setAttribute("data-wx-changed", "off");

        const table = document.createElement("table");
        table.className = "table table-sm align-middle mb-2 ks-field-options-table";
        const heading = table.createTHead();
        heading.className = "visually-hidden";
        const header = heading.insertRow();
        const optionHeader = document.createElement("th");
        optionHeader.scope = "col";
        optionHeader.textContent = this._i18n("kleenestar.core:field.configure.options.value", "Option");
        const actionHeader = document.createElement("th");
        actionHeader.scope = "col";
        actionHeader.className = "text-end";
        actionHeader.textContent = this._i18n("kleenestar.core:field.configure.options.actions", "Actions");
        header.append(optionHeader, actionHeader);
        this._rows = table.createTBody();

        const viewport = document.createElement("div");
        viewport.className = "table-responsive";
        viewport.appendChild(table);
        this._list.replaceWith(viewport);
        element.classList.remove("wx-tag", "form-control");

        if (element.dataset.parentField) {
            this._parents = this._readParents(element.dataset.optionParents);
            this._parentField = document.createElement("input");
            this._parentField.type = "hidden";
            this._parentField.name = element.dataset.parentField;
            element.appendChild(this._parentField);
            this.value = this._inHierarchyOrder(this._tags);
        } else {
            this.render();
        }

        const addLabel = this._i18n("kleenestar.core:field.configure.options.add", "Add");
        const add = this._actionButton("plus", addLabel, "btn-outline-primary text-nowrap", () => this._addOption());
        add.append(" ", addLabel);
        const entry = document.createElement("div");
        entry.className = "d-flex align-items-center gap-2";
        this._input.className = "form-control";
        this._input.placeholder = this._placeholderText;
        entry.append(this._input, add);
        element.appendChild(entry);

        this._input.addEventListener("keyup", event => {
            if (event.key === " ") {
                event.stopImmediatePropagation();
            }
        }, { capture: true });
        this._input.addEventListener("keydown", event => {
            if (!this._input.value && (event.key === "Backspace" || event.key === "Delete")) {
                event.stopImmediatePropagation();
            }
            if (event.key === "Enter" && !event.isComposing) {
                event.preventDefault();
                event.stopPropagation();
                this._addOption();
            }
        }, { capture: true });
    }

    /**
     * Adds the draft and returns focus to the input.
     */
    _addOption() {
        this._commitInput(this._input.value);
        this._input.value = "";
        this._input.focus();
    }

    /**
     * Commits the option labels separated by commas or semicolons.
     * @param {string} value - The current draft.
     */
    _commitInput(value) {
        value.split(/[,;]/).forEach(option => this._addTag(option));
    }

    /**
     * Reads only relationships between known options and drops cyclic edges.
     * @param {string} json - The stored child-to-parent mapping.
     * @returns {Map<string, string>} The valid parent links.
     */
    _readParents(json) {
        let entries;
        try {
            entries = Object.entries(JSON.parse(json || "{}") ?? {});
        } catch {
            entries = [];
        }

        const options = new Set(this._tags);
        const parents = new Map(entries.filter(([child, parent]) => options.has(child) && options.has(parent)));
        for (const child of parents.keys()) {
            const visited = new Set([child]);
            let parent = parents.get(child);
            while (parent) {
                if (visited.has(parent)) {
                    parents.delete(child);
                    break;
                }
                visited.add(parent);
                parent = parents.get(parent);
            }
        }
        return parents;
    }

    /**
     * Orders each branch after its parent while preserving the order of siblings.
     * @param {string[]} options - The option labels in their current order.
     * @returns {string[]} The labels in depth-first order.
     */
    _inHierarchyOrder(options) {
        const branches = new Map();
        for (const option of new Set(options)) {
            const parent = this._parents.get(option) ?? null;
            if (!branches.has(parent)) {
                branches.set(parent, []);
            }
            branches.get(parent).push(option);
        }

        const result = [];
        const pending = [...(branches.get(null) ?? [])].reverse();
        while (pending.length) {
            const option = pending.pop();
            result.push(option);
            pending.push(...[...(branches.get(option) ?? [])].reverse());
        }
        return result;
    }

    /**
     * Removes an option and promotes its children to the option's parent.
     * @param {string} option - The label to remove.
     */
    _removeTag(option) {
        if (this._parents) {
            const parent = this._parents.get(option);
            for (const [child, ancestor] of this._parents) {
                if (ancestor === option) {
                    if (parent) {
                        this._parents.set(child, parent);
                    } else {
                        this._parents.delete(child);
                    }
                }
            }
            this._parents.delete(option);
        }
        super._removeTag(option);
    }

    /**
     * Renders the options and their actions in the table and updates the form values.
     */
    render() {
        if (!this._rows) {
            this._hidden.value = this.value;
            return;
        }

        if (this._parents) {
            const options = new Set(this._tags);
            for (const [child, parent] of this._parents) {
                if (!options.has(child) || !options.has(parent)) {
                    this._parents.delete(child);
                }
            }
        }
        this._rows.replaceChildren();
        this._tags.forEach((option, index) => {
            const row = this._rows.insertRow();
            const value = row.insertCell();
            const drag = document.createElement("span");
            drag.className = "ks-field-option-drag me-2";
            drag.draggable = true;
            drag.title = this._i18n("kleenestar.core:field.configure.options.drag", "Drag to move");
            drag.setAttribute("aria-hidden", "true");
            drag.appendChild(webexpress.webui.Icon.create("grip-vertical"));
            const badge = document.createElement("span");
            badge.className = `badge rounded-pill text-wrap text-break ${this._colorCss ?? "wx-tag-primary"}`;
            badge.textContent = option;
            value.append(drag, badge);
            this._attachDragActions(row, drag, option);
            const actions = row.insertCell();
            actions.className = "text-end text-nowrap";
            const buttons = document.createElement("div");
            buttons.className = "d-inline-flex gap-1";
            actions.appendChild(buttons);

            const parent = this._parents?.get(option);
            const siblings = this._parents
                ? this._tags.filter(label => this._parents.get(label) === parent)
                : this._tags;
            const position = siblings.indexOf(option);
            buttons.append(
                this._moveButton(option, siblings[position - 1], "earlier", "arrow-up",
                    this._i18n("kleenestar.core:field.configure.options.earlier", "Move earlier")),
                this._moveButton(option, siblings[position + 1], "later", "arrow-down",
                    this._i18n("kleenestar.core:field.configure.options.later", "Move later"))
            );

            if (this._parents) {
                let depth = 0;
                for (let ancestor = parent; ancestor; ancestor = this._parents.get(ancestor)) {
                    depth++;
                }
                badge.style.marginInlineStart = `${Math.min(depth, 12) * 1.25}rem`;
                const indent = this._positionButton(option, "indent", "indent",
                    this._i18n("kleenestar.core:field.configure.options.indent", "Nest under previous option"),
                    position === 0, () => this._parents.set(option, siblings[position - 1]));
                const outdent = this._positionButton(option, "outdent", "outdent",
                    this._i18n("kleenestar.core:field.configure.options.outdent", "Move out one level"),
                    !parent, () => {
                        const ancestor = this._parents.get(parent);
                        if (ancestor) {
                            this._parents.set(option, ancestor);
                        } else {
                            this._parents.delete(option);
                        }
                    });
                buttons.append(outdent, indent);
            }

            const removeLabel = this._i18n("kleenestar.core:field.configure.options.remove", "Remove option");
            const remove = this._actionButton("trash", `${removeLabel}: ${option}`, "btn-outline-danger", () => {
                this._removeTag(option);
                const next = this._rows.rows[Math.min(index, this._rows.rows.length - 1)];
                (next?.querySelector('[data-option-remove]') ?? this._input).focus();
            });
            remove.dataset.optionRemove = "";
            buttons.appendChild(remove);
        });

        this._hidden.value = this.value;
        if (this._parentField) {
            this._parentField.value = JSON.stringify(Object.fromEntries(this._parents));
        }
    }

    /**
     * Makes a row draggable by its handle and accepts valid drops on the row.
     * @param {HTMLTableRowElement} row - The option row.
     * @param {HTMLElement} handle - The WebExpress grip icon's host.
     * @param {string} option - The option represented by the row.
     */
    _attachDragActions(row, handle, option) {
        handle.addEventListener("dragstart", event => {
            this._draggedOption = option;
            event.dataTransfer.effectAllowed = "move";
            event.dataTransfer.setData("text/plain", option);
            event.dataTransfer.setDragImage(row, 0, 0);
        });
        handle.addEventListener("dragend", () => {
            this._draggedOption = null;
            for (const target of this._rows.rows) {
                delete target.dataset.optionDrop;
            }
        });
        row.addEventListener("dragover", event => {
            if (!this._canDropOn(option)) {
                return;
            }
            event.preventDefault();
            event.dataTransfer.dropEffect = "move";
            row.dataset.optionDrop = this._dropPosition(row, event.clientY);
        });
        row.addEventListener("dragleave", event => {
            if (!row.contains(event.relatedTarget)) {
                delete row.dataset.optionDrop;
            }
        });
        row.addEventListener("drop", event => {
            delete row.dataset.optionDrop;
            if (!this._canDropOn(option)) {
                return;
            }
            event.preventDefault();
            this._dropOption(this._draggedOption, option, this._dropPosition(row, event.clientY));
            this._draggedOption = null;
        });
    }

    /**
     * Checks that a drag stays in this table and cannot place a parent in its own branch.
     * @param {string} target - The option under the pointer.
     * @returns {boolean} Whether the target accepts the drag.
     */
    _canDropOn(target) {
        if (!this._draggedOption) {
            return false;
        }
        for (let option = target; option; option = this._parents?.get(option)) {
            if (option === this._draggedOption) {
                return false;
            }
        }
        return true;
    }

    /**
     * Finds the drop zone above, inside or below an option row.
     * @param {HTMLTableRowElement} row - The option under the pointer.
     * @param {number} pointerY - The pointer's vertical viewport position.
     * @returns {"before"|"inside"|"after"} The relative drop position.
     */
    _dropPosition(row, pointerY) {
        const bounds = row.getBoundingClientRect();
        const offset = (pointerY - bounds.top) / bounds.height;
        if (this._parents && offset >= 1 / 3 && offset <= 2 / 3) {
            return "inside";
        }
        return offset < 0.5 ? "before" : "after";
    }

    /**
     * Moves an option and keeps its children attached when it belongs to a hierarchy.
     * @param {string} option - The option being moved.
     * @param {string} target - The option it was dropped on.
     * @param {"before"|"inside"|"after"} position - The position relative to the target.
     */
    _dropOption(option, target, position) {
        const options = this._tags.filter(label => label !== option);
        if (this._parents) {
            const parent = position === "inside" ? target : this._parents.get(target);
            if (parent) {
                this._parents.set(option, parent);
            } else {
                this._parents.delete(option);
            }
        }
        if (position === "inside") {
            options.push(option);
        } else {
            options.splice(options.indexOf(target) + (position === "after" ? 1 : 0), 0, option);
        }
        this.value = this._parents ? this._inHierarchyOrder(options) : options;
    }

    /**
     * Creates the button that moves one option by a single position.
     * @param {string} option - The option to move.
     * @param {string|undefined} neighbor - The sibling to swap with.
     * @param {string} direction - The identifier of the move direction.
     * @param {string} icon - The WebExpress icon for the move direction.
     * @param {string} label - The localized action label.
     * @returns {HTMLButtonElement} The position control.
     */
    _moveButton(option, neighbor, direction, icon, label) {
        return this._positionButton(option, direction, icon, label, !neighbor, values => {
            const index = values.indexOf(option);
            const target = values.indexOf(neighbor);
            [values[index], values[target]] = [values[target], values[index]];
        });
    }

    /**
     * Creates a position control and restores focus after the options are rendered again.
     * @param {string} option - The option to move.
     * @param {string} action - The identifier of the position operation.
     * @param {string} icon - The WebExpress icon of the action.
     * @param {string} label - The localized action label.
     * @param {boolean} disabled - Whether the move is unavailable.
     * @param {function(string[]):void} change - The function that updates the ordering or parent.
     * @returns {HTMLButtonElement} The position control.
     */
    _positionButton(option, action, icon, label, disabled, change) {
        const button = this._actionButton(icon, `${label}: ${option}`, "btn-outline-secondary", () => {
            const values = [...this._tags];
            change(values);
            this.value = this._parents ? this._inHierarchyOrder(values) : values;
            const moved = this._rows.rows[this._tags.indexOf(option)];
            const next = moved.querySelector(`[data-option-move="${action}"]:enabled`) || moved.querySelector("button:enabled");
            next?.focus();
        });
        button.dataset.optionMove = action;
        button.disabled = disabled;
        return button;
    }

    /**
     * Creates a labeled action button with an icon from WebExpress.
     * @param {string} icon - The WebExpress icon name.
     * @param {string} label - The accessible name and tooltip.
     * @param {string} style - The Bootstrap button style classes.
     * @param {function():void} action - The callback invoked on activation.
     * @returns {HTMLButtonElement} The action button.
     */
    _actionButton(icon, label, style, action) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = `btn btn-sm ${style}`;
        button.title = label;
        button.setAttribute("aria-label", label);
        const symbol = webexpress.webui.Icon.create(icon);
        symbol.setAttribute("aria-hidden", "true");
        button.appendChild(symbol);
        button.addEventListener("click", action);
        return button;
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-field-options", kleenestar.core.FieldOptionsCtrl);
