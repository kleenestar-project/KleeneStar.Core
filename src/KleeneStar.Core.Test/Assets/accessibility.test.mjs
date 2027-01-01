import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const script = readFileSync(new URL("../../KleeneStar.Core/Assets/js/kleenestar.core.accessibility.js", import.meta.url), "utf8");

/**
 * An element with just enough of the DOM for the script. What a selector finds is answered by
 * the test, because the selectors themselves are a matter for the browser.
 */
class HTMLElement {
    constructor(tagName, { attributes = {}, classes = [], closest = {}, inside = {} } = {}) {
        Object.assign(this, { tagName, attributes: { ...attributes }, closestOf: closest, inside, classes });
        this.dataset = {};
        this.classList = { contains: (name) => this.classes.includes(name) };
        this.textContent = "";
        this.title = "";
        this.id = "";
        this.isConnected = true;
        this.disabled = false;
        this.visible = true;
        this.clicks = 0;
    }
    getAttribute(name) { return this.attributes[name] ?? null; }
    setAttribute(name, value) { this.attributes[name] = value; }
    hasAttribute(name) { return name in this.attributes || (name === "tabindex" && this.tabIndex !== undefined); }
    closest(selector) { return this.closestOf[selector] ?? null; }
    querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null; }
    querySelectorAll(selector) { return this.inside[selector] ?? this.inside.all ?? []; }
    contains(element) { return element === this || (this.inside.all ?? []).includes(element); }
    checkVisibility() { return this.visible; }
    click() { this.clicks++; }
    focus() { this.page.focus(this); }
}

/**
 * Runs the script on a page.
 * @param {object} [found] - What the page finds for a part of a selector.
 * @returns {object} The page, its class under test and the means to act on it.
 */
function setup(found = {}) {
    const listeners = {};
    const timers = [];
    const body = new HTMLElement("BODY");
    const page = {
        body,
        focus(element) {
            document.activeElement = element;
            listeners.focusin.forEach((listener) => listener({ target: element }));
        },
        fire(type, event) { (listeners[type] ?? []).forEach((listener) => listener(event)); }
    };
    const document = {
        body,
        activeElement: body,
        documentElement: new HTMLElement("HTML"),
        addEventListener: (type, listener) => (listeners[type] ??= []).push(listener),
        getElementById: (id) => found[id] ?? null,
        querySelector: (selector) => document.querySelectorAll(selector)[0] ?? null,
        querySelectorAll: (selector) => Object.entries(found).filter(([key]) => selector.includes(key)).flatMap(([, value]) => value)
    };
    const context = {
        document,
        HTMLElement,
        CSS: { escape: (value) => value },
        MutationObserver: class { observe() { } },
        setTimeout: (callback) => timers.push(callback),
        webexpress: { webui: { I18N: { translate: (key) => `text of ${key}` } } }
    };

    runInNewContext(script + "\nthis.accessibility = kleenestar.core.Accessibility;", context);

    return Object.assign(page, {
        document,
        accessibility: context.accessibility,
        add: (element) => Object.assign(element, { page })
    });
}

/** Presses a key on an element. */
function press(page, element, key, more = {}) {
    const event = { target: element, key, defaultPrevented: false, prevented: false, preventDefault() { this.prevented = true; }, ...more };
    page.fire("keydown", event);

    return event;
}

test("an action without an address becomes a button that answers Enter and Space", () => {
    const button = new HTMLElement("A");
    const page = setup({ "data-wx-primary-action": [button] });

    page.accessibility.update();
    assert.equal(button.tabIndex, 0);
    assert.equal(button.getAttribute("role"), "button");

    assert.equal(press(page, button, "Enter").prevented, true);
    assert.equal(press(page, button, " ").prevented, true);
    assert.equal(button.clicks, 2);

    press(page, button, "Enter", { repeat: true });
    press(page, button, "Enter", { ctrlKey: true });
    press(page, button, "Enter", { defaultPrevented: true });
    press(page, button, "a");
    assert.equal(button.clicks, 2);

    button.setAttribute("aria-disabled", "true");
    press(page, button, "Enter");
    assert.equal(button.clicks, 2, "an action disabled meanwhile does not run");
});

