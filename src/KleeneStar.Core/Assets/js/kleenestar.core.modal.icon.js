var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Gives a dialog the icon of the page it loaded when the button that opened it lent none.
 *
 * A dialog shows the icon of its opener in front of its title (the dialog's openerIcon). The
 * form dialog every add, edit and delete loads its page into is authored without an icon, and
 * an opener without one - the header's create button is text only - left it with the generic
 * dialog glyph of the style sheet. The page loaded into the dialog names its own icon in its
 * head (PageIconFragment); once the dialog has the page, that icon is lent to it for this
 * opening, the way an opener's would be, so closing takes it away again. A dialog authored
 * with an icon, or opened by a button with one, keeps what it has.
 *
 * The arrival of a page is dispatched on the dialog without bubbling; the listener sits in
 * the capture phase of the document, which every event passes on its way down.
 */
kleenestar.core.ModalIcon = new class {
    /**
     * The meta tag a page names the css classes of its icon in.
     */
    META_NAME = "kleenestar.page.icon";

    /**
     * The meta tag a page names the address of its icon in when the icon is a picture.
     */
    IMAGE_META_NAME = "kleenestar.page.icon.image";

    /**
     * Listens for pages arriving in dialogs.
     */
    constructor() {
        document.addEventListener(webexpress.webui.Event.DATA_ARRIVED_EVENT, (event) => this._onArrived(event), true);
    }

    /**
     * Lends the dialog the icon of the page it has just loaded, unless it shows one already.
     * @param {CustomEvent} event - The arrival event of the dialog.
     */
    _onArrived(event) {
        const dialog = event.target;
        const response = event.detail?.response;
        if (!(dialog instanceof HTMLDialogElement) || typeof response !== "string") {
            return;
        }

        const instance = webexpress.webui.Controller.getInstanceByElement(dialog);
        if (!instance || !("openerIcon" in instance) || instance.openerIcon) {
            return;
        }

        const icon = this._pageIcon(response);
        if (icon) {
            // the dialog ignores the icon when it was authored with one of its own
            instance.openerIcon = icon;
        }
    }

    /**
     * Builds the icon element a loaded page names in its head.
     * @param {string} response - The markup of the loaded page.
     * @returns {HTMLElement|null} The icon, or null when the page names none.
     */
    _pageIcon(response) {
        const doc = new DOMParser().parseFromString(response, "text/html");
        const classes = doc.querySelector(`meta[name="${this.META_NAME}"]`)?.getAttribute("content")?.trim();
        if (classes) {
            const i = document.createElement("i");
            i.className = classes;
            return i;
        }

        const src = doc.querySelector(`meta[name="${this.IMAGE_META_NAME}"]`)?.getAttribute("content")?.trim();
        if (src) {
            const img = document.createElement("img");
            img.className = "wx-icon";
            img.src = src;
            img.alt = "";
            return img;
        }

        return null;
    }
};
