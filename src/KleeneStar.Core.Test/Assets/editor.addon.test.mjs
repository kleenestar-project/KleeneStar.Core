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

test("what a setting names is searched and picked, never typed", () => {
    const page = load({ language: "de" });
    const searched = (name) => Array.from(page.addons.get(name).properties).filter((x) => x.type === "search").map((x) => x.name);

    assert.deepEqual(searched("ks-object"), ["key"]);
    assert.deepEqual(searched("ks-include"), ["key"]);
    assert.deepEqual(searched("ks-list"), ["columns"]);

    // which objects are shown is one statement, blank until the author writes it
    for (const name of ["ks-list", "ks-count", "ks-gantt", "ks-labels", "ks-news"]) {
        const filter = page.addons.get(name).properties.filter((x) => x.name === "wql");

        assert.equal(filter.length, 1, name);
        assert.equal(filter[0].default, "", name);
        assert.equal(typeof filter[0].create, "function", name);
    }

    // only words of the author and a condition are still written
    const typed = [...page.addons.values()].flatMap((x) => x.properties || []).filter((x) => x.type === "text").map((x) => x.name);

    assert.deepEqual([...new Set(typed)].sort(), ["caption", "title", "wql"]);
});

test("a search names what is chosen and only the settings its entries depend on", async () => {
    const page = load({ answer: () => ({ items: [{ value: "KB-1", text: "KB-1 · First" }] }) });
    const ask = async (addon, name, term, context) => {
        const items = await page.addons.get(addon).properties.find((x) => x.name === name).search(term, context);

        assert.equal(items[0].value, "KB-1");

        return Object.fromEntries(page.requests.at(-1).searchParams);
    };
    const data = { wql: "Class.Name = \"Page\"", hierarchy: "yes", columns: "Key" };

    assert.deepEqual(await ask("ks-include", "key", "fir", { values: ["KB-1"], data: { key: "KB-1" } }), { of: "page", q: "fir", value: "KB-1", object: "page-1" });
    assert.deepEqual(await ask("ks-object", "key", "", { values: [], data: {} }), { of: "object" });
    assert.deepEqual(await ask("ks-list", "columns", "o", { values: ["Key", "Owner"], data }), { of: "column", q: "o", value: "Key,Owner", wql: data.wql });
    assert.equal(page.requests[0].pathname, "/api/editor.choices");
});

test("the former settings of a filter are shown as the statement that selects the same", () => {
    const page = load();

    for (const [stored, wql] of [
        [{}, ""],
        [{ workspace: "KB", class: "Incident", kind: "issue", state: "open", mine: "me", wql: "" }, 'Workspace.Key = "KB" and Class.Name = "Incident" and Kind = "issue" and isOpen() and Assignee = currentUser()'],
        [{ workspace: "KB", kind: "any", state: "all", mine: "any", wql: 'Key = "X" or Key = "Y" order by Key desc take 5' }, 'Workspace.Key = "KB" and (Key = "X" or Key = "Y") order by Key desc take 5'],
        [{ class: 'a "b"', state: "done", wql: "order by Updated" }, 'Class.Name = "a ""b""" and isDone() order by Updated'],
        [{ state: "open", wql: 'Summary ~ "order by "" x"' }, 'isOpen() and Summary ~ "order by "" x"']
    ]) {
        const upgraded = page.addons.get("ks-list").upgrade({ ...stored, max: "7" });

        assert.equal(upgraded.wql, wql);
        assert.equal(upgraded.max, "7");
        assert.ok(!["workspace", "class", "kind", "state", "mine"].some((x) => x in upgraded));
    }
});

