var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Keeps the header dropdown and its unread count in sync with the notification center.
 * The WebExpress message queue announces changes to the signed-in user's notifications.
 * Each browser loads the localized menu for its own session.
 */
kleenestar.core.NotificationBadge = new class {
    /**
     * The id of the header's notification dropdown.
     */
    BELL_ID = "wx-header-notifications";

    /**
     * The id of the entry that opens the notification center.
     */
    CENTER_ITEM_ID = "notification-center";

    /**
     * The attribute carrying the unread count on the entry.
     */
    UNREAD_ATTRIBUTE = "data-unread";

    /**
     * The attribute the stylesheet draws the badge from on the bell.
     */
    BADGE_ATTRIBUTE = "data-ks-unread";

    /**
     * Initializes the badge once the server markup is available.
     */
    constructor() {
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", () => this.connect());
        } else {
            this.connect();
        }
    }

    /**
     * Synchronizes the bell and table when the queue connects or the browser restores the page.
     * @returns {void}
     */
    connect() {
        const center = document.getElementById(this.CENTER_ITEM_ID);
        const domain = center?.dataset.bellDomain;
        const queue = webexpress.webapp?.MessageQueue;

        this.update();

        if (!domain || !center.dataset.bellUri || !queue || !webexpress.webapp.DataChangeSubscription) {
            return;
        }

        this._uri = new URL(center.dataset.bellUri, window.location.href).pathname;
        const { DataChangeSubscription } = webexpress.webapp;
        this._subscription = new DataChangeSubscription([domain], () => this.refresh()).attach();

        // shared catch-up for the dropdown and any open notification table
        const catchUp = () => queue.dispatchLocal({ type: DataChangeSubscription.CHANGED_TYPE, domain });

        // changes between server rendering and the first subscription
        document.addEventListener(webexpress.webapp.Event.CHANGE_STATUS_EVENT, (event) => {
            if (event.detail?.status === "online") {
                catchUp();
            }
        });

        if (queue.status === "online") {
            catchUp();
        }

        window.addEventListener("pageshow", (event) => {
            if (event.persisted) {
                catchUp();
            }
        });
    }

    /**
     * Replaces the dropdown while preserving its open state, scroll position and keyboard focus.
     * @returns {Promise<void>} Resolves after the dropdown has been refreshed.
     */
    async refresh() {
        const bell = document.getElementById(this.BELL_ID);

        if (!bell) {
            return;
        }

        this._request?.abort();
        this._request = new AbortController();
        const signal = this._request.signal;
        const result = await webexpress.webui.Transport.request(this._uri, { signal, cache: "no-store", report: false });

        if (signal.aborted || !result?.ok || typeof result.data?.text !== "string" || !bell.isConnected) {
            return;
        }

        const page = new DOMParser().parseFromString(result.data.text, "text/html");
        const current = page.getElementById(this.BELL_ID);

        if (!current?.querySelector(`#${this.CENTER_ITEM_ID}`)) {
            return;
        }

        const menu = bell.querySelector(".dropdown-menu:popover-open");
        const scrollTop = menu?.scrollTop;
        const hadFocus = bell.contains(document.activeElement);
        const focusedId = hadFocus ? document.activeElement.id : null;
        const replacement = document.importNode(current, true);
        bell.replaceWith(replacement);
        this.update();

        if (menu || hadFocus) {
            // controller initialization after insertion
            window.setTimeout(() => {
                if (!replacement.isConnected || document.activeElement !== document.body) {
                    return;
                }

                // native focus restoration on Escape uses the element focused before opening
                if (hadFocus) {
                    replacement.querySelector("button")?.focus({ preventScroll: true });
                }

                const next = replacement.querySelector(".dropdown-menu");
                if (menu && next) {
                    webexpress.webui.NativeMenu.show(next);
                    next.scrollTop = scrollTop;

                    const item = focusedId ? document.getElementById(focusedId) : null;
                    if (item && next.contains(item)) {
                        item.focus({ preventScroll: true });
                    }
                }
            }, 0);
        }
    }

    /**
     * Synchronizes the bell and the notification center sidebar with the same unread count.
     * Both badges disappear when the last unread notification has been opened.
     * @returns {void}
     */
    update() {
        const bell = document.getElementById(this.BELL_ID);

        if (!bell) {
            return;
        }

        const unread = document.getElementById(this.CENTER_ITEM_ID)?.getAttribute(this.UNREAD_ATTRIBUTE);

        if (unread) {
            bell.setAttribute(this.BADGE_ATTRIBUTE, unread);
        } else {
            bell.removeAttribute(this.BADGE_ATTRIBUTE);
        }

        const link = document.getElementById("notification-read-all");
        if (!link) {
            return;
        }

        let badge = link.querySelector(".wx-sidebar-badge");
        if (!unread) {
            badge?.remove();
            return;
        }

        if (!badge) {
            badge = document.createElement("span");
            badge.className = "wx-sidebar-badge badge text-bg-primary";
            link.appendChild(badge);
        }

        badge.textContent = unread;
    }
};