test("an entry of a menu stays one, a disabled one gets no tab stop, a card with controls is left alone", () => {
    const entry = new HTMLElement("A", { closest: { "[role=menu]": {} } });
    const disabled = new HTMLElement("A", { classes: ["disabled"] });
    const card = new HTMLElement("DIV", { attributes: { role: "group" }, inside: { all: [new HTMLElement("BUTTON")] } });
    const page = setup({ "data-wx-primary-action": [entry, disabled, card] });

    page.accessibility.update();
    assert.equal(entry.getAttribute("role"), "menuitem");
    assert.equal(disabled.tabIndex, -1);
    assert.equal(card.getAttribute("role"), "group");
    assert.equal(card.tabIndex, undefined);
});

test("keys on any other element are none of its business", () => {
    const page = setup();
    const link = new HTMLElement("A");

    assert.equal(press(page, link, "Enter").prevented, false);
    assert.equal(link.clicks, 0);
});

test("pictures, the comment category and the editor get their names", () => {
    const image = new HTMLElement("IMG");
    const category = new HTMLElement("SELECT");
    const label = Object.assign(new HTMLElement("SPAN"), { id: "id_2_label", textContent: "Description" });
    const region = new HTMLElement("DIV", { closest: { ".wx-editor": { id: "id_2" } } });
    const page = setup({ "img.wx-icon": [image], "wx-comment-composer-cat": [category], "wx-editor-region": [region], id_2_label: label });

    page.accessibility.update();
    assert.equal(image.getAttribute("alt"), "");
    assert.equal(category.getAttribute("aria-label"), "text of kleenestar.core:accessibility.comment.category");
    assert.equal(region.getAttribute("aria-labelledby"), "id_2_label");
});

test("a dialog holds the focus until its first field is there", () => {
    const dialog = new HTMLElement("DIALOG");
    const field = new HTMLElement("INPUT");
    const page = setup({ "dialog[open]": [dialog] });
    page.add(dialog);
    page.add(field);

    page.accessibility.update();
    assert.equal(page.document.activeElement, dialog);
    assert.equal(dialog.tabIndex, -1);

    dialog.inside.all = [field];
    page.accessibility.update();
    assert.equal(page.document.activeElement, field);
});

test("a dialog without a field starts at the button that cancels it, not at a window button", () => {
    const dialog = new HTMLElement("DIALOG");
    const close = new HTMLElement("BUTTON");
    const cancel = new HTMLElement("BUTTON", { closest: { ".modal-footer": {} } });
    const reloaded = new HTMLElement("BUTTON", { closest: { ".modal-footer": {} } });
    const field = new HTMLElement("INPUT");
    const page = setup({ "dialog[open]": [dialog] });
    [dialog, close, cancel, reloaded, field].forEach(page.add);
    dialog.contains = () => true;

    dialog.inside["[data-wx-dismiss='modal']"] = [close, cancel];
    page.accessibility.update();
    assert.equal(page.document.activeElement, cancel);

    // the content arrives with a footer of its own, first without a field, then with one
    cancel.isConnected = false;
    dialog.inside["[data-wx-dismiss='modal']"] = [close, reloaded];
    page.document.activeElement = page.body;
    page.accessibility.update();
    assert.equal(page.document.activeElement, reloaded);

    dialog.inside.all = [field];
    page.accessibility.update();
    assert.equal(page.document.activeElement, field);
});

test("a reader who has moved on is not pulled into the first field", () => {
    const dialog = new HTMLElement("DIALOG");
    const page = setup({ "dialog[open]": [dialog] });
    page.add(dialog);

    page.accessibility.update();
    page.fire("pointerdown", {});
    dialog.inside.all = [page.add(new HTMLElement("INPUT"))];
    page.accessibility.update();
    assert.equal(page.document.activeElement, dialog);
});

