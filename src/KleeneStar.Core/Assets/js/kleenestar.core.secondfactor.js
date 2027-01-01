var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Asks for the second factor of a sign-in.
 *
 * The sign-in endpoint issues no credentials before the code of an account with a second factor
 * was accepted; it answers 401 with `secondFactor: { step }` instead. This middleware of the
 * transport answers that: it shows the dialog and sends the very same sign-in again with the
 * code. The login forms - the page, the dialog, the portal - neither know of it nor need a code
 * path for it, as with the framework's confirmation of privileged actions. A user who gives up
 * leaves the form with the refusal as it came.
 */
kleenestar.core.SecondFactor = new class {
    /**
     * Installs the middleware.
     */
    constructor() {
        this._dialog = null;

        webexpress.webui.Transport.intercept((next, url, init) => this._intercept(next, url, init));
    }

    /**
     * Returns the dialog, created with the first question.
     * @returns {kleenestar.core.SecondFactorDialog} The dialog.
     */
    get dialog() {
        this._dialog ??= new kleenestar.core.SecondFactorDialog();

        return this._dialog;
    }

    /**
     * Sends a request and answers the question for a second factor.
     * @param {function} next - Hands the request on.
     * @param {string} url - The request url.
     * @param {object} init - The fetch init.
     * @returns {Promise<object>} The result of the last attempt.
     */
    async _intercept(next, url, init) {
        const result = await next(url, init);
        const step = this._step(result);
        const credentials = step ? this._credentials(init) : null;

        if (!credentials) {
            return result;
        }

        // the setup on screen, which the code belongs to; a wrong code keeps it
        let setup = step.setup;

        const answer = await this.dialog.ask(step, async (code) => {
            const attempt = await next(url, Object.assign({}, init, { body: JSON.stringify(Object.assign({}, credentials, { code: code, setup: setup })) }));
            const asked = this._step(attempt);

            if (asked) {
                setup = asked.step === kleenestar.core.SecondFactorDialog.SETUP ? asked.setup || setup : undefined;
            }

            // a request that never arrived says nothing about the code
            return attempt.data ? {
                ok: attempt.ok,
                message: attempt.data.message,
                step: asked,
                recoveryCodes: attempt.data.recoveryCodes,
                result: attempt
            } : null;
        });

        return answer ? answer.result : result;
    }

    /**
     * Reads what a refused sign-in is missing.
     * @param {object} result - A transport result.
     * @returns {object|null} The step, or null when nothing is asked.
     */
    _step(result) {
        const step = result && !result.ok && result.status === 401 ? result.data?.secondFactor : null;

        return step && typeof step.step === "string" ? step : null;
    }

    /**
     * Reads the credentials a request was sent with. Only a request that carried a password is
     * one the code belongs to.
     * @param {object} init - The fetch init.
     * @returns {object|null} The body, or null when it is no sign-in.
     */
    _credentials(init) {
        if (init?.method !== "POST" || typeof init.body !== "string") {
            return null;
        }

        try {
            const body = JSON.parse(init.body);

            return body && typeof body.username === "string" && typeof body.password === "string" ? body : null;
        } catch (_) {
            return null;
        }
    }
};
