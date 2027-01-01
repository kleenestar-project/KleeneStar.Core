var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Completes the dialogs of the personal access tokens.
 *
 * The secret of a new token is shown a single time, as the message the form answers a
 * successful create with. As a plain message it is one long word that runs out of the dialog
 * and has to be selected by hand; it is shown in full here, with a button that copies it. The
 * form has done its work by then: its fields and its submit button give way to the secret, so
 * closing the dialog is all that is left and nothing creates a second token by accident.
 *
 * The list of the tokens is rendered by the server. The dialog stays open to show the secret,
 * so the page cannot be reloaded; the list alone is fetched again and exchanged behind it.
 */
kleenestar.core.ProfileTokens = new class {
    /**
     * The class the form that creates a token carries (ProfileTokenAddFormFragment.FormClass).
     * The form dialog keeps only the classes of a form that begin with "wx".
     */
    FORM_CLASS = "wx-kleenestar-token-add";

    /**
     * The class of a form whose token was created; the stylesheet leaves only the secret of it.
     * It ends with the opening of the dialog, which loads the form anew each time.
     */
    CREATED_CLASS = "wx-kleenestar-token-created";

    /**
     * The id of the list the page shows.
     */
    LIST_ID = "profile-token-list";

    /**
     * How long the button says that the token was copied.
     */
    COPIED_MS = 2000;

    /**
     * Listens for tokens being created.
     */
    constructor() {
        document.addEventListener(webexpress.webui.Event.UPLOAD_SUCCESS_EVENT, (event) => this._onSaved(event));
    }

    /**
     * Shows the secret of a token that was just created and brings the list up to date.
     * @param {CustomEvent} event - The upload success event of a form.
     */
    _onSaved(event) {
        const form = event.detail?.form;
        if (!form?.classList?.contains(this.FORM_CLASS)) {
            return;
        }

        const secret = event.detail.response?.message;
        if (typeof secret === "string" && secret.length > 0) {
            this._finish(form);
            this._showSecret(form, secret);
        }

        this.refreshList();
    }

    /**
     * Ends a form whose token was created: nothing of it can be submitted again.
     * @param {HTMLElement} form - The form.
     */
    _finish(form) {
        form.classList.add(this.CREATED_CLASS);
        form.querySelectorAll("button[type='submit']").forEach((button) => button.remove());
    }

    /**
     * Replaces the message of the form by the field of the secret. The form renders its message
     * after the event, so the message is waited for. The focus stood on the submit button, which
     * is gone; it moves to the button that copies the secret.
     * @param {HTMLElement} form - The form.
     * @param {string} secret - The secret.
     * @param {number} [attempts=40] - How often the message is still looked for.
     */
    _showSecret(form, secret, attempts = 40) {
        const banner = form.querySelector(".wx-restform-confirm");
        if (banner && banner.textContent.trim() === secret) {
            const field = this._createField(secret);
            banner.replaceChildren(...field);
            banner.scrollIntoView?.({ block: "nearest" });
            field[field.length - 1].focus({ preventScroll: true });
            return;
        }

        if (attempts > 0) {
            setTimeout(() => this._showSecret(form, secret, attempts - 1), 25);
        }
    }

    /**
     * Builds the hint, the secret and the button that copies it.
     * @param {string} secret - The secret.
     * @returns {Array<HTMLElement>} The elements.
     */
    _createField(secret) {
        const hint = document.createElement("p");
        hint.className = "mb-2";
        hint.textContent = this._i18n("profile.tokens.secret.hint", "Copy the token now. It is not shown again.");

        const code = document.createElement("code");
        code.className = "ks-token-secret";
        code.textContent = secret;

        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm btn-success mt-2";
        // the text of the button changes with the outcome; it is read out where it stands
        button.setAttribute("aria-live", "polite");
        this._label(button, "copy", "profile.tokens.secret.copy", "Copy token");

        let timer = null;
        button.addEventListener("click", async () => {
            const copied = await this._copy(secret, code);

            clearTimeout(timer);
            if (copied) {
                this._label(button, "check", "profile.tokens.secret.copied", "Copied");
            } else {
                this._select(code);
                this._label(button, "triangle-exclamation", "profile.tokens.secret.failed", "Press Ctrl+C to copy");
            }
            timer = setTimeout(() => this._label(button, "copy", "profile.tokens.secret.copy", "Copy token"), this.COPIED_MS);
        });

        return [hint, code, button];
    }

    /**
     * Copies the secret. The clipboard of the browser exists on https and localhost only; an
     * installation reached over plain http copies the selected text instead.
     * @param {string} secret - The secret.
     * @param {HTMLElement} code - The element showing it.
     * @returns {Promise<boolean>} True when the secret is in the clipboard.
     */
    async _copy(secret, code) {
        if (navigator.clipboard?.writeText) {
            try {
                await navigator.clipboard.writeText(secret);
                return true;
            } catch (_) {
                // refused by the browser; the selection is the other way
            }
        }

        this._select(code);

        try {
            return document.execCommand("copy") === true;
        } catch (_) {
            return false;
        }
    }

    /**
     * Selects the text of an element.
     * @param {HTMLElement} element - The element.
     */
    _select(element) {
        window.getSelection?.()?.selectAllChildren(element);
    }

    /**
     * Fetches the page again and exchanges the list. A list that cannot be fetched stays as it
     * is; the next visit of the page shows it anew.
     * @returns {Promise<void>} Resolves when the list is exchanged.
     */
    async refreshList() {
        if (!document.getElementById(this.LIST_ID)) {
            return;
        }

        try {
            const response = await fetch(window.location.href, { headers: { Accept: "text/html" }, cache: "no-store" });
            if (!response.ok) {
                return;
            }

            const page = new DOMParser().parseFromString(await response.text(), "text/html");
            const list = page.getElementById(this.LIST_ID);
            if (list) {
                document.getElementById(this.LIST_ID)?.replaceWith(document.importNode(list, true));
            }
        } catch (error) {
            console.error("The list of the access tokens could not be refreshed:", error);
        }
    }

    /**
     * Labels the button.
     * @param {HTMLElement} button - The button.
     * @param {string} icon - The icon.
     * @param {string} key - The key of the text.
     * @param {string} fallback - The text without a translation.
     */
    _label(button, icon, key, fallback) {
        webexpress.webui.Icon.label(button, icon, this._i18n(key, fallback));
    }

    /**
     * Translates a key of the core.
     * @param {string} key - The key.
     * @param {string} fallback - The text without a translation.
     * @returns {string} The text.
     */
    _i18n(key, fallback) {
        const qualified = "kleenestar.core:" + key;
        const text = webexpress.webui.I18N.translate(qualified);

        return text && text !== qualified ? text : fallback;
    }
};
