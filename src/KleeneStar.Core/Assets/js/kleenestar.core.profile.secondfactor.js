var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The card of the second factor on the profile's security page: `wx-kleenestar-second-factor`
 * on the host ProfileSecondFactorFragment renders, carrying the address of the endpoint
 * (data-uri). Its buttons name what they do (data-action): setup, codes, remove.
 *
 * The server asks for the password or a code before it changes anything; the framework's
 * transport shows that prompt by itself. The page is loaded again after a change, because the
 * card is rendered by the server.
 */
kleenestar.core.ProfileSecondFactorCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._uri = element.dataset.uri || "";
        this._buttons = Array.from(element.querySelectorAll("button[data-action]"));
        this._message = element.querySelector(".ks-second-factor-message");

        this._buttons.forEach((button) => button.addEventListener("click", () => this._run(button.dataset.action)));
    }

    /**
     * Runs what a button names, one at a time.
     * @param {string} action - setup, codes or remove.
     */
    async _run(action) {
        this._buttons.forEach((button) => { button.disabled = true; });
        this._message.textContent = "";

        try {
            const changed = action === "setup" ? await this._setup()
                : action === "codes" ? await this._renew()
                    : await this._remove();

            if (changed) {
                window.location.reload();
                return;
            }
        } finally {
            this._buttons.forEach((button) => { button.disabled = false; });
        }
    }

    /**
     * Sets the authenticator app up, or moves the second factor to another one.
     * @returns {Promise<boolean>} True when the second factor is in force.
     */
    async _setup() {
        const begun = await this._request("POST");

        if (!begun.ok) {
            return this._refuse(begun);
        }

        const step = { step: "setup", secret: begun.data.secret, uri: begun.data.uri };
        const answer = await kleenestar.core.SecondFactor.dialog.ask(step, async (code) => {
            const result = await this._request("PUT", { setup: begun.data.setup, code: code });

            return result.data ? {
                ok: result.ok,
                message: result.data.message,
                // the dialog keeps the QR code it shows and asks again - unless another window
                // began a new setup or completed it, which makes this one void (409)
                step: result.ok || result.status === 409 ? null : { step: "setup" },
                recoveryCodes: result.data.recoveryCodes
            } : null;
        });

        if (answer && !answer.ok) {
            this._message.textContent = answer.message;
        }

        return !!answer?.ok;
    }

    /**
     * Exchanges the recovery codes.
     * @returns {Promise<boolean>} True when there are new ones.
     */
    async _renew() {
        const result = await this._request("PATCH");

        if (!result.ok) {
            return this._refuse(result);
        }

        await kleenestar.core.SecondFactor.dialog.showCodes(result.data.recoveryCodes);

        return true;
    }

    /**
     * Removes the second factor.
     * @returns {Promise<boolean>} True when it is gone.
     */
    async _remove() {
        const result = await this._request("DELETE");

        return result.ok || this._refuse(result);
    }

    /**
     * Shows why something was refused. A prompt the user closed is no failure to report.
     * @param {object} result - The transport result.
     * @returns {boolean} Always false.
     */
    _refuse(result) {
        if (!webexpress.webui.Elevation.isChallenge(result)) {
            this._message.textContent = result.data?.message
                || this._i18n("kleenestar.core:secondfactor.refused", "This did not work. Please try again.");
        }

        return false;
    }

    /**
     * Sends a request to the endpoint.
     * @param {string} method - The method.
     * @param {object} [body] - The body.
     * @returns {Promise<object>} The transport result.
     */
    _request(method, body) {
        const init = { method: method, headers: { "Accept": "application/json" } };

        if (body) {
            init.headers["Content-Type"] = "application/json";
            init.body = JSON.stringify(body);
        }

        return webexpress.webui.Transport.request(this._uri, init);
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-second-factor", kleenestar.core.ProfileSecondFactorCtrl);
