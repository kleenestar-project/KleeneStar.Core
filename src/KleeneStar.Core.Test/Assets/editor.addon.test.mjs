import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import test from "node:test";
import { CORE, load } from "./editor.addon.stub.mjs";

/** Returns the texts of the elements a selector finds. */
const texts = (node, selector) => node.querySelectorAll(selector).map((x) => x.textContent);

test("every script of the folder is included, and registers with texts in both languages", async () => {
    for (const language of ["en", "de"]) {
        const page = load({ language });
        const folder = readdirSync(new URL("editor/addons/", CORE));

        assert.deepEqual(folder.filter((x) => !page.files.some((file) => file.pathname.endsWith("/addons/" + x))), []);

        for (const name of ["ks-list", "ks-children", "ks-include", "ks-history", "ks-labels", "ks-gantt", "ks-pagebreak", "ks-orientation"]) {
            const definition = page.addons.get(name);

            assert.ok(definition, name);
            await page.draw(name);
        }

        // the texts a script asks for only in some state are found in its source
        for (const file of page.files.filter((x) => x.pathname.includes("/addons/"))) {
            const source = readFileSync(file, "utf8");

            for (const [, key] of source.matchAll(/(?:EditorAddons|addons|this)\.t\("([\w.]+)"\)/g)) {
                assert.ok(`kleenestar.core:editor.addon.${key}` in page.texts, `${language}: ${key} of ${file.pathname}`);
            }
        }

        for (const state of ["circular", "depth", "unsupported", "empty"]) {
            assert.ok(`kleenestar.core:editor.addon.include.${state}` in page.texts, state);
        }

        assert.deepEqual([...page.missing], []);
    }
});

test("a list saved before columns and hierarchy asks and looks as before", async () => {
    const page = load({
        answer: () => ({ items: [{ key: "A-1", summary: "First", uri: "/a", workspace: "KB", state: { label: "Open", tone: "info" } }], total: 3 })
    });
    const list = await page.draw("ks-list", { workspace: "KB", max: 1 });

    assert.deepEqual([...page.requests[0].searchParams.keys()], ["workspace", "max"]);
    assert.equal(list.querySelectorAll("table").length, 0);
    assert.deepEqual(texts(list, "li"), ["A-1 FirstKBOpen"]);
    assert.match(list.textContent, /2/);
    assert.ok(!("data-columns" in list.attributes) && !("data-hierarchy" in list.attributes));
});

test("a list with columns is a table: values, chips, links, an unknown field and an empty cell", async () => {
    const page = load({
        answer: () => ({
            columns: [{ label: "Price" }, { label: "State" }, { label: "Owner" }, { label: "Nope", unknown: true }],
            items: [{
                key: "A-1", summary: "<b>First</b>", uri: "/a",
                cells: [{ text: "12" }, { text: "Open", tone: "info" }, { links: [{ uri: "/x", summary: "X" }, { key: "Y-1" }] }, null]
            }],
            total: 1
        })
    });
    const list = await page.draw("ks-list", { columns: "Price, State, Owner, Nope" });

    assert.equal(page.requests[0].searchParams.get("columns"), "Price, State, Owner, Nope");
    assert.deepEqual(texts(list, "th[scope=\"col\"]").slice(1, 4), ["Price", "State", "Owner"]);
    assert.ok(list.querySelectorAll("th[scope=\"col\"]")[4].classes.includes("ks-addon-missing"));
    assert.deepEqual(texts(list, "td"), ["12", "Open", "X, Y-1", ""]);
    assert.equal(list.querySelectorAll("td")[2].querySelectorAll("a").length, 1);
    assert.equal(list.querySelectorAll(".ks-co-chip").length, 1);
    // what a title holds is text, whatever it looks like
    assert.equal(list.querySelectorAll("b").length, 0);
    assert.match(list.textContent, /<b>First<\/b>/);
});

test("a hierarchy indents the rows and mutes the parents that were not selected, uncounted", async () => {
    const page = load({
        answer: () => ({ items: [{ key: "P-1", summary: "Parent", uri: "/p", depth: 0, context: true }, { key: "C-1", summary: "Child", uri: "/c", depth: 1 }], total: 1 })
    });
    const list = await page.draw("ks-list", { hierarchy: "true" });
    const [parent, child] = list.querySelectorAll("li");

    assert.equal(page.requests[0].searchParams.get("hierarchy"), "1");
    assert.ok(parent.classes.includes("ks-addon-context") && !child.classes.includes("ks-addon-context"));
    assert.equal(child.attributes["aria-level"], "2");
    assert.ok(child.style.paddingInlineStart && !parent.style.paddingInlineStart);
    assert.equal(list.children.length, 1);
});

