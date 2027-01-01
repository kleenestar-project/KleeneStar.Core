import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.choice.js", import.meta.url), "utf8");

/**
 * Creates a choice and returns the settings the framework's selection was asked for.
 * @param {object} options - The settings of the choice.
 * @returns {object} The settings handed on.
 */
function settings(options) {
    let asked = null;
    const context = { webexpress: { webui: { InputSelectionCtrl: { create: (x) => { asked = x; } } } } };
    runInNewContext(script + "\nthis.Choice = kleenestar.core.Choice;", context);
    context.Choice.create(options);
    return asked;
}

test("a choice stays chosen unless it is optional", () => {
    assert.equal(settings({ label: "Column" }).stickySelection, true);
    assert.equal(settings({ label: "Column", optional: true }).stickySelection, false);
});

test("a choice hands on its settings and shows its label while nothing is chosen", () => {
    const search = () => { };
    const asked = settings({ label: "Room", className: "wide", choices: ["a"], value: "a", search });

    assert.equal(asked.placeholder, "Room");
    assert.equal(asked.className, "ks-choice wide");
    assert.deepEqual([asked.choices, asked.value, asked.search], [["a"], "a", search]);
    assert.equal(settings({ label: "Room", placeholder: "Choose" }).placeholder, "Choose");
});
