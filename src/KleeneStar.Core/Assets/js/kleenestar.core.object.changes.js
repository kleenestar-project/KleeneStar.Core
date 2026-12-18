var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Tells the reader of an open object page that another person changed the object meanwhile.
 *
 * Every commit of a record is announced on WebExpress's data change channel with the object's
 * id. The refresh script (kleenestar.core.object.refresh.js) lays the new state over the page
 * and flashes what changed; this script asks the server who committed after the revision the
 * page knows and shows one pinned popup notification per person: a warning with the person's
 * picture, which stays until the reader closes it. The reader's own commits are left out by
 * the server, so a change made in another tab of the same account does not raise one.
 *
 * The notices are drawn by the popup notification control of the page
 * (webexpress.webapp.PopupNotificationCtrl), which is handed the notification through the
 * message queue's local dispatch, as WebExpress's own popup action does. They are not stored on
 * the server: they belong to this page and are gone with it. Each notice is keyed by object and
 * person, so a later change of the same person updates the notice on screen instead of adding
 * another one.
 */
kleenestar.core.ObjectChangeNotice = new class {
    /**
     * The meta tag a page names its object in.
     */
    META_NAME = "kleenestar.object";

    /**
     * The meta tag a page names the change channel domain of objects in.
     */
    DOMAIN_META_NAME = "kleenestar.object.domain";

    /**
     * The meta tag a page names the revision it was rendered at in.
     */
    REVISION_META_NAME = "kleenestar.object.revision";

    /**
     * The meta tag a page names the endpoint in that answers who changed the object.
     */
    CHANGES_META_NAME = "kleenestar.object.changes";

    /**
     * The wire type of a change announcement (DataChangedMessageTypes.Changed).
     */
    CHANGED_TYPE = "webexpress.webapp.data.changed";

    /**
     * The wire type of a popup notification (PopupNotificationMessageTypes.Show).
     */
    SHOW_TYPE = "webexpress.webapp.popup.show";

    /**
     * How long announcements are gathered before the server is asked, so the commits of one
     * action lead to one request.
     */
    SETTLE_MS = 300;

    /**
     * Constructor
     */
    constructor() {
        this._objectId = (this.meta(this.META_NAME) || "").toLowerCase() || null;
        this._domain = (this.meta(this.DOMAIN_META_NAME) || "").toLowerCase() || null;
        this._uri = this.meta(this.CHANGES_META_NAME);
        this._revision = parseInt(this.meta(this.REVISION_META_NAME) ?? "", 10);
        this._timer = null;
        this._running = false;
        this._again = false;
        this._queue = webexpress.webapp?.MessageQueue || null;

        if (!this._objectId || !this._domain || !this._uri || isNaN(this._revision) || !this._queue) {
            return;
        }

        if (typeof this._queue.register === "function") {
            this._queue.register((payload) => this.onMessage(payload));
        }

        if (typeof this._queue.subscribeDomains === "function") {
            this._queue.subscribeDomains([this._domain]);
        }
    }

    /**
     * Reads a meta tag of the page.
     * @param {string} name - The name of the tag.
     * @returns {string|null} The trimmed content, or null.
     */
    meta(name) {
        const content = (document.querySelector(`meta[name="${name}"]`)?.getAttribute("content") || "").trim();

        return content.length > 0 ? content : null;
    }

    /**
     * Follows an announcement of the data change channel: a change of the page's object - or of
     * objects in general, when the announcement names none - asks who made it.
     * @param {*} payload - The message.
     */
    onMessage(payload) {
        if (!payload || typeof payload !== "object" || payload.type !== this.CHANGED_TYPE) {
            return;
        }

        const domain = typeof payload.domain === "string" ? payload.domain.toLowerCase() : null;

        if (domain !== this._domain) {
            return;
        }

        const id = String(payload.itemId ?? payload.ItemId ?? "").trim().toLowerCase();

        if (id && id !== this._objectId) {
            return;
        }

        window.clearTimeout(this._timer);
        this._timer = window.setTimeout(() => this.ask(), this.SETTLE_MS);
    }

    /**
     * Asks the server who committed after the known revision and shows a notice per person.
     * One question at a time: an announcement that arrives meanwhile asks again afterwards, with
     * the revision the answer moved on to.
     * @returns {Promise<void>} Settles once the notices are shown.
     */
    async ask() {
        if (this._running) {
            this._again = true;
            return;
        }

        this._running = true;

        try {
            const result = await webexpress.webui.Transport.request(this.address(), { cache: "no-store", report: false });
            const data = result?.ok ? result.data : null;

            if (!data || typeof data !== "object") {
                return;
            }

            if (typeof data.revision === "number" && data.revision > this._revision) {
                this._revision = data.revision;
            }

            for (const notification of Array.isArray(data.notifications) ? data.notifications : []) {
                this.show(notification);
            }
        } catch (error) {
            console.error("Asking who changed the object failed", error);
        } finally {
            this._running = false;

            if (this._again) {
                this._again = false;
                this.ask();
            }
        }
    }

    /**
     * Hands a notification to the popup notification control of the page.
     * @param {object} notification - The notification the server described.
     */
    show(notification) {
        if (!notification || !notification.id) {
            return;
        }

        if (typeof this._queue.dispatchLocal === "function") {
            this._queue.dispatchLocal({ type: this.SHOW_TYPE, notification: notification });
        }
    }

    /**
     * Builds the address of the question, on the origin the page was served from: the meta tag
     * carries the server's external address, which is the same server.
     * @returns {string} The address.
     */
    address() {
        const url = new URL(this._uri, window.location.href);

        url.searchParams.set("id", this._objectId);
        url.searchParams.set("after", String(this._revision));

        return window.location.origin + url.pathname + url.search;
    }
};
