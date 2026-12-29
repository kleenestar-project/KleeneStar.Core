import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";

const read = (name) => readFileSync(new URL("../../KleeneStar.Core/Assets/js/" + name, import.meta.url), "utf8");
const middleware = read("kleenestar.core.secondfactor.js");
const dialog = read("kleenestar.core.secondfactor.dialog.js");
const profile = read("kleenestar.core.profile.secondfactor.js");

const CODE = { ok: false, status: 401, data: { success: false, message: "Code, please", secondFactor: { step: "code" } } };
const WRONG = { ok: false, status: 401, data: { success: false, message: "Wrong code", secondFactor: { step: "code" } } };
const DONE = { ok: true, status: 200, data: { success: true } };
const REFUSED = { ok: false, status: 401, data: { success: false, message: "Wrong password" } };
const SIGN_IN = { method: "POST", body: JSON.stringify({ username: "alice", password: "pw", rememberMe: true }) };

/** Lets everything that waits run. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

/**
 * An element that keeps what the scripts write to it.
 */
class Element {
    constructor(name) {
        Object.assign(this, { name, id: "", children: [], dataset: {}, listeners: {}, attributes: {}, value: "", hidden: false, disabled: false, textContent: "", className: "" });
    }
    addEventListener(type, listener) { (this.listeners[type] ??= []).push(listener); }
    dispatch(type) { return Promise.all((this.listeners[type] ?? []).map((x) => x({ preventDefault() { } }))); }
    setAttribute(name, value) { this.attributes[name] = value; }
    append(...children) { this.children.push(...children); }
    appendChild(child) { this.children.push(child); return child; }
    replaceChildren(...children) { this.children = children; }
    querySelector(selector) { return this.find((x) => x.className.split(" ").includes(selector.slice(1)))[0]; }
    querySelectorAll() { return this.find((x) => x.name === "button"); }
    focus() { }
    find(match) { return this.children.flatMap((x) => [...(match(x) ? [x] : []), ...x.find(match)]); }
}

/**
 * Runs the scripts in a page made of stand-ins.
 * @param {function} request - Answers a request of the transport.
 * @returns {object} The context, and what the page did.
 */
function page(request) {
    const seen = { installed: null, sent: [], reloads: 0, dialog: null };
    class Ctrl {
        constructor(element) { this._element = element; }
        _i18n(key, fallback) { return fallback; }
    }
    class ModalCtrl extends Ctrl {
        constructor(element) {
            super(element);
            element.id = "dialog";
            element.open = false;
            this._titleHeading = new Element("h2");
            this._bodyDiv = new Element("div");
            this._footerDiv = new Element("footer");
            this._cancelButton = new Element("button");
            seen.dialog = this;
        }
        show() { this._element.open = true; }
        hide() { this._element.open = false; this._element.dispatch("close"); }
    }
    const context = {
        console: { error() { } },
        setTimeout: () => 0,
        clearTimeout() { },
        document: { createElement: (name) => new Element(name), body: new Element("body") },
        webexpress: {
            webui: {
                Ctrl,
                ModalCtrl,
                Icon: { create: (icon) => ({ icon }), label(button, icon, text) { button.textContent = text; } },
                Controller: { createInstances() { }, registerClass() { } },
                Elevation: { isChallenge: (result) => result?.data?.error === "elevation_required" },
                Transport: {
                    intercept(handler) { seen.installed = handler; },
                    request(url, init) { seen.sent.push([init.method, init.body]); return Promise.resolve(request(init)); }
                }
            }
        }
    };
    context.window = { location: { reload() { seen.reloads++; } } };
    runInNewContext([dialog, middleware, profile].join("\n") + "\nthis.core = kleenestar.core;", context);

    return Object.assign(seen, { core: context.core });
}

/** Types a code into the dialog and confirms it. */
async function enter(dialog, code) {
    dialog._input.value = code;
    await dialog._form.dispatch("submit");
    await settle();
}

/**
 * Sends a request through the middleware.
 * @param {object[]} answers - The answers of the server, in order.
 * @param {object} [init] - The request.
 */
