var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Builds the choices the scripts of the application draw themselves. Every choice is the
 * searchable selection of the framework, never a native select: a long list shows its first
 * entries only, and the search field above them finds the others.
 */
kleenestar.core.Choice = new class {
    /**
     * Creates a choice that is read and written like a select: the element answers value,
     * choices and disabled and announces a choice of the user, and nothing else, by one change.
     * @param {object} options - The settings.
     * @param {Array<{value: string, text: string, disabled: boolean}>} [options.choices] - The entries.
     * @param {string} [options.value] - The value chosen at first.
     * @param {string} [options.label] - The accessible name.
     * @param {string} [options.placeholder] - The text shown while nothing is chosen.
     * @param {string} [options.className] - Further classes of the element.
     * @param {boolean} [options.optional] - Whether the chosen entry can be removed again.
     * @param {Function} [options.search] - Called with the term of a search the server answers; it
     * assigns the entries found, the chosen one among them, to choices.
     * @returns {HTMLElement} The element.
     */
    create(options) {
        return webexpress.webui.InputSelectionCtrl.create({
            ...options,
            className: ["ks-choice", options.className].filter(Boolean).join(" "),
            placeholder: options.placeholder || options.label,
            stickySelection: !options.optional
        });
    }
};
