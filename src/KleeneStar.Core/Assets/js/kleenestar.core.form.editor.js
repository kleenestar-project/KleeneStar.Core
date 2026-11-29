var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/** Offers each class field once across all tabs and groups of a form definition. */
kleenestar.core.FormEditorCtrl = class extends webexpress.webapp.RestFormEditorCtrl {
    /**
     * Keeps inherited tabs owned by their defining class while using framework tab deletion.
     * @param {object} tab The tab whose removal is being considered.
     * @returns {boolean} Whether the framework may remove this local tab.
     */
    canRemoveTab(tab) {
        const meta = document.querySelector('meta[name="kleenestar.form.inheritance"]');
        const inherited = meta ? JSON.parse(meta.content).inheritedTabs || [] : [];
        return super.canRemoveTab(tab) && !inherited.includes(tab.id);
    }

    /**
     * Returns the current editor state with already placed fields omitted from the picker.
     * @returns {object} The state with its available field catalog.
     */
    get _s() {
        const state = super._s;
        const used = this.usedFields(state);
        return { ...state, catalog: state.catalog.filter(field => !used.has(field.id)) };
    }

    /**
     * Collects stable field identifiers from every tab and nested group.
     * @param {object} state The unfiltered framework state.
     * @returns {Set<string>} The field identifiers used anywhere in the form.
     */
    usedFields(state) {
        const catalog = state.catalog || [];
        const ids = new Set(catalog.map(field => field.id));
        const used = new Set();
        const visit = nodes => {
            for (const node of nodes || []) {
                if (node.kind === "field") {
                    if (ids.has(node.id)) {
                        used.add(node.id);
                    } else {
                        const field = catalog.find(item => item.label === node.label);
                        if (field) { used.add(field.id); }
                    }
                }
                visit(node.children);
            }
        };
        for (const tab of state.definition?.tabs || []) { visit(tab.children); }
        return used;
    }

    /**
     * Refuses duplicate field insertions from buttons, keyboard actions and stale picker entries.
     * @param {object} spec The field or layout group to add.
     */
    addNode(spec) {
        if (spec?.kind === "field") {
            const state = super._s;
            const field = state.catalog.find(item => item.id === spec.id || (!spec.id && item.label === spec.label));
            if (!field || this.usedFields(state).has(field.id)) { return; }
            spec = { ...field, ...spec, id: field.id };
        }
        super.addNode(spec);
    }

    /**
     * Preserves the canonical field identifier so renaming cannot make a used field available again.
     * @param {object} spec The field or layout group specification.
     * @returns {object} The new editor node.
     */
    _buildNode(spec) {
        const node = super._buildNode(spec);
        if (spec.kind === "field" && spec.id) { node.id = spec.id; }
        return node;
    }
};

// register the class in the controller registry
webexpress.webui.Controller.registerClass("wx-kleenestar-form-editor", kleenestar.core.FormEditorCtrl);