test("the address of an object's page is told from any other text", () => {
    const page = load();

    for (const [text, key] of [
        ["https://ks.example/kleenestar/issue/SD-12", "SD-12"],
        [" https://ks.example/kleenestar/document/KB-7/\n", "KB-7"],
        ["https://intranet.example/kleenestar/issue/SD-12", "SD-12"],
        ["https://ks.example/kleenestar/issue/%C3%9CB-3", "ÜB-3"],
        ["https://elsewhere.example/kleenestar/issue/SD-12", null],
        ["https://ks.example/kleenestar/issue/SD-12/edit", null],
        ["https://ks.example/kleenestar/issue/SD-12#comment-3", null],
        ["https://ks.example/kleenestar/issue/SD-12?tab=2", null],
        ["https://ks.example/kleenestar/issue/add", null],
        ["https://ks.example/kleenestar/workspace/SD-12", null],
        ["https://ks.example/kleenestar/issue/%ZZ-1", null],
        ["see https://ks.example/kleenestar/issue/SD-12", null],
        ["https://ks.example/kleenestar/issue/SD-1\n2", null],
        ["SD-12", null],
        ["", null],
        [undefined, null]
    ]) {
        assert.equal(page.keyOf(text), key, String(text));
    }
});

test("the pasted link of an object becomes a reference, unless it is meant as an address", () => {
    const page = load();
    const actions = [];
    const paste = (text, { selection = { anchor: 3, focus: 3 }, code = false } = {}) => page.plugins.get("ks-object").onTransfer(
        { selection, _preformatted: () => code, dispatch: (action) => { actions.push(action); return true; } },
        { getData: (type) => type === "text/plain" ? text : "<a href=\"x\">Title</a>" });
    const link = "https://ks.example/kleenestar/issue/SD-12";

    assert.equal(paste(link), true);
    assert.equal(actions.length, 1);
    assert.equal(actions[0].type, "insertNodes");
    assert.equal(actions[0].source, "paste");
    assert.deepEqual(JSON.parse(JSON.stringify(actions[0].nodes)), [{ type: "addon", children: [], attrs: { name: "ks-object", data: { key: "SD-12" }, inline: true, container: false } }]);

    // selected text is linked, code takes the address, and other text is none of its business
    assert.equal(paste(link, { selection: { anchor: 1, focus: 4 } }), false);
    assert.equal(paste(link, { code: true }), false);
    assert.equal(paste("SD-12 The printer is broken"), false);
    assert.equal(actions.length, 1);
});

test("a reference shows icon, key, title and state, the description when it is pointed at", async () => {
    const item = { key: "SD-12", summary: "Printer <b>", uri: "/sd-12", icon: "/i.svg", description: "It smokes.", state: { label: "Open", tone: "info" } };
    const answers = [{ items: [item] }, { items: [{ ...item, description: null, state: null }] }, { items: [] }];
    const page = load({ answer: () => answers.shift() });
    const [full, bare, hidden] = [await page.draw("ks-object", { key: "SD-12" }), await page.draw("ks-object", { key: "SD-13" }), await page.draw("ks-object", { key: "SD-14" })];

    assert.equal(full.textContent, "SD-12 Printer <b>Open");
    assert.equal(full.querySelector("img").attributes.src, "/i.svg");
    assert.equal(full.querySelector("a").attributes.href, "/sd-12");
    assert.equal(full.querySelector("a").attributes.title, "It smokes.");
    assert.equal(bare.textContent, "SD-12 Printer <b>");
    assert.ok(!("title" in bare.querySelector("a").attributes));
    assert.equal(hidden.textContent, "SD-14");
    assert.ok(hidden.classes.includes("ks-addon-missing"));
});

test("a table of contents can be left out where another page shows its page", async () => {
    const page = load({
        framework: { toc: { label: "Contents", properties: [] } },
        answer: () => ({ state: "shown", id: "p-2", key: "KB-2", summary: "Second", uri: "/kb-2", document: "{}" })
    });
    const toc = page.addons.get("toc");

    assert.equal(toc.properties.find((x) => x.name === "hideIncluded").default, "no");
    assert.ok(!("data-hide-included" in toc.build({ hideIncluded: "no" }).attributes));
    assert.ok(!("data-hide-included" in toc.build({}).attributes));

    // the reading view puts every block add-on into a block of its own
    const blocks = [toc.build({ hideIncluded: "yes" }), toc.build({})].map((x) => page.element("div", { class: "wx-content-addon" }, x));

    page.content = blocks;

    const outer = page.element("div", { class: "wx-content-addon" });
    const include = await page.draw("ks-include", { key: "KB-2" }, outer);

    assert.equal(include.parentElement, outer);
    assert.equal(include.querySelectorAll(".wx-content-addon").length, 1);
    assert.equal(include.querySelectorAll(".wx-document-toc").length, 1);
    assert.ok(!("data-hide-included" in include.querySelector(".wx-document-toc").attributes));
});

