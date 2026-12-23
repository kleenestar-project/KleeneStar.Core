import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.field.cascadingreference.js", import.meta.url), "utf8");

/**
 * Creates an element that knows what the script asks of one.
 * @returns {object} The element.
 */
function element() {
    const target = new EventTarget();
    return Object.assign(target, { dataset: {}, className: "", textContent: "", disabled: false, append() {}, setAttribute() {} });
}

/**
 * Runs the script with two levels and a transport the test answers.
 * @returns {object} The rows of the picker and the open requests.
 */
function setup() {
    const requests = [];
    const input = Object.assign(element(), { value: "" });
    const host = Object.assign(element(), {
        dataset: { levels: JSON.stringify([{ name: "Site" }, { name: "Room" }]), uri: "/api", loadError: "failed", unavailableLabel: "?" },
        querySelector: () => input
    });
    const context = {
        document: { createElement: element, baseURI: "https://example.test/" },
        CustomEvent: class extends Event {},
        URL, AbortController, setTimeout, clearTimeout,
        webexpress: { webui: {
            Ctrl: class {},
            Event: { CHANGE_VALUE_EVENT: "value" },
            Controller: { registerClass() {} },
            Transport: { request: (url) => new Promise((resolve) => requests.push({ url, resolve })) }
        } },
        kleenestar: { core: { Choice: { create: () => Object.assign(element(), { value: "", choices: [] }) } } }
    };
    runInNewContext(script + "\nthis.Picker = kleenestar.core.CascadingReferenceCtrl;", context);
    const picker = new context.Picker(host);
    const answer = async (...ids) => {
        requests.splice(0).forEach((x) => x.resolve({ ok: true, data: { items: ids.map((id) => ({ id, text: id })) } }));
        await new Promise((resolve) => setImmediate(resolve));
    };
    const fail = async () => {
        requests.splice(0).forEach((x) => x.resolve({ ok: false, status: 500 }));
        await new Promise((resolve) => setImmediate(resolve));
    };
    const ids = (row) => Array.from(row.select.choices, (x) => x.value);
    return { picker, rows: picker.rows, answer, fail, ids };
}

test("the choices of a level go as soon as its parent changes", async () => {
    const { picker, rows, answer, ids } = setup();
    await answer("a", "b");
    picker.selectObject(0, "a");
    await answer("a1", "a2");
    assert.deepEqual(ids(rows[1]), ["a1", "a2"]);

    picker.selectObject(0, "b");
    assert.deepEqual(ids(rows[1]), [], "the rooms of the former site are gone before the answer");
    await answer("b1");
    assert.deepEqual(ids(rows[1]), ["b1"]);
});

test("a failed load leaves no old choices, and a search keeps them until its answer", async () => {
    const { picker, rows, answer, fail, ids } = setup();
    await answer("a");
    picker.selectObject(0, "a");
    await answer("a1", "a2");

    picker.load(1);
    assert.deepEqual(ids(rows[1]), ["a1", "a2"], "a search does not empty the list first");
    await fail();
    assert.deepEqual(ids(rows[1]), []);
    assert.equal(rows[1].status.textContent, "failed");
});