test("child pages ask for their depth, one by default, and say when they were cut", async () => {
    const page = load({
        answer: () => ({ items: [{ summary: "A", uri: "/a" }, { summary: "B", uri: "/b", depth: 1 }], truncated: true })
    });

    await page.draw("ks-children");
    const deep = await page.draw("ks-children", { depth: "9", max: "2" });

    assert.deepEqual(page.requests.map((x) => [x.searchParams.get("parent"), x.searchParams.get("depth"), x.searchParams.get("max")]), [["page-1", "1", "50"], ["page-1", "6", "2"]]);
    assert.deepEqual(texts(deep, "li"), ["A", "B"]);
    assert.match(deep.children.at(-1).textContent, /2/);
});

test("an included page is drawn by the reading view and names itself for the pages within it", async () => {
    const page = load({
        answer: (uri) => ({ state: "shown", id: "id-" + uri.searchParams.get("key"), key: uri.searchParams.get("key"), summary: "S", uri: "/s", document: "{}" })
    });
    const outer = await page.draw("ks-include", { key: "KB-1" });
    const host = outer.children[0];

    assert.equal(outer.dataset.ksPage, "id-KB-1");
    assert.equal(host.content.value, "{}");

    const inner = await page.draw("ks-include", { key: "KB-2" }, host);
    await page.draw("ks-include", { key: "KB-3" }, inner.children[0]);

    assert.deepEqual(page.requests.map((x) => [x.searchParams.get("page"), x.searchParams.get("around")]), [["page-1", null], ["page-1", "id-KB-1"], ["page-1", "id-KB-1,id-KB-2"]]);

    // an add-on within an included page is about that page
    await page.draw("ks-children", {}, inner.children[0]);
    assert.equal(page.requests.at(-1).searchParams.get("parent"), "id-KB-2");

    outer.ctrl.destroy();
    assert.ok(host.content.destroyed);
});

test("a page that cannot be included says why, and a missing one tells its key alone", async () => {
    for (const state of ["circular", "depth", "unsupported"]) {
        const page = load({ answer: () => ({ state, id: "x", key: "KB-1", summary: "Guide", uri: "/guide" }) });
        const include = await page.draw("ks-include", { key: "KB-1" });

        assert.equal(include.querySelector("a").attributes.href, "/guide");
        assert.ok(include.textContent.includes(page.texts["kleenestar.core:editor.addon.include." + state]));
        assert.ok(!("data-ks-page" in include.attributes));
    }

    const page = load({ answer: () => ({ state: "missing" }) });
    const include = await page.draw("ks-include", { key: "KB-9" });

    assert.equal(include.querySelectorAll("a").length, 0);
    assert.ok(include.querySelector(".ks-addon-missing").textContent === "KB-9");
    assert.equal((await page.draw("ks-include")).children.length, 1);
    assert.equal(page.requests.length, 1);
});

test("the history shows its three views, a comment column only with comments, and a refusal", async () => {
    const change = { number: 2, date: "2026-01-02T03:04:05Z", author: "Ada $&", type: "Changed", tone: "info" };
    let answer = { items: [change] };
    const page = load({ answer: () => answer });

    const latest = await page.draw("ks-history", { view: "latest" });
    assert.equal(page.requests[0].searchParams.get("max"), "1");
    assert.ok(latest.textContent.includes("Ada $&"));

    const plain = await page.draw("ks-history", { max: 5 });
    assert.equal(plain.querySelectorAll("thead").flatMap((x) => x.querySelectorAll("th")).length, 4);

    answer = { items: [{ ...change, message: "typo" }, change] };
    const commented = await page.draw("ks-history", { max: 6 });
    assert.equal(commented.querySelectorAll("thead").flatMap((x) => x.querySelectorAll("th")).length, 5);
    assert.ok(commented.textContent.includes("typo"));

    answer = { items: [{ name: "Ada", changes: 3, last: "2026-01-02T03:04:05Z" }] };
    const people = await page.draw("ks-history", { view: "contributors" });
    assert.equal(page.requests.at(-1).searchParams.get("view"), "contributors");
    assert.ok(people.textContent.includes("Ada") && people.textContent.includes("3"));

    answer = { status: 404 };
    const refused = await page.draw("ks-history", { max: 7 });
    assert.equal(refused.textContent, page.texts["kleenestar.core:editor.addon.history.refused"]);
});