test("every add-on that lists something offers tiles, and shows the list until they are chosen", async () => {
    const page = load({ answer: () => ({ items: [{ key: "A-1", summary: "First", uri: "/a" }], total: 1 }) });

    for (const name of ["ks-list", "ks-children", "ks-related", "ks-news"]) {
        const definition = page.addons.get(name);
        const layout = definition.properties.find((x) => x.name === "layout");

        assert.equal(layout.default, "list", name);
        assert.deepEqual(Array.from(layout.options, (x) => x.value), ["list", "tiles"], name);
        assert.ok(!("data-layout" in definition.build({}).attributes) && !("data-layout" in definition.build({ layout: "list" }).attributes), name);

        const tiles = await page.draw(name, { layout: "tiles" });

        assert.equal(page.requests.at(-1).searchParams.get("tiles"), "1", name);
        assert.deepEqual(texts(tiles, ".ks-addon-tile-title"), ["First"], name);
        assert.equal(tiles.querySelectorAll(".ks-addon-row").length, 0, name);
    }

    await page.draw("ks-children");
    assert.ok(!page.requests.at(-1).searchParams.has("tiles"));
});

test("a tile shows key, title, text, state and origin, and a place for the picture where one has a picture", async () => {
    const first = { key: "A-1", summary: "<b>First</b>", uri: "/a", workspace: "KB", description: "It begins.", state: { label: "Open", tone: "info" }, image: "/a.png" };
    const second = { key: "A-2", summary: "Second", uri: "/b" };
    const page = load({ answer: (uri) => ({ items: uri.searchParams.get("max") === "1" ? [second] : [first, second], total: 5 }) });
    const list = await page.draw("ks-list", { layout: "tiles" });
    const [one, two] = list.querySelectorAll("li");

    assert.equal(one.querySelector(".ks-addon-key").textContent, "A-1");
    assert.equal(one.querySelector(".ks-addon-tile-title").textContent, "<b>First</b>");
    assert.equal(one.querySelectorAll("a").length, 1);
    assert.equal(one.querySelector("a").attributes.href, "/a");
    assert.equal(one.querySelector(".ks-addon-tile-text").textContent, "It begins.");
    assert.equal(one.querySelector(".ks-addon-tile-foot").textContent, "OpenKB");
    assert.equal(two.querySelectorAll(".ks-addon-tile-text").length + two.querySelectorAll(".ks-addon-tile-foot").length, 0);
    assert.match(list.children.at(-1).textContent, /3/);

    // the second tile shows its icon in the place of a picture, and so does one whose picture is gone
    assert.equal(list.querySelectorAll(".ks-addon-tile-cover").length, 2);
    assert.equal(two.querySelectorAll(".ks-addon-tile-picture").length, 0);
    assert.ok(two.querySelector(".ks-addon-tile-cover").children[0].classes.includes("ks-addon-icon"));

    const picture = one.querySelector(".ks-addon-tile-cover").children[0];

    assert.deepEqual([picture.attributes.src, picture.attributes.alt, picture.attributes.loading], ["/a.png", "", "lazy"]);
    picture.listeners.error();
    assert.equal(one.querySelectorAll(".ks-addon-tile-picture").length, 0);
    assert.ok(one.querySelector(".ks-addon-tile-cover").children[0].classes.includes("ks-addon-icon"));

    assert.equal((await page.draw("ks-list", { layout: "tiles", max: 1 })).querySelectorAll(".ks-addon-tile-cover").length, 0);
});

