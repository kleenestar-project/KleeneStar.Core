var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/** Adds inherited field badges and local presentation controls to the form editor. */
kleenestar.core.FormInheritance = new class {
    /** Starts decoration after the page metadata and editor host become available. */
    constructor() {
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", () => this.start(), { once: true });
        } else {
            this.start();
        }
    }

    /** Reads localized metadata and observes editor rows created by framework rendering. */
    start() {
        const meta = document.querySelector('meta[name="kleenestar.form.inheritance"]');
        if (!meta) { return; }
        this.metadata = JSON.parse(meta.content);
        this.observer = new MutationObserver(() => this.decorate());
        this.observer.observe(document.body, { childList: true, subtree: true });
        window.addEventListener("pagehide", () => this.observer.disconnect(), { once: true });
        this.decorate();
    }

    /** Adds controls once to each editable field row, preserving the canonical node identifier. */
    decorate() {
        for (const host of document.querySelectorAll(".wx-form-editor")) {
            const editor = webexpress.webui.Controller.getInstanceByElement(host);
            if (!editor || typeof editor.getStructure !== "function") { continue; }
            const nodes = new Map();
            for (const tab of editor.getStructure()?.tabs || []) {
                this.collect(tab.children, nodes);
            }
            for (const row of host.querySelectorAll(".wx-form-editor-tree-row[data-id]")) {
                const node = nodes.get(row.dataset.id);
                if (!node || node.kind !== "field" || row.dataset.ksPresentation) { continue; }
                row.dataset.ksPresentation = "true";
                const owner = this.metadata.fields[node.id];
                if (owner) {
                    const badge = document.createElement("span");
                    badge.className = "badge text-bg-secondary ms-2";
                    badge.textContent = this.metadata.inherited + ": " + owner;
                    row.querySelector(".wx-form-editor-tree-label")?.after(badge);
                }
                if (owner || !editor._canEdit()) { continue; }
                row.style.flexWrap = "wrap";
                const controls = document.createElement("div");
                controls.id = `${host.id || "ks-form"}-field-settings-${node.id}`;
                controls.className = "wx-webui-section wx-section-rule small mt-1";
                controls.dataset.header = this.metadata.settings;
                controls.dataset.expanded = "false";
                controls.dataset.guide = "false";
                controls.style.flex = "0 0 100%";
                controls.style.whiteSpace = "normal";
                controls.addEventListener("click", event => event.stopPropagation());
                const label = document.createElement("label");
                label.className = "form-check form-switch d-block my-2";
                const required = document.createElement("input");
                required.type = "checkbox";
                required.className = "form-check-input";
                required.setAttribute("role", "switch");
                required.checked = !!node.required;
                required.setAttribute("aria-label", this.metadata.required);
                required.addEventListener("change", () => this.change(editor, node.id, "required", required.checked));
                label.append(required, document.createTextNode(" " + this.metadata.required));
                const help = document.createElement("input");
                help.type = "text";
                help.className = "form-control form-control-sm";
                help.placeholder = this.metadata.help;
                help.setAttribute("aria-label", this.metadata.help);
                help.value = node.help || "";
                help.addEventListener("change", () => this.change(editor, node.id, "help", help.value));
                controls.append(label, help);
                row.appendChild(controls);
            }
        }
    }

    /**
     * Indexes field and group nodes recursively.
     * @param {object[]} children The nodes to index.
     * @param {Map<string, object>} nodes The destination index.
     */
    collect(children, nodes) {
        for (const node of children || []) {
            nodes.set(node.id, node);
            this.collect(node.children, nodes);
        }
    }

    /**
     * Commits a local presentation change through the editor's existing save lifecycle.
     * @param {object} editor The framework editor controller.
     * @param {string} id The stable field identifier.
     * @param {string} property The presentation property to change.
     * @param {string|boolean} value The replacement value.
     */
    change(editor, id, property, value) {
        editor._commit(definition => {
            const nodes = new Map();
            for (const tab of definition.tabs || []) { this.collect(tab.children, nodes); }
            const node = nodes.get(id);
            if (!node || node[property] === value) { return false; }
            node[property] = value;
            return true;
        });
        editor.render();
    }
};