test("labels lead to their search with the number of objects", async () => {
    const page = load({ answer: () => ({ items: [{ name: "alpha", count: 2, uri: "/search?wql=a" }], total: 4 }) });
    const labels = await page.draw("ks-labels", { sort: "recent" });

    assert.deepEqual([page.requests[0].searchParams.get("object"), page.requests[0].searchParams.get("sort")], ["page-1", "recent"]);
    assert.equal(labels.querySelector("a").attributes.href, "/search?wql=a");
    assert.match(labels.querySelector("a").textContent, /alpha\s*2/);
    assert.match(labels.textContent, /3/);

    await page.draw("ks-labels", { workspace: "KB" });
    assert.deepEqual([page.requests[1].searchParams.get("workspace"), page.requests[1].searchParams.get("object")], ["KB", null]);
});

test("the plan is a read-only chart that tells the objects without a date", async () => {
    let answer = { tasks: [{ id: "a" }], links: [], undated: 3 };
    const page = load({ answer: () => answer });
    const plan = await page.draw("ks-gantt", { workspace: "KB", wql: "State = \"Open\"", scale: "month" });
    const host = plan.children[0];

    assert.equal(page.requests[0].searchParams.get("wql"), "State = \"Open\"");
    assert.ok(host.gantt.state.readonly && host.attributes["data-readonly"] === "true");
    assert.equal(host.attributes["data-scale"], "month");
    assert.match(plan.children[1].textContent, /3/);

    answer = { tasks: [], undated: 1 };
    const empty = await page.draw("ks-gantt", { workspace: "OPS" });
    assert.equal(empty.querySelectorAll("div").filter((x) => x.gantt).length, 0);
    assert.equal(empty.children.length, 2);
});

test("page break and orientation are marked in the editor and carry their setting", () => {
    const page = load();
    const orientation = page.addons.get("ks-orientation");

    assert.ok(orientation.isContainer && !page.addons.get("ks-pagebreak").isContainer);
    assert.equal(orientation.bodyClass, "ks-addon-orientation");
    assert.deepEqual(Array.from(orientation.properties[0].options, (x) => x.value), ["landscape", "portrait"]);
    assert.equal(orientation.properties[0].default, "landscape");

    const css = readFileSync(new URL("../css/kleenestar.css", CORE), "utf8");
    const print = css.slice(css.indexOf("page break and orientation"));

    // nothing of the break is seen while reading, it works in print
    assert.match(print, /\.wx-content-addon > \.ks-addon-pagebreak \{\s*display: none;/);
    assert.match(print, /@media print \{\s*\.wx-content-addon > \.ks-addon-pagebreak \{\s*break-after: page;/);
});

test("an endpoint that fails leaves a note, never an exception", async () => {
    const page = load({ answer: () => ({ status: 500 }) });

    for (const [name, data] of [["ks-list", {}], ["ks-children", {}], ["ks-include", { key: "A" }], ["ks-history", {}], ["ks-labels", {}], ["ks-gantt", {}]]) {
        const node = await page.draw(name, data);

        assert.ok(node.textContent.length > 0, name);
        assert.equal(node.querySelectorAll("ul").length + node.querySelectorAll("table").length, 0, name);
    }
});

test("the names of older documents are drawn but not offered beside the framework's", () => {
    const page = load({ framework: { toc: { label: "Contents", properties: [] }, status: { label: "Status", properties: [] } } });

    for (const name of ["toc", "status"]) {
        assert.equal(page.addons.get("ks-" + name).label, page.addons.get(name).label);
        assert.equal(page.addons.get("ks-" + name).parent, name);
        assert.equal(page.addons.get(name).parent, undefined);
    }

    // the library leaves out what names a parent, and no two of the others carry the same name
    const offered = [...page.addons.values()].filter((x) => !x.parent).map((x) => x.label);

    assert.deepEqual(offered.filter((x, i) => offered.indexOf(x) !== i), []);
    assert.ok(page.addons.get("ks-toc").properties.some((x) => x.name === "numbered"));
});