test("the focus follows a replaced element, and waits for a locked one", () => {
    const parent = new HTMLElement("NAV");
    const before = Object.assign(new HTMLElement("BUTTON"), { textContent: "2", parentElement: parent });
    const after = Object.assign(new HTMLElement("BUTTON"), { textContent: "2" });
    const page = setup();
    [before, after].forEach(page.add);

    page.focus(before);
    before.isConnected = false;
    parent.inside.all = [new HTMLElement("BUTTON"), after];
    page.document.activeElement = page.body;
    page.accessibility.update();
    assert.equal(page.document.activeElement, after);

    // the browser takes the focus from a locked button only after a moment
    after.disabled = true;
    page.accessibility.update();
    page.document.activeElement = page.body;
    page.accessibility.update();
    assert.equal(page.document.activeElement, page.body);

    after.disabled = false;
    page.accessibility.update();
    assert.equal(page.document.activeElement, after);
});

test("a wizard's new step is read from its first field, the same step goes on at its button", () => {
    for (const [counter, expected] of [["Step 2 of 4", "field"], ["Step 1 of 4", "next"]]) {
        const field = new HTMLElement("INPUT");
        const label = Object.assign(new HTMLElement("SPAN"), { textContent: "Step 1 of 4" });
        const wizard = new HTMLElement("DIV", { inside: { all: [field] } });
        wizard.querySelector = () => label;
        const next = new HTMLElement("BUTTON", { closest: { ".wx-restwizard-root, dialog[open]": wizard } });
        const page = setup();
        [field, next].forEach(page.add);

        page.focus(next);
        next.disabled = true;
        page.accessibility.update();
        label.textContent = counter;
        next.disabled = false;
        page.document.activeElement = page.body;
        page.accessibility.update();
        assert.equal(page.document.activeElement, { field, next }[expected]);
    }
});

test("a dialog opened from a menu returns the focus to the button of the menu", () => {
    const menu = Object.assign(new HTMLElement("UL"), { id: "menu" });
    const entry = new HTMLElement("A", { closest: { "[popover]": menu } });
    const dialog = new HTMLElement("DIALOG");
    const field = new HTMLElement("INPUT", { closest: { "dialog[open]": dialog } });
    const button = new HTMLElement("BUTTON");
    const page = setup({ "popovertarget=\"menu\"": [button] });
    [entry, field, button].forEach(page.add);

    page.focus(entry);
    page.focus(field);
    entry.visible = false;
    dialog.inside.all = [field];
    page.fire("close", { target: dialog });
    assert.equal(page.document.activeElement, button);
});

test("a dialog that opens on a window button moves on to the first field, unless the reader went there", () => {
    for (const reader of [false, true]) {
        const dialog = new HTMLElement("DIALOG");
        const button = new HTMLElement("BUTTON", { closest: { "dialog[open]": dialog, ".modal-header": {} } });
        const field = new HTMLElement("BUTTON", { classes: ["wx-selection-trigger"] });
        const page = setup({ "dialog[open]": [dialog] });
        [dialog, button, field].forEach(page.add);
        dialog.inside.all = [field];
        dialog.contains = () => true;

        page.fire("keydown", { target: page.body, key: reader ? "Tab" : "Enter" });
        page.focus(button);
        page.accessibility.update();
        assert.equal(page.document.activeElement, reader ? button : field);
    }
});

test("a dialog that loaded its content leaves its window buttons for the first field", () => {
    const header = new HTMLElement("HEADER", { classes: ["modal-header"] });
    const dialog = new HTMLElement("DIALOG");
    const before = Object.assign(new HTMLElement("BUTTON", { closest: { "dialog[open]": dialog } }), { title: "Fullscreen", parentElement: header });
    const after = Object.assign(new HTMLElement("BUTTON"), { title: "Fullscreen" });
    const field = new HTMLElement("INPUT");
    const page = setup({ "dialog[open]": [dialog] });
    header.parentElement = dialog;
    [before, after, field, dialog].forEach(page.add);

    page.focus(before);
    before.isConnected = false;
    header.isConnected = false;
    dialog.inside.all = [field, after];
    page.document.activeElement = page.body;
    page.accessibility.update();
    assert.equal(page.document.activeElement, field);
});