function send(answers, init = SIGN_IN) {
    const seen = page();
    const bodies = [];
    const result = seen.installed((url, sent) => { bodies.push(JSON.parse(sent.body ?? "null")); return Promise.resolve(answers.shift()); }, "/api/1/session", init);

    return { seen, bodies, result };
}

test("a sign-in that needs no code passes untouched", async () => {
    for (const answer of [DONE, REFUSED]) {
        const { seen, bodies, result } = send([answer]);

        assert.equal(await result, answer);
        assert.equal(bodies.length, 1);
        assert.equal(seen.dialog, null);
    }
});

test("the same sign-in is sent again with the code until it is accepted", async () => {
    const { seen, bodies, result } = send([CODE, WRONG, DONE]);
    await settle();

    await enter(seen.dialog, "111111");
    assert.equal(seen.dialog._error.textContent, "Wrong code");
    assert.equal(seen.dialog._error.hidden, false);
    assert.equal(seen.dialog._input.value, "");
    assert.equal(seen.dialog._element.open, true);

    await enter(seen.dialog, " 222222 ");
    assert.equal(await result, DONE);
    assert.equal(seen.dialog._element.open, false);
    assert.deepEqual(bodies[2], { username: "alice", password: "pw", rememberMe: true, code: "222222" });
    assert.deepEqual(bodies.map((x) => x.code), [undefined, "111111", "222222"]);
});

test("nothing is sent for an empty code, and giving up leaves the refusal", async () => {
    const { seen, bodies, result } = send([CODE]);
    await settle();

    await enter(seen.dialog, "  ");
    assert.equal(seen.dialog._error.hidden, false);
    seen.dialog.hide();

    assert.equal(await result, CODE);
    assert.equal(bodies.length, 1);
});

test("a request that never arrived asks again", async () => {
    const { seen, result } = send([CODE, { ok: false, status: 0, data: null }, DONE]);
    await settle();

    await enter(seen.dialog, "111111");
    assert.equal(seen.dialog._element.open, true);
    await enter(seen.dialog, "111111");
    assert.equal(await result, DONE);
});

test("a password changed meanwhile ends the question", async () => {
    const { seen, result } = send([CODE, REFUSED]);
    await settle();

    await enter(seen.dialog, "111111");
    assert.equal(await result, REFUSED);
    assert.equal(seen.dialog._element.open, false);
});

test("only a request with a password is answered with a question", async () => {
    for (const init of [{ method: "GET" }, { method: "POST" }, { method: "POST", body: "no json" }, { method: "POST", body: "{\"name\":\"x\"}" }]) {
        const seen = page();

        assert.equal(await seen.installed(() => Promise.resolve(CODE), "/x", init), CODE);
        assert.equal(seen.dialog, null);
    }
});

test("a demanded setup shows key and QR code, then the recovery codes once", async () => {
    const setup = { ok: false, status: 401, data: { secondFactor: { step: "setup", secret: "ABCDEFGHIJ", uri: "otpauth://totp/x", setup: "s1" } } };
    const codes = ["1111-1111-1111-1111", "2222-2222-2222-2222"];
    const done = { ok: true, status: 200, data: { success: true, recoveryCodes: codes } };
    const { seen, bodies, result } = send([setup, done]);
    await settle();

    const shown = seen.dialog._form;
    assert.equal(shown.find((x) => x.name === "code")[0].textContent, "ABCD EFGH IJ");
    assert.equal(shown.find((x) => x.dataset.type === "qr")[0].dataset.value, "otpauth://totp/x");
    assert.equal(shown.find((x) => x.dataset.type === "qr")[0].dataset.level, "L");

    await enter(seen.dialog, "123456");
    assert.equal(seen.dialog._element.open, true);
    assert.deepEqual(shown.find((x) => x.name === "li").map((x) => x.textContent), codes);
    assert.equal(shown.find((x) => x.name === "code").length, 0);

    await seen.dialog._form.dispatch("submit");
    assert.equal(await result, done);
    assert.equal(shown.children.length, 0);
    assert.equal(bodies[1].setup, "s1");
});