test("the tiles of a list with columns name their values, without the empty ones", async () => {
    const page = load({
        answer: () => ({
            columns: [{ label: "Price" }, { label: "State" }, { label: "Owner" }, { label: "Empty" }, { label: "Nope", unknown: true }],
            items: [{ key: "A-1", summary: "First", uri: "/a", description: "It begins.", cells: [{ text: "12" }, { text: "Open", tone: "info" }, { links: [{ uri: "/x", summary: "X" }, { key: "Y-1" }] }, null, null] }],
            total: 1
        })
    });
    const list = await page.draw("ks-list", { layout: "tiles", columns: "Price, State, Owner, Empty, Nope" });

    assert.equal(list.querySelectorAll("table").length, 0);
    assert.deepEqual(texts(list, "dt"), ["Price", "State", "Owner", "Nope"]);
    assert.deepEqual(texts(list, "dd"), ["12", "Open", "X, Y-1", page.texts["kleenestar.core:editor.addon.list.unknown"]]);
    assert.equal(list.querySelectorAll(".ks-addon-tile-text").length, 0);
});

test("the tiles of a tree name the parent and leave out the ones that are there for their branch", async () => {
    const page = load({
        answer: () => ({
            items: [{ key: "P-1", summary: "Parent $&", uri: "/p", context: true }, { key: "C-1", summary: "Child", uri: "/c", depth: 1 }, { key: "G-1", summary: "Grandchild", uri: "/g", depth: 2 }, { key: "R-1", summary: "Root", uri: "/r" }],
            total: 3
        })
    });
    const list = await page.draw("ks-list", { layout: "tiles", hierarchy: "true" });

    assert.deepEqual(texts(list, ".ks-addon-tile-title"), ["Child", "Grandchild", "Root"]);
    assert.deepEqual(texts(list, ".ks-addon-tile-below"), ["Below Parent $&", "Below Child"]);
    assert.equal(list.children.length, 1);
});

test("the posts as tiles come newest first, and the button brings the next ones", async () => {
    const page = load({
        answer: (uri) => ({ items: Array.from({ length: Math.min(uri.searchParams.get("max"), 5) }, (_, i) => ({ key: "B-" + i, summary: "Post " + i, uri: "/b" + i, creator: "Ada", workspace: "KB" })), total: 5 })
    });
    const news = await page.draw("ks-news", { layout: "tiles", count: 3, wql: "Workspace.Key = \"KB\"" });

    assert.deepEqual(["kind", "newest", "max", "wql"].map((x) => page.requests[0].searchParams.get(x)), ["blog", "1", "3", "Workspace.Key = \"KB\""]);
    assert.equal(news.querySelector(".ks-addon-tile-meta").textContent, "Ada · KB");

    news.querySelector("button").listeners.click();
    await new Promise((resolve) => setTimeout(resolve, 0));

    assert.equal(page.requests.at(-1).searchParams.get("max"), "6");
    assert.equal(news.querySelectorAll("li").length, 5);
    assert.equal(news.querySelectorAll("button").length, 0);
    assert.deepEqual(news.querySelectorAll("a").map((x) => x.focused === true), [false, false, false, true, false]);
});

/** Puts an add-on into the page as the reading view does, or as the editor does within its frame. */
function stored(page, settings, editor = false) {
    const attributes = Object.fromEntries(Object.entries(settings).map(([name, value]) => ["data-" + name, value]));
    const block = editor
        ? page.element("div", { class: "wx-addon-frame card", ...attributes },
            page.element("div", { class: "card-header wx-addon-header" }, "title"),
            page.element("div", { class: "card-body wx-addon-body-widget" }))
        : page.element("div", { class: "wx-content-addon", ...attributes });

    return page.body.appendChild(block);
}

