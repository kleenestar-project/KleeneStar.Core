var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Puts the identity providers in front of a sign-in when the installation accepts no other.
 *
 * The page says so in a meta tag that names the providers (WebIdentity/IdentityProviderSignIn);
 * without it the sign-in stays as the framework draws it. User name and password are folded away
 * as the emergency access, because only the administrator account has a password that is accepted.
 * This arranges the form and decides nothing: the server refuses every other password.
 */
kleenestar.core.SignIn = new class {
    /**
     * The name of the meta tag with the identity providers.
     */
    META_NAME = "kleenestar.signin.providers";

    /**
     * What the framework's login control marks its host with, as a card and inside a dialog.
     */
    HOST_SELECTOR = ".wx-login, .wx-login-plain";

    /**
     * Watches the page for sign-ins.
     */
    constructor() {
        new MutationObserver(() => this._update()).observe(document.documentElement, { childList: true, subtree: true });
        this._update();
    }

    /**
     * Arranges the sign-ins that are new on the page. A dialog moves the submit button into its
     * footer on its own time, so the button is looked at again with every change.
     */
    _update() {
        for (const host of document.querySelectorAll(this.HOST_SELECTOR)) {
            const form = host.querySelector("form");

            if (!form) {
                continue;
            }

            const emergency = form.querySelector(".ks-signin-emergency") ?? this._arrange(host, form);

            if (emergency) {
                this._syncSubmit(form, emergency);
            }
        }
    }

    /**
     * Reads the identity providers the page names.
     * @returns {Array<{label: string, uri: string}>} The providers, none when passwords are accepted.
     */
    _providers() {
        const meta = document.querySelector(`meta[name="${this.META_NAME}"]`);

        return meta ? JSON.parse(meta.content) : [];
    }

    /**
     * Arranges one sign-in: the providers first, then the choice to stay signed in, which counts
     * for both ways, then the folded password.
     * @param {HTMLElement} host - The host of the login control.
     * @param {HTMLFormElement} form - The form the control built.
     * @returns {HTMLDetailsElement|null} The folded part, or null when nothing is to be arranged.
     */
    _arrange(host, form) {
        const providers = this._providers();
        const username = this._row(form, form.elements.namedItem("username"));
        const password = this._row(form, form.elements.namedItem("password"));

        if (providers.length === 0 || !username || !password) {
            return null;
        }

        const remember = form.elements.namedItem("rememberMe");
        const links = this._links(providers);
        const emergency = document.createElement("details");
        const summary = document.createElement("summary");
        const hint = document.createElement("p");

        // the group of the framework names the providers of its own application, the portal has none
        form.querySelector(".wx-login-external")?.remove();
        username.before(links);

        summary.textContent = webexpress.webui.I18N.translate("kleenestar.core:signin.emergency.title");
        hint.className = "text-muted mt-3";
        hint.textContent = webexpress.webui.I18N.translate("kleenestar.core:signin.emergency.hint");
        emergency.className = "ks-signin-emergency mt-3";
        emergency.append(summary, hint, username, password);

        const submit = this._row(form, this._submit(form));

        if (submit) {
            emergency.append(submit);
        }

        form.append(emergency);
        emergency.addEventListener("toggle", () => this._syncSubmit(form, emergency));

        this._setTargets(links, remember?.checked ?? true);
        remember?.addEventListener("change", () => this._setTargets(links, remember.checked));

        // the framework puts the caret into the user name, which is folded away
        host.closest("dialog")?.addEventListener(webexpress.webui.Event.MODAL_SHOW_EVENT, () => {
            if (!emergency.open) {
                links.querySelector("a").focus({ preventScroll: true });
            }
        });

        return emergency;
    }

    /**
     * Creates the links to the identity providers.
     * @param {Array<{label: string, uri: string}>} providers - The providers.
     * @returns {HTMLElement} The group of links.
     */
    _links(providers) {
        const group = document.createElement("div");

        group.className = "ks-signin-providers d-grid gap-2 mb-3";

        for (const provider of providers) {
            const link = document.createElement("a");

            link.className = "btn btn-primary";
            link.setAttribute("href", provider.uri);
            webexpress.webui.Icon.label(link, "right-to-bracket",
                webexpress.webui.I18N.translate("webexpress.webui:login.external.submit").replace("{0}", provider.label));
            group.append(link);
        }

        return group;
    }

    /**
     * Completes the addresses of the links: back to the page the browser shows, and whether the
     * sign-in outlives the browser session.
     * @param {HTMLElement} links - The group of links.
     * @param {boolean} remember - Whether to stay signed in.
     */
    _setTargets(links, remember) {
        const page = new URL(window.location.href);

        // a failed attempt leaves its mark in the address, which must not come back with the next
        page.searchParams.delete("wx-auth-error");

        for (const link of links.querySelectorAll("a")) {
            const target = new URL(link.getAttribute("href"), window.location.href);

            target.searchParams.set("returnUrl", page.pathname + page.search);
            target.searchParams.set("failureUrl", page.pathname + page.search);
            target.searchParams.set("rememberMe", String(remember));
            link.setAttribute("href", target.pathname + target.search);
        }
    }

    /**
     * Shows the submit button of the password only together with the password. Inside the folded
     * part it follows by itself, in the footer of a dialog it does not.
     * @param {HTMLFormElement} form - The form.
     * @param {HTMLDetailsElement} emergency - The folded part.
     */
    _syncSubmit(form, emergency) {
        const submit = this._submit(form);

        if (submit) {
            submit.hidden = !emergency.open && !emergency.contains(submit);
        }
    }

    /**
     * Finds the submit button of a form, inside it or tied to it by its form attribute.
     * @param {HTMLFormElement} form - The form.
     * @returns {HTMLElement|null} The button.
     */
    _submit(form) {
        return Array.from(form.elements).find((element) => element.type === "submit") ?? null;
    }

    /**
     * Finds the row of a form a control stands in.
     * @param {HTMLFormElement} form - The form.
     * @param {HTMLElement|null} control - The control.
     * @returns {HTMLElement|null} The child of the form around the control, or null without one.
     */
    _row(form, control) {
        let row = control;

        while (row && row.parentElement !== form) {
            row = row.parentElement;
        }

        return row ?? null;
    }
};
