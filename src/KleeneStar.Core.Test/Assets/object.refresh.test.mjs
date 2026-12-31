import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.object.refresh.js", import.meta.url), "utf8");

/**
 * Loads the refresh of the object views on a page that shows no object.
 * @returns {object} The refresh, the page, what the document listens to and the framework.
 */
function load() {
    const listeners = new Map();
    const document = {
        documentElement: { hasAttribute: () => false },
        body: {},
        activeElement: null,
        querySelector: () => null,
        addEventListener: (type, listener) => listeners.set(type, listener)
    };
    const Event = { DATA_ARRIVED_EVENT: "arrived", UPLOAD_SUCCESS_EVENT: "uploaded", SAVED_EVENT: "saved", END_INLINE_EDIT_EVENT: "ended" };
    const webexpress = { webui: { Event } };
    const window = {};
    const context = { document, window, URL, Element: class { }, webexpress };

    runInNewContext(script + "\nthis.refresh = kleenestar.core.ObjectRefresh;", context);

    return { refresh: context.refresh, document, window, listeners, webexpress };
}

/**
 * Creates a planned replacement of an element.
 * @param {boolean} editing - Whether a field in it is being edited in place.
 * @param {Array<object>} [inside] - The elements in it.
 * @returns {object} The replacement.
 */
function replacement(editing, inside = []) {
    return {
        live: {
            querySelector: (selector) => (editing && selector === ".wx-smart-edit > form" ? {} : null),
            contains: (element) => inside.includes(element)
        }
    };
}

test("a change waits for a field edited in place, although a dialog of its editor has the focus", () => {
    const { refresh, document, listeners } = load();
    let tries = 0;

    document.activeElement = { name: "a button of the add-on dialog" };

    assert.equal(refresh.defer([replacement(false), replacement(true)], () => tries++), true);
    assert.equal(tries, 0);

    listeners.get("ended")();
    assert.equal(tries, 1);
});

test("a change waits for the element with the focus and for nothing else", () => {
    const { refresh, document } = load();
    const active = { addEventListener: (type, listener) => { active[type] = listener; } };
    let tries = 0;

    document.activeElement = active;

    assert.equal(refresh.defer([replacement(false)], () => tries++), false);
    assert.equal(refresh.defer([replacement(false, [active])], () => tries++), true);

    active.focusout();
    assert.equal(tries, 1);
});

/**
 * Submits a dialog on the page of an object.
 * @param {string} mode - The mode of the form.
 * @param {string} id - The object the form is about.
 * @param {object} response - The answer of the server.
 * @returns {Promise<Array<string>>} What the page did.
 */
async function submit(mode, id, response) {
    const { refresh, document, window, listeners, webexpress } = load();
    const done = [];

    Object.assign(window, {
        setTimeout,
        location: {
            href: "http://localhost/issue/DEV-1",
            origin: "http://localhost",
            replace: (uri) => done.push(uri),
            reload: () => done.push("reload")
        }
    });
    document.querySelector = (selector) => (selector === 'meta[name="kleenestar.object"]' ? { getAttribute: () => "ID-1" } : null);
    webexpress.webui.Controller = { getInstanceByElement: () => ({ mode }) };
    refresh.quiet = () => { };

    const form = { dataset: { id }, closest: () => ({ querySelector: () => null }), querySelector: () => null };

    listeners.get("uploaded")({ detail: { form, response } });
    await new Promise((resolve) => setTimeout(resolve, 5));

    return done;
}

test("the page of a deleted object goes on to the page the answer names, on its own origin", async () => {
    assert.deepEqual(await submit("delete", "id-1", { uri: "https://public.test/documents/DEV" }), ["http://localhost/documents/DEV"]);
});

test("the page stays when another object is deleted or the answer names no page", async () => {
    assert.deepEqual(await submit("delete", "id-2", { uri: "/documents/DEV" }), []);
    assert.deepEqual(await submit("delete", "id-1", {}), []);
});

test("an edit of the object reloads its page, whatever address the answer names", async () => {
    assert.deepEqual(await submit("edit", "id-1", { uri: "/documents/DEV" }), ["reload"]);
});