test("an add-on without its plugin is shown by the picture it has stored, reading and editing", () => {
    const page = load();

    for (const editor of [false, true]) {
        const block = stored(page, { "addon-id": "x-gone", image: "/files?id=1", alt: " How it works ", width: "", align: "center" }, editor);

        page.changed();
        page.changed();

        const [picture, ...others] = block.querySelectorAll("img");

        assert.equal(others.length, 0);
        assert.deepEqual([picture.attributes.src, picture.attributes.alt], ["/files?id=1", "How it works"]);
        assert.equal(picture.closest(".ks-addon-picture").attributes["data-align"], "center");
        assert.equal(picture.closest(".wx-addon-body-widget") !== null, editor);

        // the file has two pixels for each of the page
        picture.naturalWidth = 401;
        picture.listeners.load();
        assert.equal(picture.width, 201);

        picture.listeners.error();
        page.changed();
        assert.equal(block.querySelectorAll("img").length, 0);
        assert.deepEqual(texts(block, ".ks-addon-quiet"), ["The picture is not available."]);
    }
});

test("a picture with a width fills its block, and one without a description is still named", () => {
    const page = load({ language: "de" });
    const block = stored(page, { "addon-id": "x-gone", image: "/files?id=1", alt: "", width: "50" });

    page.changed();

    const picture = block.querySelector("img");

    picture.naturalWidth = 400;
    picture.listeners.load();

    assert.equal(picture.width, undefined);
    assert.equal(picture.attributes.alt, "Bild");
    assert.equal(picture.closest(".ks-addon-picture").attributes["data-width"], "50");
});

test("only what nobody has drawn is replaced, and only by a file of the installation", () => {
    const page = load({ framework: { "x-there": {} } });
    const there = stored(page, { "addon-id": "x-there", image: "/files?id=1" });
    const drawn = stored(page, { "addon-id": "x-gone", image: "/files?id=1" });
    const bare = stored(page, { "addon-id": "x-gone" });
    const foreign = ["https://example.com/a.png", "//example.com/a.png", "/\\example.com/a.png", "/\t/example.com/a.png", "/\n/example.com/a.png", "/\r\\example.com/a.png", "javascript:alert(1)", "data:image/png;base64,AAAA", ""]
        .map((image) => stored(page, { "addon-id": "x-gone", image }));

    drawn.replaceChildren("text");
    page.changed();

    assert.deepEqual([there, drawn, bare, ...foreign].flatMap((x) => x.querySelectorAll("img")), []);
    assert.equal(drawn.textContent, "text");
});

test("a formula without its plugin is shown by its LaTeX, reading and editing", () => {
    const page = load();

    for (const editor of [false, true]) {
        const block = stored(page, { "addon-id": "x-gone", latex: " \\frac{a}{b} ", align: "right", size: "150", tag: " 3 " }, editor);
        const inline = page.body.appendChild(page.element("span", { class: editor ? "wx-addon-inline-frame" : "wx-content-inline", "data-addon-id": "x-gone-inline", "data-latex": "x<b>^2" },
            page.element("span", { class: "card-body p-2 wx-addon-body-widget" })));

        page.changed();
        page.changed();

        const formula = block.querySelector(".ks-addon-formula");

        assert.equal(formula.attributes["data-align"], "right");
        assert.deepEqual(formula.children.map((x) => [x.tag, x.textContent]), [["code", "\\frac{a}{b}"], ["span", "(3)"]]);
        assert.equal(formula.closest(".wx-addon-body-widget") !== null, editor);
        assert.equal(block.querySelectorAll("code").length, 1);

        // within a text it is the LaTeX alone, and never read as markup
        assert.deepEqual(inline.querySelector(".wx-addon-body-widget").childNodes.map((x) => [x.tag, x.textContent, x.children.length]), [["code", "x<b>^2", 0]]);
    }
});

test("a formula its plugin draws, an empty one and one with a picture keep their LaTeX to themselves", () => {
    const page = load({ framework: { "x-there": {} } });
    const blocks = [{ "addon-id": "x-there", latex: "x" }, { "addon-id": "x-gone", latex: " " }, { "addon-id": "x-gone", latex: "x", image: "/files?id=1" }].map((x) => stored(page, x));

    page.changed();

    assert.deepEqual(blocks.flatMap((x) => x.querySelectorAll("code")), []);
    assert.equal(blocks[2].querySelectorAll("img").length, 1);
});
