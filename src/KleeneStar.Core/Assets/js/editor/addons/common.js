var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The shared helpers of KleeneStar's editor add-ons (kleenestar.editoraddons.md).
 *
 * The framework's editor offers a registry of add-ons (webexpress.webui.EditorAddOns): a block or
 * inline element the author picks from the add-on library ({{ or the puzzle button), configures
 * through a property dialog and places in the text. The document stores only the add-on's name
 * and its properties; what it shows is drawn anew by its renderer in the editor and in the
 * reading view, and a controller registered for the rendered element (Controller.registerClass)
 * brings it to life - which is what lets an add-on here show live data of the installation.
 *
 * One file per add-on beside this one, the way the framework's own add-ons are written
 * (editor/addons/*.js): object.js (ks-object), list.js (ks-list), count.js (ks-count),
 * news.js (ks-news), include.js (ks-include), children.js (ks-children), related.js
 * (ks-related), history.js (ks-history), labels.js (ks-labels), gantt.js (ks-gantt),
 * attachments.js (ks-attachments), legacy.js (ks-toc, ks-status), callout.js (ks-callout) and
 * print.js (ks-pagebreak, ks-orientation).
 *
 * The objects are read from /api/1/editor/objects, whose address the page names in
 * <meta name="kleenestar.editor.objects"> (EditorAddonMetaFragment). That endpoint reads through
 * the object manager, so every reader sees only what they may open: the same list in the same
 * document shows different objects to different readers, and a reference to a classified record
 * says "not found" instead of its title.
 *
 * The controller registry removes the class it adopted an element by, so every widget carries
 * two: ks-addon-* for the stylesheet and wx-kleenestar-addon-* for the registry. And the reading
 * view sets white-space: pre-wrap on the document, so the markup a controller writes carries no
 * whitespace between its elements - a line break there is a blank line on the page.
 *
 * The labels come from the kleenestar.core client translations (Assets/js/i18n), included ahead
 * of these files, because the registry reads them as plain strings when an add-on registers.
 */
kleenestar.core.EditorAddons = new class {
    /**
     * The prefix of the add-ons' client texts.
     */
    PREFIX = "kleenestar.core:editor.addon.";

    /**
     * The meta element naming the objects endpoint.
     */
    META_NAME = "kleenestar.editor.objects";

    /**
     * The meta element naming the media endpoint, the pictures of an object.
     */
    MEDIA_META_NAME = "kleenestar.editor.media";

    /**
     * The meta element naming the blog feed endpoint.
     */
    NEWS_META_NAME = "kleenestar.editor.news";

    /**
     * The meta element naming the endpoint the content of other pages is read from.
     */
    INCLUDE_META_NAME = "kleenestar.editor.include";

    /**
     * The meta element naming the endpoint the changes of a page are read from.
     */
    HISTORY_META_NAME = "kleenestar.editor.history";

    /**
     * The meta element naming the endpoint labels are read from.
     */
    LABELS_META_NAME = "kleenestar.editor.labels";

    /**
     * The meta element naming the endpoint the plan of objects is read from.
     */
    PLAN_META_NAME = "kleenestar.editor.plan";

    /**
     * The meta element naming the endpoint what a setting can name is found at.
     */
    CHOICES_META_NAME = "kleenestar.editor.choices";

    /**
     * The meta element naming the endpoint a WQL prompt completes and checks a statement at.
     */
    WQL_META_NAME = "kleenestar.editor.wql";

    /**
     * The meta element naming the addresses the pages of the objects begin with.
     */
    PAGES_META_NAME = "kleenestar.editor.pages";

    /**
     * The other settings the entries of a search depend on, by what is searched.
     */
    DEPENDS_ON = { column: ["wql"] };

    /**
     * How long an answer of the objects endpoint is reused, in milliseconds.
     */
    CACHE_TTL = 30000;

    /**
     * The answers of the last few seconds, by address. The editor redraws an add-on whenever
     * the text around it changes; without this every keystroke would read the list again.
     */
    _cache = new Map();

    /**
     * Gets the category the add-ons are listed under in the library.
     * @returns {string} The category.
     */
    get category() {
        return this.t("category");
    }

    /**
     * Translates a key of the add-ons.
     * @param {string} key - The key below editor.addon.
     * @returns {string} The text.
     */
    t(key) {
        return webexpress.webui.I18N.translate(this.PREFIX + key);
    }

    /**
     * Builds an element. The children are nodes or texts; nothing is read as markup.
     * @param {string} tag - The name of the element.
     * @param {object} attributes - The attributes; null and undefined are left out.
     * @param {...(Node|string|null)} children - The children, null for none.
     * @returns {HTMLElement} The element.
     */
    el(tag, attributes, ...children) {
        const element = document.createElement(tag);

        Object.entries(attributes || {}).forEach(([name, value]) => {
            if (value !== null && value !== undefined) {
                element.setAttribute(name, String(value));
            }
        });

        children.filter((x) => x !== null && x !== undefined)
            .forEach((x) => element.appendChild(x instanceof Node ? x : document.createTextNode(String(x))));

        return element;
    }

    /**
     * Builds the note an add-on shows while it loads or when it has nothing to show.
     * @param {string} text - The message.
     * @returns {HTMLElement} The note.
     */
    note(text) {
        return this.el("span", { class: "ks-addon-quiet" }, text);
    }

    /**
     * Builds the list of the given objects, each a row with its icon and its title as a link.
     * @param {Array<object>} items - The objects.
     * @returns {HTMLElement} The list.
     */
    rows(items) {
        return this.el("ul", { class: "ks-addon-rows" }, ...items.map((item) => this.row(item,
            this.icon(item),
            this.el("a", { href: item.uri, class: "ks-addon-row-title" }, item.summary))));
    }

    /**
     * Defines the setting whether an add-on shows its entries as a list or as tiles, for a
     * plugin's add-on too. A document that holds none shows the list.
     * @returns {object} The property definition.
     */
    layoutProperty() {
        return {
            name: "layout", label: this.t("layout"), type: "select", default: "list",
            options: ["list", "tiles"].map((value) => ({ value, label: this.t("layout." + value) }))
        };
    }

    /**
     * Returns the layout as an attribute of the rendered element, where the controller finds it.
     * @param {object} data - The properties.
     * @returns {object} The data attribute; none for the list.
     */
    layoutAttributes(data) {
        return { "data-layout": data?.layout === "tiles" ? "tiles" : null };
    }

    /**
     * Returns whether an add-on shows tiles.
     * @param {HTMLElement} element - The rendered add-on.
     * @returns {boolean} True for tiles, false for a list.
     */
    showsTiles(element) {
        return element.dataset.layout === "tiles";
    }

    /**
     * Builds pages as the author chose to see them: rows with their titles, or tiles.
     * @param {HTMLElement} element - The rendered add-on.
     * @param {Array<object>} items - The pages.
     * @returns {HTMLElement} The list.
     */
    pages(element, items) {
        return this.showsTiles(element) ? this.tiles(items, (item) => ({ meta: this.meta(item) })) : this.rows(items);
    }

    /**
     * Returns the quiet line of an object: its workspace and the day it was changed last.
     * @param {object} item - The object.
     * @returns {string} The line.
     */
    meta(item) {
        return [item.workspace, this.date(item.updated)].filter(Boolean).join(" · ");
    }

    /**
     * Builds the given objects as tiles, side by side as many as fit. As soon as one of them has
     * a picture every tile has a place for it, so the titles stand on one line. A tree is told
     * by the name of the parent on the tile; the parents that are there only for their branch
     * are left out.
     * @param {Array<object>} items - The objects.
     * @param {function(object): object} [describe] - Returns what a tile shows beside picture,
     *     icon, title and text: { emblem, above, text, cells, state, meta }. The emblem stands in
     *     place of the icon, the text in place of the description, null for none; the cells are
     *     pairs of a label and an array of what it names.
     * @returns {HTMLElement} The tiles.
     */
    tiles(items, describe = () => ({})) {
        const illustrated = items.some((item) => item.image);
        const path = [];
        const tiles = [];

        for (const item of items) {
            const depth = item.depth || 0;

            path.length = depth;
            path[depth] = item;

            if (!item.context) {
                tiles.push(this._tile(item, describe(item), path[depth - 1], illustrated));
            }
        }

        // the pictures lead to their pages, not to the preview the reading view opens for others
        return this.el("ul", { class: "ks-addon-tiles", "data-wx-preview": "off" }, ...tiles);
    }

    /**
     * Builds the tile of an object. Its title is the one link, stretched over the whole tile.
     * @param {object} item - The object.
     * @param {object} parts - What the tile shows (tiles).
     * @param {object} [parent] - The object above it in a tree.
     * @param {boolean} illustrated - Whether the tile has a place for a picture.
     * @returns {HTMLElement} The tile.
     */
    _tile(item, { emblem, above, text = item.description, cells = [], state, meta }, parent, illustrated) {
        const part = (name, ...children) => children.some(Boolean)
            ? this.el("div", { class: "ks-addon-tile-" + name }, ...children)
            : null;

        return this.el("li", { class: "ks-addon-tile" },
            illustrated ? this._cover(item) : null,
            this.el("div", { class: "ks-addon-tile-body" },
                this.el("div", { class: "ks-addon-tile-head" },
                    emblem ?? this.el("span", { class: "ks-addon-tile-emblem" }, this.icon(item)),
                    this.el("div", { class: "ks-addon-tile-name" },
                        part("above", above),
                        this.el("a", { href: item.uri, class: "ks-addon-tile-title" }, this.el("span", {}, item.summary || item.key)),
                        part("below", parent ? this.t("tiles.below").replace("{0}", () => parent.summary || parent.key) : null))),
                part("text", text),
                cells.length > 0
                    ? this.el("dl", { class: "ks-addon-tile-cells" }, ...cells.flatMap(([label, content]) => [this.el("dt", {}, label), this.el("dd", {}, ...content)]))
                    : null,
                part("foot", this.chip(state), meta ? this.el("span", { class: "ks-addon-tile-meta" }, meta) : null)));
    }

    /**
     * Builds the place of the picture of a tile. Without a picture, or with one that cannot be
     * loaded, it shows the icon of the object on a tinted surface.
     * @param {object} item - The object.
     * @returns {HTMLElement} The place.
     */
    _cover(item) {
        if (!item.image) {
            return this.el("div", { class: "ks-addon-tile-cover" }, this.icon(item));
        }

        const picture = this.el("img", { class: "ks-addon-tile-picture", loading: "lazy", alt: "", src: item.image });
        const cover = this.el("div", { class: "ks-addon-tile-cover" }, picture);

        picture.addEventListener("error", () => cover.replaceChildren(this.icon(item)));

        return cover;
    }

    /**
     * Builds the leaf of a calendar, the emblem of a tile that is about a day. The day has to
     * stand in the tile as text too: the leaf is not told to a screen reader.
     * @param {object} date - The day ({ weekday, day, month }), as the reader writes it.
     * @param {boolean} [today] - Whether the leaf is highlighted.
     * @returns {HTMLElement} The leaf.
     */
    leaf(date, today) {
        return this.el("span", { class: "ks-addon-tile-leaf" + (today ? " ks-addon-tile-leaf-today" : ""), "aria-hidden": "true" },
            ...["month", "day", "weekday"].map((part) => this.el("span", { class: "ks-addon-tile-leaf-" + part }, date[part])));
    }

    /**
     * Builds the row of an object. In a tree the row is indented by its depth, which is also
     * told to a screen reader, and a parent shown only for its branch is muted.
     * @param {object} item - The object.
     * @param {...(Node|null)} children - What the row shows.
     * @returns {HTMLElement} The row.
     */
    row(item, ...children) {
        const row = this.el("li", { class: "ks-addon-row" }, ...children);

        this.indent(row, item.depth);

        if (item.depth) {
            row.setAttribute("aria-level", String(item.depth + 1));
        }

        row.classList.toggle("ks-addon-context", item.context === true);

        return row;
    }

    /**
     * Indents an element by its depth in a tree.
     * @param {HTMLElement} element - The element.
     * @param {number} [depth] - The depth, 0 for a root.
     */
    indent(element, depth) {
        if (depth > 0) {
            element.style.paddingInlineStart = (0.25 + depth * 1.25) + "rem";
        }
    }

    /**
     * Builds the note telling that there is more than what is shown.
     * @param {string|number} count - The number of entries left out.
     * @returns {HTMLElement} The note.
     */
    more(count) {
        return this.el("div", { class: "ks-addon-quiet" }, this.t("more").replace("{0}", String(count)));
    }

    /**
     * Reads a number from the settings of an add-on.
     * @param {string} value - The setting.
     * @param {number} fallback - The number where the setting names none.
     * @param {number} max - The largest number; the smallest is 1.
     * @returns {number} The number.
     */
    number(value, fallback, max) {
        const number = parseInt(value, 10);

        return Number.isNaN(number) ? fallback : Math.min(Math.max(number, 1), max);
    }

    /**
     * Returns the address of an endpoint, or null on a page that names none.
     * @param {string} [name] - The meta element naming it; the objects endpoint by default.
     * @returns {string|null} The address.
     */
    endpoint(name = this.META_NAME) {
        const meta = document.querySelector(`meta[name="${name}"]`);
        const content = meta ? (meta.getAttribute("content") || "").trim() : "";

        return content.length > 0 ? content : null;
    }

    /**
     * Reads from the objects endpoint, or from another one named by its meta element.
     * @param {object} params - The query parameters; blank ones are left out.
     * @param {string} [name] - The meta element naming the endpoint.
     * @returns {Promise<object>} The answer ({ items, total, truncated }).
     */
    async query(params, name) {
        const base = this.endpoint(name);

        if (!base) {
            throw new Error("no endpoint");
        }

        const search = new URLSearchParams();

        Object.entries(params || {}).forEach(([key, value]) => {
            if (value !== undefined && value !== null && String(value).trim() !== "") {
                search.set(key, String(value).trim());
            }
        });

        const uri = base + (base.includes("?") ? "&" : "?") + search.toString();
        const hit = this._cache.get(uri);

        if (hit && Date.now() - hit.time < this.CACHE_TTL) {
            return hit.promise;
        }

        const promise = fetch(uri, { headers: { "Accept": "application/json" }, credentials: "same-origin" })
            .then(async (response) => {
                const data = await response.json().catch(() => ({}));

                if (!response.ok) {
                    const error = new Error(data && data.error ? data.error : this.t("error"));
                    error.reason = data && data.error;
                    error.status = response.status;
                    throw error;
                }

                return data;
            });

        this._cache.set(uri, { time: Date.now(), promise });
        promise.catch(() => this._cache.delete(uri));

        return promise;
    }

    /**
     * Builds a state chip.
     * @param {object|null} state - The state of an object ({ label, tone }).
     * @returns {HTMLElement|null} The chip, or null without a state.
     */
    chip(state) {
        return state && state.label
            ? this.el("span", { class: "ks-co-chip ks-co-tone-" + (state.tone || "secondary") }, state.label)
            : null;
    }

    /**
     * Builds the icon of an object.
     * @param {object} item - The object.
     * @returns {HTMLElement} The icon.
     */
    icon(item) {
        return item.icon
            ? this.el("img", { class: "ks-addon-icon", src: item.icon, alt: "" })
            : this.el("i", { class: "ks-addon-icon " + webexpress.webui.IconSet.resolve("file") });
    }

    /**
     * Formats a date the way the reader's browser does.
     * @param {string} value - An ISO date.
     * @returns {string} The date.
     */
    date(value) {
        const parsed = value ? new Date(value) : null;

        return parsed && !isNaN(parsed) ? parsed.toLocaleDateString() : "";
    }

    /**
     * Formats a date and a time the way the reader's browser does.
     * @param {string} value - An ISO date in UTC.
     * @returns {string} The date and the time.
     */
    moment(value) {
        const parsed = value ? new Date(value) : null;

        return parsed && !isNaN(parsed) ? parsed.toLocaleString([], { dateStyle: "medium", timeStyle: "short" }) : "";
    }

    /**
     * Builds a table, in a frame that scrolls where it is wider than the page. The first cell of
     * a row names it.
     * @param {Array<Node|string>} columns - The headings.
     * @param {Array<Array<Node|string|null>>} rows - The cells of the rows.
     * @returns {HTMLElement} The table.
     */
    table(columns, rows) {
        return this.el("div", { class: "ks-addon-table-wrap" }, this.el("table", { class: "ks-addon-table" },
            this.el("thead", {}, this.el("tr", {}, ...columns.map((x) => this.el("th", { scope: "col" }, x)))),
            this.el("tbody", {}, ...rows.map((cells) => this.el("tr", {}, ...cells.map((x, index) =>
                index === 0 ? this.el("th", { scope: "row", class: "ks-addon-table-title" }, x) : this.el("td", {}, x)))))));
    }

    /**
     * Returns the key of the object the page shows, for the add-ons that are about "this page".
     * The detail pages name its id (meta kleenestar.object); the edit routes only carry it in
     * the address. Within a page that is shown in another one (ks-include) it is the page the
     * add-on was written in.
     * @param {HTMLElement} [element] - The add-on asking.
     * @returns {string|null} The id or key.
     */
    currentObject(element) {
        const included = element?.closest("[data-ks-page]");

        if (included) {
            return included.dataset.ksPage;
        }

        const meta = document.querySelector("meta[name=\"kleenestar.object\"]");
        const id = meta ? (meta.getAttribute("content") || "").trim() : "";

        if (id) {
            return id;
        }

        const match = window.location.pathname.match(/\/(?:document|blog|issue|asset)\/([^/]+)/i);

        return match ? decodeURIComponent(match[1]) : null;
    }

    /**
     * Returns the key of the object whose page an address leads to.
     * @param {string} text - The text, nothing but the address.
     * @returns {string|null} The key; null for any other text and for an address with a query or
     *     a fragment, which leads to something within the page.
     */
    keyOf(text) {
        const address = (text || "").trim();

        if (/\s/.test(address)) {
            return null;
        }

        try {
            const { origin, pathname, search, hash } = new URL(address);

            for (const page of (this.endpoint(this.PAGES_META_NAME) || "").split(" ").filter(Boolean)) {
                const start = new URL(page, window.location.origin);
                // the installation may be reached under another name than its own
                const own = origin === start.origin || origin === window.location.origin;
                const key = own && !search && !hash && pathname.startsWith(start.pathname)
                    ? pathname.slice(start.pathname.length).match(/^([^/]+-\d+)\/?$/)
                    : null;

                if (key) {
                    return decodeURIComponent(key[1]);
                }
            }
        } catch {
            // no address
        }

        return null;
    }

    /**
     * Defines a setting that names something of the application - an object, a page or
     * columns. The author looks for it and picks it; the document stores its key or name.
     * @param {string} name - The name of the property.
     * @param {string} of - What is searched: object, page or column.
     * @param {string} label - The label.
     * @param {string} placeholder - What is shown while nothing is chosen.
     * @param {object} [options] - Further members of the definition.
     * @returns {object} The property definition.
     */
    lookup(name, of, label, placeholder, options = {}) {
        return { name, label, placeholder, type: "search", default: "", ...options, search: (term, context) => this.choices(of, term, context) };
    }

    /**
     * Finds what a setting can name, as the author may see it.
     * @param {string} of - What is searched.
     * @param {string} term - The text typed, blank for the first entries.
     * @param {object} context - What is chosen (values) and the other settings (data).
     * @returns {Promise<Array<object>>} The entries ({ value, text, image, group }).
     */
    async choices(of, term, { values, data }) {
        const others = Object.fromEntries((this.DEPENDS_ON[of] || []).map((name) => [name, data[name]]));
        const object = of === "page" ? this.currentObject() : null;

        return (await this.query({ of, q: term, value: values.join(","), ...others, object }, this.CHOICES_META_NAME)).items || [];
    }

    /**
     * Defines the setting an add-on selects objects by: a WQL statement, written in the prompt
     * of the advanced search with its completion, its check and its history.
     * @param {string} [hint] - The key of the text telling what a blank statement selects.
     * @returns {object} The property definition.
     */
    filterProperty(hint = "filter.wql.hint") {
        return { name: "wql", label: this.t("filter.wql"), type: "text", default: "", create: (id) => this._prompt(id, this.t(hint)) };
    }

    /**
     * Builds the field of a WQL statement. The prompt is a control of the framework, which a
     * page gets from the server; here it is handed its service by hand and registered for its
     * element, so that it is destroyed together with the dialog's content.
     * @param {string} id - The id the label of the setting points at.
     * @param {string} hint - The text below the prompt.
     * @returns {HTMLElement} The field, read and filled through its value.
     */
    _prompt(id, hint) {
        const uri = this.endpoint(this.WQL_META_NAME);
        const host = this.el("div", {});
        const note = this.el("div", { id: id + "-hint", class: "form-text" }, hint);
        const field = this.el("div", { id }, host, note);

        host._wxServiceDescriptors = uri ? [{ name: "data", kind: "rest", baseUri: uri, method: "GET" }] : [];

        const prompt = new webexpress.webapp.WqlPromptCtrl(host);
        const input = host.querySelector("[role='combobox']");

        webexpress.webui.Controller.instanceMap.set(host, prompt);
        input?.setAttribute("aria-label", this.t("filter.wql"));
        input?.setAttribute("aria-describedby", note.id);

        Object.defineProperty(field, "value", {
            get: () => prompt.value.trim(),
            set: (value) => { prompt.value = value; }
        });

        return field;
    }

    /**
     * Writes the settings that selected objects before a WQL statement did - workspace, class,
     * kind, state and assignee - as such a statement, for the settings dialog of an add-on
     * that still carries them.
     * @param {object} data - The settings as the document holds them.
     * @returns {object} The settings of today; a statement among them is kept and narrowed.
     */
    upgradeFilter(data) {
        const { workspace, class: name, kind, state, mine, ...settings } = data;
        const blank = (value) => String(value ?? "").trim() === "";
        const text = (value) => "\"" + String(value).trim().replaceAll("\"", "\"\"") + "\"";
        const former = [
            blank(workspace) ? null : "Workspace.Key = " + text(workspace),
            blank(name) ? null : "Class.Name = " + text(name),
            blank(kind) || kind === "any" ? null : "Kind = " + text(kind),
            { open: "isOpen()", done: "isDone()" }[state],
            mine === "me" ? "Assignee = currentUser()" : null
        ].filter(Boolean);
        const wql = String(settings.wql ?? "").trim();
        const end = this._conditionEnd(wql);
        const condition = wql.slice(0, end).trim();
        const all = [...former, former.length > 0 && /\bor\b/i.test(condition) ? "(" + condition + ")" : condition];

        return { ...settings, wql: [all.filter(Boolean).join(" and "), wql.slice(end)].filter(Boolean).join(" ") };
    }

    /**
     * Finds where the condition of a WQL statement ends and its order or its paging begins.
     * @param {string} wql - The statement.
     * @returns {number} The position; the length of a statement that is a condition alone.
     */
    _conditionEnd(wql) {
        let depth = 0;
        let quote = null;

        for (let index = 0; index < wql.length; index++) {
            const char = wql[index];

            if (quote) {
                // a quote written twice closes the text and opens it again
                quote = char === quote ? null : quote;
            } else if (char === "\"" || char === "'") {
                quote = char;
            } else if (char === "(" || char === ")") {
                depth += char === "(" ? 1 : -1;
            } else if (depth === 0 && !/[\w.]/.test(wql[index - 1] ?? "") && /^(order\s+by|take|skip)\b/i.test(wql.slice(index))) {
                return index;
            }
        }

        return wql.length;
    }

    /**
     * Reads the filter an add-on carries on its element. The other settings beside the WQL
     * statement are those of documents written before it.
     * @param {HTMLElement} element - The rendered add-on.
     * @returns {object} The query parameters.
     */
    filterOf(element) {
        return {
            workspace: element.dataset.workspace,
            class: element.dataset.class,
            kind: element.dataset.kind,
            state: element.dataset.state === "all" ? "" : element.dataset.state,
            mine: element.dataset.mine === "me" ? "1" : "",
            wql: element.dataset.wql
        };
    }

    /**
     * Returns the filter settings as attributes of the rendered element, where the controller
     * finds them.
     * @param {object} data - The properties.
     * @returns {object} The data attributes; none for a setting the document does not hold.
     */
    filterAttributes(data) {
        return Object.fromEntries(["workspace", "class", "kind", "state", "mine", "wql"]
            .map((name) => ["data-" + name, data[name] || null]));
    }

    /**
     * Renders a message in place of what could not be shown.
     * @param {HTMLElement} element - The add-on.
     * @param {string} text - The message.
     */
    quiet(element, text) {
        element.replaceChildren(this.note(text));
    }
};
