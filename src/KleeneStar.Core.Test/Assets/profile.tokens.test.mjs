import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.profile.tokens.js", import.meta.url), "utf8");

/**
 * Runs the script beside a form that shows its message and a submit button.
 * @param {Array<string>} classes - The classes of the form.
 * @returns {object} The document, the form, its message, its buttons and the element in focus.
 */
function setup(classes) {
    const document = new EventTarget();
    const state = { focused: null };

    document.getElementById = () => null;
    document.createElement = (name) => ({
        name,
        setAttribute: () => {},
        addEventListener: () => {},
        focus() { state.focused = this; }
    });

    const banner = {
        textContent: "",
        children: [],
        replaceChildren(...children) { this.children = children; }
    };
    const buttons = [{ remove: () => buttons.splice(0, 1) }];
    const names = new Set(classes);
    const form = {
        classList: { contains: (name) => names.has(name), add: (name) => names.add(name) },
        querySelector: (selector) => selector === ".wx-restform-confirm" ? banner : null,
        querySelectorAll: (selector) => selector === "button[type='submit']" ? [...buttons] : []
    };
    const webexpress = {
        webui: {
            Event: { UPLOAD_SUCCESS_EVENT: "saved" },
            I18N: { translate: (key) => key },
            Icon: { label: (button, icon, text) => { button.textContent = text; } }
        }
    };

    runInNewContext(script, { document, webexpress, setTimeout, clearTimeout });

    return { document, form, banner, buttons, names, state };
}

/**
 * Answers a submit the way the form does: the event first, its message afterwards.
 * @param {object} page - The page of setup.
 * @param {string|null} message - The message of the server.
 */
async function answer(page, message) {
    page.document.dispatchEvent(new CustomEvent("saved", { detail: { form: page.form, response: { message } } }));
    page.banner.textContent = message ?? "";
    await new Promise((resolve) => setTimeout(resolve, 60));
}

test("A created token leaves the secret and nothing to submit again.", async () => {
    // arrange
    const page = setup(["wx-kleenestar-token-add"]);

    // act
    await answer(page, "secret");

    // validation
    assert.equal(page.buttons.length, 0);
    assert.ok(page.names.has("wx-kleenestar-token-created"));
    assert.deepEqual(page.banner.children.map((x) => x.name), ["p", "code", "button"]);
    assert.equal(page.banner.children[1].textContent, "secret");
    assert.equal(page.state.focused, page.banner.children[2]);
});

test("Another form, and an answer without a secret, keep their submit button.", async () => {
    for (const [classes, message] of [[["wx-form"], "secret"], [["wx-kleenestar-token-add"], null]]) {
        // arrange
        const page = setup(classes);

        // act
        await answer(page, message);

        // validation
        assert.equal(page.buttons.length, 1);
        assert.ok(!page.names.has("wx-kleenestar-token-created"));
    }
});
