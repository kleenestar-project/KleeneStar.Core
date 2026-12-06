var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Initializes a WQL prompt rendered in a dynamic field configuration step.
 */
kleenestar.core.FieldReferenceWqlCtrl = class extends webexpress.webapp.WqlPromptCtrl {
    /**
     * Restores the wizard's current answer after the prompt creates its form input.
     * @param {HTMLElement} element - The prompt host carrying the initial WQL.
     */
    constructor(element) {
        super(element);
        this.value = element.dataset.wql ?? "";
        delete element.dataset.wql;
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-field-reference-wql", kleenestar.core.FieldReferenceWqlCtrl);
