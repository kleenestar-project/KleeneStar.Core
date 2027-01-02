import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.field.referenceselection.js", import.meta.url), "utf8");

/**
 * Creates an element that knows what the script asks of one.
 * @param {object} [dataset] - Its data attributes.
 * @returns {object} The element.
 */
function element(dataset = {}) {
    return Object.assign(new EventTarget(), {
        dataset,
        isConnected: true,
        parentElement: null,
        closest: () => null,
        querySelector: () => null,
        removeAttribute: () => {}
    });
}

/**
 * Creates the selection of the models, which depends on the type.
 * @param {object} options - The data attributes, the named items the server rendered and the form.
 * @returns {object} The selection, its host, the document and the addresses it asked.
 */
function setup({ dataset = {}, items = [], form = null } = {}) {
    const requests = [];
    const document = Object.assign(element(), { baseURI: "https://example.test/" });

    // what the script uses of the framework's selection
    class InputSelectionCtrl {
        constructor(host) {
            this._element = host;
            this._values = ["iphone"];
            this._items = items;
        }
        get value() { return this._values; }
        set value(values) { this._values = values; }
        get options() { return this._items; }
        set options(list) { this._items = list; }
        receiveData(term) { requests.push(new URL(this._buildUrl(term)).searchParams); }
        _buildUrl() { return "https://example.test/references"; }
        destroy() {}
    }

    const context = {
        document, URL, URLSearchParams,
        CSS: { escape: (text) => text },
        webexpress: {
            webapp: { InputSelectionCtrl },
            webui: {
                Event: { CHANGE_VALUE_EVENT: "value", SAVED_EVENT: "saved" },
                Html: { escape: (text) => text },
                Controller: { registerClass() {} }
            }
        }
    };
    runInNewContext(script + "\nthis.Selection = kleenestar.core.FieldReferenceSelectionCtrl;", context);

    const host = element();
    const target = Object.assign(element({ sources: JSON.stringify({ "Asset Type": "source_type" }), ...dataset }), {
        parentElement: host,
        closest: () => form
    });

    return { selection: new context.Selection(target), host, document, requests };
}

/**
 * Announces a save of a field edited in place, as it reaches the document.
 * @param {object} document - The document.
 * @param {string} field - The field that was saved.
 * @param {*} value - Its value.
 * @param {string} [type] - The event.
 */
function announce(document, field, value, type = "saved") {
    const event = Object.assign(new Event(type), { detail: { value } });

    Object.defineProperty(event, "target", { value: element({ sourceField: field }) });
    document.dispatchEvent(event);
}

const stored = { sourceValues: JSON.stringify({ source_type: "phone" }) };
const named = [{ id: "iphone", label: "MOB-16 · iPhone 17" }];

test("a reference edited in place asks with what the object stores, although no field is on the page", () => {
    const { requests } = setup({ dataset: stored });

    assert.equal(requests.at(-1).get("source_type"), "phone");
    assert.equal(requests.at(-1).get("selected"), "iphone");
});

test("a stored object keeps its name when the filter does not offer it", () => {
    const { selection } = setup({ dataset: stored, items: named });

    selection.options = [{ id: "pixel", label: "MOB-20 · Pixel" }];
    assert.deepEqual(Array.from(selection.options, (x) => x.label), ["MOB-20 · Pixel", "MOB-16 · iPhone 17"]);
});

test("an object the server does not name is shown as a dash and never as its id", () => {
    const id = "0da49861-e010-42a3-bad9-16b502e06e41";
    const { selection } = setup({ dataset: stored });

    selection.value = [id];
    selection.options = [];
    assert.deepEqual(Array.from(selection.options, (x) => [x.id, x.label]), [[id, "—"]]);
});

test("another field counts once it is saved, and the selection stays", () => {
    const { selection, document, requests } = setup({ dataset: stored, items: named });
    const before = requests.length;

    announce(document, "source_type", ["printer"], "value");
    announce(document, "source_type", ["chair"], "value");
    assert.equal(requests.length, before, "a value that is only being tried changes nothing");

    announce(document, "source_other", ["printer"]);
    assert.equal(requests.length, before, "a field the filter does not name changes nothing");

    announce(document, "source_type", ["tablet"]);
    assert.equal(requests.length, before + 1);
    assert.equal(requests.at(-1).get("source_type"), "tablet");
    assert.deepEqual(Array.from(selection.value), ["iphone"]);
});

test("a selection whose host left the page stops following", () => {
    const { host, document, requests } = setup({ dataset: stored });
    const before = requests.length;

    host.isConnected = false;
    announce(document, "source_type", "tablet");
    host.isConnected = true;
    announce(document, "source_type", "tablet");

    assert.equal(requests.length, before);
});

test("in a form the selection follows the field of the form", () => {
    const field = { matches: () => true, value: "phone" };
    const form = Object.assign(element(), { querySelector: () => field });
    const { selection, requests } = setup({ form });

    assert.equal(requests.at(-1).get("source_type"), "phone");

    selection.value = [];
    field.value = "tablet";
    form.dispatchEvent(new Event("value"));
    assert.equal(requests.at(-1).get("source_type"), "tablet");
});
