var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The dialog of the second factor. It asks for the code of the authenticator app, sets the app
 * up with a QR code, and shows the recovery codes the one time they exist in readable form.
 *
 * The dialog knows nothing of who asks: the sign-in and the profile hand it a step and a
 * function that sends the code. Every text is set as text; nothing typed or shown here
 * outlives the dialog.
 */
kleenestar.core.SecondFactorDialog = class extends webexpress.webui.ModalCtrl {
    /**
     * The step that asks for a code.
     */
    static CODE = "code";

    /**
     * The step that sets the authenticator app up.
     */
    static SETUP = "setup";

    /**
     * How long a button says that something was copied.
     */
    static COPIED_MS = 2000;

    /**
     * Owns a dialog outside the caller's DOM, so it overlays whatever asked for it - the
     * sign-in dialog included.
     */
    constructor() {
        super(document.createElement("dialog"));

        this._form = document.createElement("form");
        this._form.id = this._element.id + "-form";
        this._form.noValidate = true;
        this._submitButton = document.createElement("button");
        this._error = document.createElement("p");
        this._input = null;
        this._send = null;
        this._resolve = null;
        this._outcome = null;
        this._pending = false;
        this._kind = null;

        this._submitButton.type = "submit";
        this._submitButton.className = "btn btn-primary";
        // the button sits on the footer bar, outside the form, and still submits it
        this._submitButton.setAttribute("form", this._form.id);
        this._error.className = "text-danger mt-2 mb-0";
        this._error.setAttribute("role", "alert");
        this._error.hidden = true;

        this._form.addEventListener("input", () => { this._error.hidden = true; });
        this._form.addEventListener("submit", (event) => {
            event.preventDefault();
            this._submit();
        });
        this._element.addEventListener("close", () => {
            // the browser delivers close as a task of its own; a dialog reopened in the
            // meantime belongs to the next question
            if (!this._element.open) {
                this._settle();
            }
        });

        document.body.appendChild(this._element);
    }

    /**
     * Asks for a code until it is accepted or the user gives up.
     * @param {object} step - What is asked: { step, secret, uri, setup }.
     * @param {function(string): Promise<object>} send - Sends a code. Answers
     *     { ok, message, step, recoveryCodes, result }: a step asks again, neither ok nor a
     *     step ends the question.
     * @returns {Promise<object|null>} The last answer, or null when the user gave up.
     */
    ask(step, send) {
        if (this._resolve) {
            return Promise.resolve(null);
        }

        this._send = send;
        this._outcome = null;
        this._renderStep(step);

        return this._open();
    }

    /**
     * Shows recovery codes.
     * @param {string[]} codes - The codes.
     * @returns {Promise<null>} Resolves when the dialog is closed.
     */
    showCodes(codes) {
        if (this._resolve) {
            return Promise.resolve(null);
        }

        this._outcome = null;
        this._renderCodes(codes);

        return this._open();
    }

    /**
     * Keeps the dialog open while a code is on its way, so the answer has a place to go.
     */
    hide() {
        if (!this._pending) {
            super.hide();
        }
    }

    /**
     * Opens the dialog and waits for it to close.
     * @returns {Promise<object|null>} The outcome.
     */
    _open() {
        return new Promise((resolve) => {
            this._resolve = resolve;
            this.openerIcon = webexpress.webui.Icon.create("shield-halved");
            this.show();
            (this._input || this._submitButton).focus({ preventScroll: true });
        });
    }

    /**
     * Hands the outcome to whoever asked, once, and forgets what the dialog showed.
     */
    _settle() {
        const resolve = this._resolve;
        const outcome = this._outcome;

        this._resolve = null;
        this._outcome = null;
        this._send = null;
        this._input = null;
        this._form.replaceChildren();
        this._bodyDiv.replaceChildren();

        if (resolve) {
            resolve(outcome);
        }
    }

    /**
     * Shows what a step asks for.
     * @param {object} step - { step, secret, uri }.
     */
    _renderStep(step) {
        const setup = step.step === kleenestar.core.SecondFactorDialog.SETUP;
        const parts = [];

        this._kind = step.step;

        this._titleHeading.textContent = setup
            ? this._text("secondfactor.setup.title", "Set up two-factor sign-in")
            : this._text("secondfactor.code.title", "Enter your code");

        if (setup) {
            parts.push(
                this._paragraph(this._text("secondfactor.setup.scan", "Scan the code with an authenticator app on your phone, then enter the six digits it shows.")),
                this._qrCode(step.uri),
                this._paragraph(this._text("secondfactor.setup.secret", "If you cannot scan it, enter this key in the app:"), "mb-1"),
                this._secret(step.secret));
        } else {
            parts.push(this._paragraph(this._text("secondfactor.code.hint", "Open your authenticator app and enter the six digits it shows for this account.")));
        }

        parts.push(this._field());

        if (!setup) {
            parts.push(this._paragraph(this._text("secondfactor.code.lost", "Phone not at hand? Enter one of your recovery codes instead."), "form-text mb-0"));
        }

        parts.push(this._error);
        this._error.hidden = true;
        this._form.replaceChildren(...parts);
        this._bodyDiv.replaceChildren(this._form);

        this._label(this._submitButton, "check", setup
            ? this._text("secondfactor.setup.submit", "Activate")
            : this._text("secondfactor.code.submit", "Confirm"));
        this._label(this._cancelButton, "xmark", this._text("secondfactor.cancel", "Cancel"));
        this._cancelButton.hidden = false;
        this._footerDiv.replaceChildren(this._submitButton, this._cancelButton);
    }

    /**
     * Shows recovery codes with the ways to keep them.
     * @param {string[]} codes - The codes.
     */
    _renderCodes(codes) {
        this._titleHeading.textContent = this._text("secondfactor.codes.title", "Keep your recovery codes");

        const list = document.createElement("ol");
        list.className = "ks-recovery-codes";
        for (const code of codes) {
            const item = document.createElement("li");
            item.textContent = code;
            list.appendChild(item);
        }

        const copy = this._button("copy", "secondfactor.codes.copy", "Copy");
        let timer = null;
        copy.setAttribute("aria-live", "polite");
        copy.addEventListener("click", async () => {
            const copied = await this._copy(codes.join("\n"), list);

            clearTimeout(timer);
            if (copied) {
                this._label(copy, "check", this._text("secondfactor.codes.copied", "Copied"));
            } else {
                this._label(copy, "triangle-exclamation", this._text("secondfactor.codes.failed", "Press Ctrl+C to copy"));
            }
            timer = setTimeout(() => this._label(copy, "copy", this._text("secondfactor.codes.copy", "Copy")), kleenestar.core.SecondFactorDialog.COPIED_MS);
        });

        const save = this._button("download", "secondfactor.codes.save", "Save as file");
        save.addEventListener("click", () => this._save(codes));

        const actions = document.createElement("div");
        actions.className = "d-flex flex-wrap gap-2";
        actions.append(copy, save);

        this._input = null;
        this._form.replaceChildren(
            this._paragraph(this._text("secondfactor.codes.hint", "Each code signs you in once if you lose your phone. Keep them where only you can reach them. They are not shown again.")),
            list,
            actions);
        this._bodyDiv.replaceChildren(this._form);

        this._send = null;
        this._label(this._submitButton, "check", this._text("secondfactor.codes.done", "I have saved the codes"));
        this._footerDiv.replaceChildren(this._submitButton);
    }

    /**
     * Sends the code, or closes the dialog once the recovery codes were read.
     */
    async _submit() {
        if (this._pending || !this._resolve) {
            return;
        }

        if (!this._send) {
            this.hide();
            return;
        }

        const code = this._input.value.trim();

        if (code.length === 0) {
            this._fail(this._text("secondfactor.code.missing", "Enter the code."));
            return;
        }

        this._pending = true;
        this._submitButton.disabled = true;
        this._cancelButton.disabled = true;

        let answer;
        try {
            answer = await this._send(code);
        } catch (error) {
            console.error("The code could not be sent:", error);
            answer = null;
        }

        this._pending = false;
        this._submitButton.disabled = false;
        this._cancelButton.disabled = false;

        if (!answer) {
            this._fail(this._text("secondfactor.failed", "The code could not be sent. Please try again."));
            return;
        }

        if (answer.ok || !answer.step) {
            this._outcome = answer;

            if (answer.ok && Array.isArray(answer.recoveryCodes) && answer.recoveryCodes.length > 0) {
                this._renderCodes(answer.recoveryCodes);
                this._submitButton.focus({ preventScroll: true });
                return;
            }

            this.hide();
            return;
        }

        if (answer.step.secret || answer.step.step !== this._kind) {
            // the setup was started anew, so the app needs the new code, or another window
            // completed it, so the QR code on screen is worth nothing any more
            this._renderStep(answer.step);
        }

        this._fail(answer.message || this._text("secondfactor.failed", "The code could not be sent. Please try again."));
    }

    /**
     * Shows why a code was refused and asks for the next one.
     * @param {string} message - The reason.
     */
    _fail(message) {
        this._error.textContent = message;
        this._error.hidden = false;
        this._input.value = "";
        this._input.focus({ preventScroll: true });
    }

    /**
     * Builds the input of the code with its label.
     * @returns {HTMLElement} The group.
     */
    _field() {
        const input = document.createElement("input");
        input.id = this._element.id + "-code";
        input.type = "text";
        input.className = "form-control ks-second-factor-code";
        // lets the browser offer the code, and phones show the digits
        input.autocomplete = "one-time-code";
        input.setAttribute("inputmode", "numeric");
        input.setAttribute("spellcheck", "false");
        input.maxLength = 32;

        const label = document.createElement("label");
        label.className = "form-label";
        label.setAttribute("for", input.id);
        label.textContent = this._text("secondfactor.code.label", "Code");

        const group = document.createElement("div");
        group.className = "mb-2";
        group.append(label, input);

        this._input = input;

        return group;
    }

    /**
     * Builds the QR code with the framework's barcode control.
     * @param {string} uri - The address the authenticator app reads.
     * @returns {HTMLElement} The host of the code.
     */
    _qrCode(uri) {
        const host = document.createElement("div");
        host.className = "wx-webui-barcode ks-second-factor-qr";
        host.dataset.value = uri || "";
        host.dataset.type = "qr";
        // the lowest error correction holds the longest address, and a screen has no stains;
        // TimeBasedCode.MaximumUriLength is its limit
        host.dataset.level = "L";
        host.dataset.module = "4";
        host.dataset.text = "false";

        const frame = document.createElement("div");
        frame.className = "text-center mb-3";
        frame.appendChild(host);
        webexpress.webui.Controller.createInstances(frame);

        return frame;
    }

    /**
     * Shows the key in groups of four, the way people type it.
     * @param {string} secret - The key.
     * @returns {HTMLElement} The element.
     */
    _secret(secret) {
        const code = document.createElement("code");
        code.className = "ks-second-factor-secret mb-3";
        code.textContent = (secret || "").replace(/(.{4})(?=.)/g, "$1 ");

        return code;
    }

    /**
     * Creates a paragraph.
     * @param {string} text - The text.
     * @param {string} [css] - The classes.
     * @returns {HTMLElement} The paragraph.
     */
    _paragraph(text, css) {
        const paragraph = document.createElement("p");
        paragraph.textContent = text;
        if (css) {
            paragraph.className = css;
        }

        return paragraph;
    }

    /**
     * Creates a button of the recovery codes.
     * @param {string} icon - The icon.
     * @param {string} key - The key of the label.
     * @param {string} fallback - The label without a translation.
     * @returns {HTMLButtonElement} The button.
     */
    _button(icon, key, fallback) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm btn-secondary";
        this._label(button, icon, this._text(key, fallback));

        return button;
    }

    /**
     * Labels a button.
     * @param {HTMLElement} button - The button.
     * @param {string} icon - The icon.
     * @param {string} text - The label.
     */
    _label(button, icon, text) {
        webexpress.webui.Icon.label(button, icon, text);
    }

    /**
     * Copies a text. The clipboard of the browser exists on https and localhost only; an
     * installation reached over plain http copies the selected text instead.
     * @param {string} text - The text.
     * @param {HTMLElement} element - The element showing it.
     * @returns {Promise<boolean>} True when the text is in the clipboard.
     */
    async _copy(text, element) {
        if (navigator.clipboard?.writeText) {
            try {
                await navigator.clipboard.writeText(text);
                return true;
            } catch (_) {
                // refused by the browser; the selection is the other way
            }
        }

        window.getSelection?.()?.selectAllChildren(element);

        try {
            return document.execCommand("copy") === true;
        } catch (_) {
            return false;
        }
    }

    /**
     * Hands the recovery codes to the browser as a text file.
     * @param {string[]} codes - The codes.
     */
    _save(codes) {
        const address = URL.createObjectURL(new Blob([codes.join("\r\n") + "\r\n"], { type: "text/plain" }));
        const link = document.createElement("a");
        link.href = address;
        link.download = "kleenestar-recovery-codes.txt";
        link.click();
        setTimeout(() => URL.revokeObjectURL(address), 1000);
    }

    /**
     * Translates a key of the core.
     * @param {string} key - The key.
     * @param {string} fallback - The text without a translation.
     * @returns {string} The text.
     */
    _text(key, fallback) {
        return this._i18n("kleenestar.core:" + key, fallback);
    }
};