test("a setup replaced in another window shows its new QR code, and one completed there asks for the code", async () => {
    const setup = (id) => ({ ok: false, status: 401, data: { message: "Text " + id, secondFactor: { step: "setup", secret: "SECRET" + id, uri: "otpauth://totp/" + id, setup: id } } });
    const wrong = { ok: false, status: 401, data: { message: "Wrong code", secondFactor: { step: "setup" } } };
    const { seen, bodies, result } = send([setup("s1"), wrong, setup("s2"), CODE, DONE]);
    const qr = () => seen.dialog._form.find((x) => x.dataset.type === "qr").map((x) => x.dataset.value);
    await settle();

    // a wrong code keeps the setup on screen
    await enter(seen.dialog, "111111");
    assert.deepEqual(qr(), ["otpauth://totp/s1"]);

    await enter(seen.dialog, "222222");
    assert.deepEqual(qr(), ["otpauth://totp/s2"]);
    assert.equal(seen.dialog._error.textContent, "Text s2");
    assert.equal(seen.dialog._error.hidden, false);

    await enter(seen.dialog, "333333");
    assert.deepEqual(qr(), []);
    assert.equal(seen.dialog._error.textContent, "Code, please");

    await enter(seen.dialog, "444444");
    assert.equal(await result, DONE);
    assert.deepEqual(bodies.map((x) => x.setup), [undefined, "s1", "s1", "s2", undefined]);
});

/** Creates the card of the profile. */
function card(seen) {
    const host = new Element("div");
    host.dataset.uri = "/api/1/profile/secondfactor";
    for (const action of ["setup", "codes", "remove"]) {
        const button = new Element("button");
        button.dataset.action = action;
        host.append(button);
    }
    const message = new Element("p");
    message.className = "ks-second-factor-message";
    host.append(message);
    new seen.core.ProfileSecondFactorCtrl(host);

    return { message, press: (action) => host.children.find((x) => x.dataset.action === action).dispatch("click") };
}

test("the profile sets up, asks again after a wrong code, and loads the page anew", async () => {
    let tries = 0;
    const seen = page((init) => init.method === "POST"
        ? { ok: true, status: 200, data: { secret: "ABCD", uri: "otpauth://totp/x", setup: "s1" } }
        : ++tries === 1 ? { ok: false, status: 400, data: { message: "Wrong code" } } : { ok: true, status: 200, data: { recoveryCodes: ["1"] } });
    const { press } = card(seen);
    const pressed = press("setup");
    await settle();

    await enter(seen.dialog, "111111");
    assert.equal(seen.dialog._error.textContent, "Wrong code");
    assert.equal(seen.dialog._form.find((x) => x.name === "code")[0].textContent, "ABCD");
    await enter(seen.dialog, "222222");
    assert.equal(seen.reloads, 0);
    await seen.dialog._form.dispatch("submit");
    await pressed;

    assert.equal(seen.reloads, 1);
    assert.deepEqual(seen.sent.map((x) => x[0]), ["POST", "PUT", "PUT"]);
    assert.deepEqual(JSON.parse(seen.sent[2][1]), { setup: "s1", code: "222222" });
});

test("the profile closes a setup that another window replaced and says so", async () => {
    const seen = page((init) => init.method === "POST"
        ? { ok: true, status: 200, data: { secret: "ABCD", uri: "otpauth://totp/x", setup: "s1" } }
        : { ok: false, status: 409, data: { message: "Start again" } });
    const { message, press } = card(seen);
    const pressed = press("setup");
    await settle();

    await enter(seen.dialog, "111111");
    await pressed;
    assert.equal(seen.dialog._element.open, false);
    assert.equal(message.textContent, "Start again");
    assert.equal(seen.reloads, 0);
});

test("the profile reports a refusal, but not a prompt the user closed", async () => {
    const refused = page(() => ({ ok: false, status: 400, data: { message: "It is demanded" } }));
    const first = card(refused);
    await first.press("remove");
    assert.equal(first.message.textContent, "It is demanded");
    assert.equal(refused.reloads, 0);

    const closed = page(() => ({ ok: false, status: 403, data: { error: "elevation_required" } }));
    const second = card(closed);
    await second.press("codes");
    assert.equal(second.message.textContent, "");
    assert.equal(closed.reloads, 0);
});
