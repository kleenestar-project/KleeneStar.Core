import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.notification.badge.js", import.meta.url), "utf8");

/**
 * Runs the badge script with a controllable queue and a focused dropdown button.
 * @param {string} status - The connection state when the script starts.
 * @param {boolean} [open=false] - Whether a menu entry has keyboard focus.
 * @returns {object} The badge, queue events, local changes and focus history.
 */
function setup(status, open = false) {
    const changes = [];
    const focus = [];
    const document = new EventTarget();
    const window = new EventTarget();
    window.location = { href: "https://example.test/notifications" };
    window.setTimeout = (callback) => { window.restore = callback; };
    const center = {
        dataset: { bellDomain: "notifications", bellUri: "/api/bell" },
        getAttribute: () => null
    };
    const button = { id: "" };
    const entry = { id: "notification-1", focus: () => focus.push("entry") };
    const menu = { scrollTop: 0, contains: (element) => element === entry };
    const replacement = {
        isConnected: true,
        querySelector: (selector) => selector === "button" ? { focus: () => focus.push("button") } : menu,
        removeAttribute: () => {}
    };
    let bell = {
        isConnected: true,
        contains: (element) => element === button || element === entry,
        querySelector: () => open ? { scrollTop: 100 } : null,
        removeAttribute: () => {},
        replaceWith: (next) => {
            bell = next;
            document.activeElement = document.body;
        }
    };
    document.body = {};
    document.activeElement = open ? entry : button;
    document.getElementById = (id) => ({
        "notification-1": entry,
        "notification-center": center,
        "wx-header-notifications": bell
    })[id];
    document.importNode = () => replacement;

    /** Supplies a successful response containing a notification dropdown. */
    class DOMParser {
        /**
         * Returns the parsed bell with its notification center entry.
         * @returns {object} The response document.
         */
        parseFromString() {
            return { getElementById: () => ({ querySelector: () => center }) };
        }
    }

    /** Represents the subscription used to route changes to the notification controls. */
    class DataChangeSubscription {
        static CHANGED_TYPE = "changed";

        /**
         * Attaches the subscription to the test queue.
         * @returns {DataChangeSubscription} The active subscription.
         */
        attach() {
            return this;
        }
    }

    const webexpress = {
        webapp: {
            DataChangeSubscription,
            MessageQueue: { status, dispatchLocal: (payload) => changes.push(payload.domain) },
            Event: { CHANGE_STATUS_EVENT: "status" }
        },
        webui: {
            Transport: { request: async () => ({ ok: true, data: { text: "bell" } }) },
            NativeMenu: { show: () => focus.push("show") }
        }
    };
    const context = { document, window, webexpress, URL, DOMParser, AbortController };
    runInNewContext(script, context);

    return { badge: context.kleenestar.core.NotificationBadge, document, window, changes, focus, menu };
}

test("The first connection and each reconnect synchronize the bell and table.", () => {
    // arrange
    const { document, changes } = setup("connecting");

    // act
    for (const status of ["online", "offline", "connecting", "online"]) {
        document.dispatchEvent(new CustomEvent("status", { detail: { status } }));
    }

    // validation
    assert.deepEqual(changes, ["notifications", "notifications"]);
});

test("An existing connection and a restored page each synchronize once.", () => {
    // arrange
    const { window, changes } = setup("online");

    // act
    window.dispatchEvent(Object.assign(new Event("pageshow"), { persisted: false }));
    window.dispatchEvent(Object.assign(new Event("pageshow"), { persisted: true }));

    // validation
    assert.deepEqual(changes, ["notifications", "notifications"]);
});

test("Refreshing a closed dropdown preserves keyboard focus on its button.", async () => {
    // arrange
    const { badge, focus, window } = setup("connecting");

    // act
    await badge.refresh();
    window.restore?.();

    // validation
    assert.deepEqual(focus, ["button"]);
});

test("A user who moved focus during initialization keeps the new focus.", async () => {
    // arrange
    const { badge, document, window, focus } = setup("connecting");

    // act
    await badge.refresh();
    document.activeElement = { id: "another-control" };
    window.restore();

    // validation
    assert.deepEqual(focus, []);
});

test("An open menu restores the Escape target before showing and focusing its entry.", async () => {
    // arrange
    const { badge, window, focus, menu } = setup("connecting", true);

    // act
    await badge.refresh();
    window.restore();

    // validation
    assert.deepEqual(focus, ["button", "show", "entry"]);
    assert.equal(menu.scrollTop, 100);
});
