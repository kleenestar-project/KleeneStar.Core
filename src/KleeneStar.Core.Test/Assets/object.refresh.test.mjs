import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.object.refresh.js", import.meta.url), "utf8");

/**
 * Loads the refresh of the object views on a page that shows no object.
 * @returns {object} The refresh, the document and what the document listens to.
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
    const context = { document, window: {}, Element: class { }, webexpress: { webui: { Event } } };

    runInNewContext(script + "\nthis.refresh = kleenestar.core.ObjectRefresh;", context);

    return { refresh: context.refresh, document, listeners };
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
