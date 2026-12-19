var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * The preview of the sub-objects step of the copy wizard (WebControl/ObjectCopyChildrenPreview):
 * one row per sub-object the copy takes along, carrying its original name (data-summary). The
 * control applies the rename of the step to every row as it is typed - the text replaced
 * (every occurrence, case-sensitive), then the prefix put in front and the suffix appended; a
 * name that would come out blank keeps the original, as WebManager/ObjectRename does on the
 * server - marks what the rename put in (replacement, prefix, suffix) with a yellow background
 * and, while the switch that copies the sub-objects is off, disables and greys the rename
 * inputs with their labels and dims the list.
 *
 * The names of the inputs it reads come from the host (data-field-copy, data-field-find,
 * data-field-replace, data-field-prefix, data-field-suffix); they are looked up in the form the
 * preview belongs to.
 */
kleenestar.core.ObjectCopyPreviewCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The host element rendered by ObjectCopyChildrenPreview.
     */
    constructor(element) {
        super(element);

        this._element = element;
        this._scope = element.closest("form") || document;
        this._fields = {
            copy: element.dataset.fieldCopy,
            find: element.dataset.fieldFind,
            replace: element.dataset.fieldReplace,
            prefix: element.dataset.fieldPrefix,
            suffix: element.dataset.fieldSuffix
        };

        this._update = this._update.bind(this);
        this._scope.addEventListener("input", this._update);
        this._scope.addEventListener("change", this._update);

        this._update();
    }

    /**
     * Returns the input of the form with the given name.
     * @param {string} name - The name of the input.
     * @returns {HTMLInputElement|null} The input, or null.
     */
    _input(name) {
        return name ? this._scope.querySelector(`[name="${CSS.escape(name)}"]`) : null;
    }

    /**
     * Returns the current text of an input of the step.
     * @param {string} name - The name of the input.
     * @returns {string} The text, empty when there is no such input.
     */
    _text(name) {
        return this._input(name)?.value ?? "";
    }

    /**
     * Applies the rename to a name, as parts that tell what the rename put in.
     * @param {string} summary - The name of the original.
     * @param {{find: string, replace: string, prefix: string, suffix: string}} rename - The rename.
     * @returns {{text: string, changed: boolean}[]} The parts of the name of the copy.
     */
    static segments(summary, rename) {
        const original = summary ?? "";
        const parts = [];
        const push = (text, changed) => {
            if (text) {
                parts.push({ text, changed });
            }
        };

        push(rename.prefix, true);

        if (rename.find) {
            original.split(rename.find).forEach((piece, index) => {
                if (index > 0) {
                    push(rename.replace, true);
                }
                push(piece, false);
            });
        } else {
            push(original, false);
        }

        push(rename.suffix, true);

        // a name that would come out blank keeps the original
        return parts.map(x => x.text).join("").trim() === ""
            ? [{ text: original, changed: false }]
            : parts;
    }

    /**
     * Applies the rename to a name.
     * @param {string} summary - The name of the original.
     * @param {{find: string, replace: string, prefix: string, suffix: string}} rename - The rename.
     * @returns {string} The name of the copy.
     */
    static apply(summary, rename) {
        return kleenestar.core.ObjectCopyPreviewCtrl.segments(summary, rename).map(x => x.text).join("");
    }

    /**
     * Writes the renamed names into the rows and dims the list while the switch is off.
     */
    _update() {
        if (!this._element.isConnected) {
            this._scope.removeEventListener("input", this._update);
            this._scope.removeEventListener("change", this._update);
            return;
        }

        const rename = {
            find: this._text(this._fields.find),
            replace: this._text(this._fields.replace),
            prefix: this._text(this._fields.prefix),
            suffix: this._text(this._fields.suffix)
        };

        for (const row of this._element.querySelectorAll("[data-summary]")) {
            const summary = row.dataset.summary;
            const label = row.querySelector(".ks-copy-preview-name");

            if (!label) {
                continue;
            }

            // what the rename puts in is marked; the rest is the original
            const parts = kleenestar.core.ObjectCopyPreviewCtrl.segments(summary, rename);
            const name = parts.map(x => x.text).join("");

            label.replaceChildren(...parts.map(part => {
                if (!part.changed) {
                    return document.createTextNode(part.text);
                }

                const mark = document.createElement("mark");
                mark.className = "px-0";
                mark.textContent = part.text;
                return mark;
            }));
            label.title = name !== summary ? summary : "";
        }

        // while the sub-objects stay behind, there is nothing to rename: the inputs are switched
        // off and greyed with their labels, the preview is dimmed
        const copy = this._input(this._fields.copy);
        const off = copy ? !copy.checked : false;

        for (const name of [this._fields.find, this._fields.replace, this._fields.prefix, this._fields.suffix]) {
            const input = this._input(name);

            if (input) {
                input.disabled = off;
                input.closest(".wx-form-group")?.classList.toggle("opacity-50", off);
            }
        }

        this._element.classList.toggle("opacity-50", off);
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-copy-preview", kleenestar.core.ObjectCopyPreviewCtrl);
