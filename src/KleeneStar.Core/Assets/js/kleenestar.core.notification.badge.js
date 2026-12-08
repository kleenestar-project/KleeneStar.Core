var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Shows the number of unread notifications on the bell in the header.
 *
 * The bell is a WebExpress dropdown without a badge. The server writes the unread count, as
 * the badge reads it ("7", "1.3K"), onto the entry that opens the notification center
 * (NotificationBellLinkFragment), and only when something is unread. The dropdown controller
 * copies that attribute onto the menu link it builds, so the entry carries it before and after
 * the controller has run. The count is copied onto the bell's container, which the controller
 * keeps while it rebuilds the button and menu inside it; the stylesheet draws the badge from
 * there.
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
     * Initializes the badge once the document has been parsed.
     */
    constructor() {
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", () => this.update());
        } else {
            this.update();
        }
    }

    /**
     * Copies the unread count from the center entry onto the bell, or removes the badge when
     * nothing is unread.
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
    }
};
