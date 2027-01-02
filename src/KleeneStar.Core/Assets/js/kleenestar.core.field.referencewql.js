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

    /**
     * Checks the statement with a text in place of every field named in braces; whether the class
     * has these fields is checked when the filter is saved.
     * @param {string} text - The statement.
     * @param {AbortSignal} signal - Cancels the check.
     * @returns {Promise<object>} The validation status and optional error message.
     */
    _validateInput(text, signal) {
        const statement = text.replace(/"[^"]*"|'[^']*'|\{[^{}]*\}/g, part => part.startsWith("{") ? "\"X-1\"" : part);

        return super._validateInput(statement, signal);
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-field-reference-wql", kleenestar.core.FieldReferenceWqlCtrl);
