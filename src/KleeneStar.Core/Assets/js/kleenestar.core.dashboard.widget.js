var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Draws the KleeneStar widgets whose content the server computes.
 *
 * A widget registered through widgets/kleenestar.js (or a plugin's widget file) calls
 * kleenestar.core.DashboardWidget.render(container, data, query) from its render function. The
 * content is asked from the board the widget sits on: a POST of the type, the settings, the page
 * and the board's query to the board's own address (RestApiObjectKindDashboard, the insight's
 * View), which computes it in the board's workspace and kind or insight, for the reader. The
 * answer has one of four shapes - list, number, bars, progress - drawn alike for every widget
 * (DashboardWidgetData on the server).
 *
 * The query is the framework board's (webexpress.webui.DashboardCtrl.query): the term of the
 * search box and the chips of the quickbar its BindSearch and BindQuickbar follow. The board hands
 * it to every renderer and draws the widgets registered as queryable again when it changes; the
 * server applies it to the types that declare FiltersObjects.
 *
 * The board renders every widget again on each change of its layout, so an answer is kept per
 * widget for a minute and drawn at once while it is fresh; a change of the settings or of the
 * query asks anew and starts a paged list on its first page. A list that shows a part of its
 * entries gets a pager in one line below it (‹ 11–20 / 133 ›); the page a widget is on is kept
 * with the widget until the page is left, not stored. When the board draws a widget, its card is
 * not yet in the page: the board is found once the card is attached.
 */
kleenestar.core.DashboardWidget = new class {
    /**
     * How long an answer is drawn again without asking, in milliseconds.
     */
    FRESH_FOR = 60000;

    /**
     * The answers, per widget of a board.
     */
    _answers = new WeakMap();

    /**
     * The first entry of the page each widget of a board is on.
     */
    _offsets = new WeakMap();

    /**
     * The key of the settings and query each widget was last drawn for, and its request in
     * flight, so an obsolete response cannot draw over a newer one or move the pager.
     */
    _queries = new WeakMap();
    _loads = new WeakMap();

    /**
     * The query of the board each widget was last handed.
     */
    _boardQueries = new WeakMap();

    /**
     * Draws the content of a widget into its card body.
     * @param {HTMLElement} container - The card body.
     * @param {object} data - The widget of the board.
     * @param {object} [query] - The board's query: search, searchType, filters and revision.
     */
    render(container, data, query) {
        container.classList.add("ks-dw");
        this._boardQueries.set(data, query);
        this._placeholder(container);
        this._whenAttached(container, () => this._renderAttached(container, data));
    }

    /**
     * Forgets every answer, so the next drawing asks the server.
     */
    clear() {
        this._answers = new WeakMap();
    }

    /**
     * Translates the board's query into the fields of the widget request.
     * @param {object} [query] - The board's query.
     * @returns {object} The search, the expression and the chips, empty without a query.
     */
    _request(query) {
        if (!query) {
            return {};
        }

        const wql = query.searchType === "wql";

        return {
            search: wql ? "" : (query.search || ""),
            wql: wql ? (query.search || "") : "",
            filters: [...(query.filters || [])]
        };
    }

    /**
     * Loads or restores the card for the board's current query.
     * @param {HTMLElement} container - The attached card body.
     * @param {object} data - The widget of the board.
     * @param {number} [page] - The offset explicitly requested by the pager.
     */
    _renderAttached(container, data, page) {
        const query = this._boardQueries.get(data);
        const request = this._request(query);
        // the revision tells a repeated selection apart: the definition of a chip changed
        const key = JSON.stringify([data.id, data.params || {}, request, query?.revision ?? 0]);

        if (this._queries.get(data) !== key) {
            this._queries.set(data, key);
            this._offsets.delete(data);
        }

        if (page !== undefined) {
            this._offsets.set(data, page);
        }

        const offset = this._offset(data);
        const kept = this._answers.get(data);
        if (kept?.key === key && kept.offset === offset && Date.now() - kept.at < this.FRESH_FOR) {
            this._loads.delete(data);
            this._draw(container, kept.content, data);
            return;
        }

        const pending = this._loads.get(data);
        if (pending?.key === key && pending.offset === offset && pending.container === container) {
            return;
        }

        if (page === undefined) {
            this._placeholder(container);
        } else {
            container.classList.add("ks-dw-turning");
        }
        this._load(container, data, key, request);
    }

    /**
     * Returns the first entry of the page a widget is on.
     * @param {object} data - The widget of the board.
     * @returns {number} The offset, 0 for the first page.
     */
    _offset(data) {
        return this._offsets.get(data) || 0;
    }

    /**
     * Calls back once the element is part of the page; the board appends the card after the
     * widget drew into it.
     * @param {HTMLElement} element - The element.
     * @param {Function} callback - The function to call.
     * @param {number} [tries=20] - The frames left to wait.
     */
    _whenAttached(element, callback, tries = 20) {
        if (element.isConnected) {
            callback();
            return;
        }

        if (tries <= 0) {
            return;
        }

        const next = () => this._whenAttached(element, callback, tries - 1);

        if (typeof requestAnimationFrame === "function") {
            requestAnimationFrame(next);
        } else {
            setTimeout(next, 16);
        }
    }

    /**
     * Asks the board for the content of the widget and draws it.
     * @param {HTMLElement} container - The card body.
     * @param {object} data - The widget of the board.
     * @param {string} key - The type, settings and query the answer is for.
     * @param {object} query - The search, the expression and the chips to send.
     */
    _load(container, data, key, query) {
        const uri = this._boardUri(container);

        if (!uri) {
            this._draw(container, { error: this._t("dashboard.widget.unavailable") });
            return;
        }

        const pending = { key: key, offset: this._offset(data), container: container };
        this._loads.set(data, pending);

        const init = {
            method: "POST",
            credentials: "same-origin",
            headers: { "Content-Type": "application/json", "Accept": "application/json" },
            body: JSON.stringify({ type: data.id, params: data.params || {}, offset: pending.offset, ...query })
        };

        const request = window.webexpress?.webapp?.ServiceRegistry?.request
            ? webexpress.webapp.ServiceRegistry.request(uri, init)
            : fetch(uri, init).then(async (r) => ({ ok: r.ok, data: await r.json().catch(() => null) }));

        request
            .then((result) => {
                if (this._loads.get(data) !== pending) {
                    return;
                }
                this._loads.delete(data);

                const content = result && result.ok && result.data
                    ? result.data
                    : { error: (result && result.data && result.data.message) || this._t("dashboard.widget.failed") };

                if (result && result.ok) {
                    // the server moves a page past the end back to the last one
                    if (content.paging) {
                        this._offsets.set(data, content.paging.offset);
                    } else {
                        this._offsets.delete(data);
                    }
                    this._answers.set(data, { key: key, offset: this._offset(data), at: Date.now(), content: content });
                }

                // the board may have drawn the widget again meanwhile; this card is gone then
                if (container.isConnected) {
                    this._draw(container, content, data);
                }
            })
            .catch(() => {
                if (this._loads.get(data) !== pending) {
                    return;
                }
                this._loads.delete(data);
                if (container.isConnected) {
                    this._draw(container, { error: this._t("dashboard.widget.failed") });
                }
            });
    }

    /**
     * Returns the address of the board a card sits on, as a path of this site.
     * @param {HTMLElement} element - An element of the card.
     * @returns {string|null} The address, or null when no board is found.
     */
    _boardUri(element) {
        const Board = window.webexpress?.webapp?.DashboardCtrl;
        const board = webexpress.webui.Controller.getClosestInstance(element, Board);
        const raw = board && (board._restUri || (board._service && board._service.baseUri));

        if (!raw) {
            return null;
        }

        try {
            const url = new URL(raw, document.baseURI);

            return url.origin === window.location.origin ? url.pathname + url.search : url.href;
        } catch (e) {
            return raw;
        }
    }

    /**
     * Shows that the content is on its way.
     * @param {HTMLElement} container - The card body.
     */
    _placeholder(container) {
        container.replaceChildren();

        const glow = document.createElement("div");
        glow.className = "placeholder-glow";

        for (const width of [10, 8, 9]) {
            const line = document.createElement("span");
            line.className = "placeholder col-" + width + " d-block mb-2";
            glow.appendChild(line);
        }

        container.appendChild(glow);
    }

    /**
     * Draws an answer.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     * @param {object} [data] - The widget of the board, which a pager turns the pages of.
     */
    _draw(container, content, data) {
        container.replaceChildren();
        container.classList.remove("ks-dw-turning");

        if (content.error) {
            const error = document.createElement("div");
            error.className = "ks-dw-error";
            error.textContent = content.error;
            container.appendChild(error);
            return;
        }

        switch (content.shape) {
            case "list":
                this._list(container, content);
                break;
            case "number":
                this._number(container, content);
                break;
            case "bars":
                this._bars(container, content);
                break;
            case "progress":
                this._progress(container, content);
                break;
            default:
                break;
        }

        if (content.paging && data) {
            container.appendChild(this._pager(container, content.paging, data));
        }

        if (content.more && content.more.text) {
            const more = document.createElement(content.more.uri ? "a" : "div");
            more.className = "ks-dw-more";
            more.textContent = content.more.text;
            if (content.more.uri) {
                more.href = content.more.uri;
            }
            container.appendChild(more);
        }
    }

    /**
     * Builds the pager of a list: one line with the range shown and two arrows.
     * @param {HTMLElement} container - The card body.
     * @param {object} paging - The page shown: offset, limit, total.
     * @param {object} data - The widget of the board.
     * @returns {HTMLElement} The pager.
     */
    _pager(container, paging, data) {
        const pager = document.createElement("nav");
        pager.className = "ks-dw-pager";
        pager.setAttribute("aria-label", this._t("dashboard.widget.pager"));

        const last = Math.min(paging.offset + paging.limit, paging.total);
        const lang = document.documentElement.lang || undefined;
        const number = (value) => Number(value).toLocaleString(lang);

        const button = (label, icon, offset, enabled) => {
            const element = document.createElement("button");
            element.type = "button";
            element.className = "ks-dw-pager-step";
            element.title = label;
            element.setAttribute("aria-label", label);
            element.disabled = !enabled;
            const symbol = document.createElement("i");
            symbol.className = webexpress.webui.IconSet.resolve(icon);
            symbol.setAttribute("aria-hidden", "true");
            element.appendChild(symbol);
            element.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();
                this._renderAttached(container, data, offset);
            });
            return element;
        };

        const range = document.createElement("span");
        range.className = "ks-dw-pager-range";
        range.textContent = number(paging.offset + 1) + "–" + number(last) + " / " + number(paging.total);

        const final = Math.floor((paging.total - 1) / paging.limit) * paging.limit;

        pager.append(
            button(this._t("dashboard.widget.pager.first"), "angles-left", 0, paging.offset > 0),
            button(this._t("dashboard.widget.pager.previous"), "chevron-left", Math.max(0, paging.offset - paging.limit), paging.offset > 0),
            range,
            button(this._t("dashboard.widget.pager.next"), "chevron-right", paging.offset + paging.limit, last < paging.total),
            button(this._t("dashboard.widget.pager.last"), "angles-right", final, last < paging.total)
        );

        return pager;
    }

    /**
     * Draws the text shown when there is nothing to show.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     */
    _empty(container, content) {
        const empty = document.createElement("div");
        empty.className = "ks-co-empty";
        empty.textContent = content.empty || "";
        container.appendChild(empty);
    }

    /**
     * Draws a list of entries.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     */
    _list(container, content) {
        const items = content.items || [];

        if (items.length === 0) {
            this._empty(container, content);
            return;
        }

        if (content.columns) {
            this._table(container, content, items);
            return;
        }

        const list = document.createElement("ul");
        list.className = "ks-dw-list";

        for (const item of items) {
            const row = document.createElement("li");
            row.className = "ks-dw-item";

            if (item.icon) {
                const icon = document.createElement("img");
                icon.className = "ks-dw-icon";
                icon.src = item.icon;
                icon.alt = "";
                row.appendChild(icon);
            }

            const text = document.createElement("div");
            text.className = "ks-dw-text";

            const title = document.createElement(item.uri ? "a" : "span");
            title.className = "ks-dw-title";
            title.textContent = item.title || "";
            if (item.uri) {
                title.href = item.uri;
            }
            text.appendChild(title);

            const meta = [item.meta, this._date(item.date, item.dateStyle)].filter((x) => x);
            if (meta.length > 0) {
                const line = document.createElement("div");
                line.className = "ks-dw-meta";
                line.textContent = meta.join(" · ");
                if (item.date) {
                    line.title = this._date(item.date, "datetime");
                }
                text.appendChild(line);
            }

            if (item.teaser) {
                const teaser = document.createElement("div");
                teaser.className = "ks-dw-teaser";
                teaser.textContent = item.teaser;
                text.appendChild(teaser);
            }

            row.appendChild(text);

            if (item.badge) {
                const chip = document.createElement("span");
                chip.className = "ks-co-chip ks-co-tone-" + (item.tone || "secondary");
                chip.textContent = item.badge;
                row.appendChild(chip);
            }

            list.appendChild(row);
        }

        container.appendChild(list);
    }

    /**
     * Draws a list as a table: the title and the columns the settings chose.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer, with columns and a cell per column in every item.
     * @param {object[]} items - The entries.
     */
    _table(container, content, items) {
        const wrapper = document.createElement("div");
        wrapper.className = "ks-dw-table-wrap";

        const table = document.createElement("table");
        table.className = "ks-dw-table";

        const head = table.createTHead().insertRow();
        const columns = [{ label: this._t("dashboard.widget.column.title") }, ...content.columns];
        for (const column of columns) {
            const cell = document.createElement("th");
            cell.scope = "col";
            cell.textContent = column.label || "";
            head.appendChild(cell);
        }

        const body = table.createTBody();
        for (const item of items) {
            const row = body.insertRow();
            const first = row.insertCell();
            first.className = "ks-dw-table-title";

            // the hierarchy: one step of indent per level, the parents there for context muted
            if (item.depth) {
                first.style.paddingLeft = (0.5 + item.depth * 1.25) + "rem";
            }
            if (item.context) {
                row.className = "ks-dw-table-context";
            }

            if (item.icon) {
                const icon = document.createElement("img");
                icon.className = "ks-dw-icon";
                icon.src = item.icon;
                icon.alt = "";
                first.appendChild(icon);
            }

            const title = document.createElement(item.uri ? "a" : "span");
            title.textContent = item.title || "";
            if (item.uri) {
                title.href = item.uri;
            }
            first.appendChild(title);

            for (const value of item.cells || []) {
                const cell = row.insertCell();

                if (value.date) {
                    cell.textContent = this._date(value.date, "relative");
                    cell.title = this._date(value.date, "datetime");
                } else if (value.tone) {
                    const chip = document.createElement("span");
                    chip.className = "ks-co-chip ks-co-tone-" + value.tone;
                    chip.textContent = value.text || "";
                    cell.appendChild(chip);
                } else {
                    cell.textContent = value.text || "";
                }
            }
        }

        wrapper.appendChild(table);
        container.appendChild(wrapper);
    }

    /**
     * Draws one large figure.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     */
    _number(container, content) {
        const figure = document.createElement("div");
        figure.className = "ks-dw-number";

        const value = document.createElement("span");
        value.className = "ks-dw-number-value";
        value.textContent = content.value ?? "";
        figure.appendChild(value);

        if (content.label) {
            const label = document.createElement("span");
            label.className = "ks-dw-number-label";
            label.textContent = content.label;
            figure.appendChild(label);
        }

        container.appendChild(figure);
    }

    /**
     * Draws one bar per group, each measured against the largest.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     */
    _bars(container, content) {
        const segments = content.segments || [];

        if (segments.length === 0) {
            this._empty(container, content);
            return;
        }

        const largest = Math.max(1, ...segments.map((x) => x.value || 0));
        const total = content.total || segments.reduce((sum, x) => sum + (x.value || 0), 0);
        const bars = document.createElement("div");
        bars.className = "ks-dw-bars";

        segments.forEach((segment, index) => {
            const row = document.createElement("div");
            row.className = "ks-dw-bar ks-co-tone-" + (segment.tone || this._palette(index));
            // the row only groups its cells (display: contents), so the cells carry the hint
            const hint = segment.label + ": " + segment.value
                + (total > 0 ? " (" + Math.round(100 * segment.value / total) + " %)" : "");

            const label = document.createElement("span");
            label.className = "ks-dw-bar-label";
            label.textContent = segment.label;

            const track = document.createElement("span");
            track.className = "ks-dw-bar-track";

            const fill = document.createElement("span");
            fill.className = "ks-dw-bar-fill";
            fill.style.width = (100 * (segment.value || 0) / largest) + "%";
            track.appendChild(fill);

            const value = document.createElement("span");
            value.className = "ks-dw-bar-value";
            value.textContent = String(segment.value);

            label.title = hint;
            track.title = hint;
            row.append(label, track, value);
            bars.appendChild(row);
        });

        container.appendChild(bars);
    }

    /**
     * Draws a stacked bar of segments, its caption and its legend.
     * @param {HTMLElement} container - The card body.
     * @param {object} content - The answer.
     */
    _progress(container, content) {
        const segments = content.segments || [];
        const total = content.total || 0;

        if (total === 0 || segments.length === 0) {
            this._empty(container, content);
            return;
        }

        if (content.label) {
            const caption = document.createElement("div");
            caption.className = "ks-dw-progress-label";
            caption.textContent = content.label;
            container.appendChild(caption);
        }

        const bar = document.createElement("div");
        bar.className = "ks-co-bar";

        const legend = document.createElement("div");
        legend.className = "ks-co-legend";

        segments.forEach((segment, index) => {
            const tone = "ks-co-tone-" + (segment.tone || this._palette(index));

            const seg = document.createElement("span");
            seg.className = "ks-co-seg " + tone;
            seg.style.width = (100 * segment.value / total) + "%";
            seg.title = segment.label + ": " + segment.value;
            bar.appendChild(seg);

            const entry = document.createElement("span");
            entry.className = "ks-co-legend-item " + tone;
            entry.textContent = segment.label + " " + segment.value;
            legend.appendChild(entry);
        });

        container.append(bar, legend);
    }

    /**
     * Returns the tone of a group that has none of its own.
     * @param {number} index - The position of the group.
     * @returns {string} The tone.
     */
    _palette(index) {
        const tones = ["primary", "info", "success", "warning", "danger", "secondary"];

        return tones[index % tones.length];
    }

    /**
     * Writes a moment in the reader's language.
     * @param {string} value - The moment, as an ISO text in UTC.
     * @param {string} style - relative, datetime or date.
     * @returns {string} The text, or an empty one without a moment.
     */
    _date(value, style) {
        if (!value) {
            return "";
        }

        // a moment without zone is UTC, as the server writes it
        const text = /[zZ]|[+-]\d\d:?\d\d$/.test(value) ? value : value + "Z";
        const date = new Date(text);

        if (isNaN(date.getTime())) {
            return "";
        }

        const lang = document.documentElement.lang || navigator.language || "en";

        if (style === "date") {
            return date.toLocaleDateString(lang, { dateStyle: "medium", timeZone: "UTC" });
        }

        if (style === "relative" && typeof Intl.RelativeTimeFormat === "function") {
            const seconds = (date.getTime() - Date.now()) / 1000;
            const units = [["year", 31536000], ["month", 2592000], ["week", 604800], ["day", 86400], ["hour", 3600], ["minute", 60]];
            const format = new Intl.RelativeTimeFormat(lang, { numeric: "auto" });

            for (const [unit, size] of units) {
                if (Math.abs(seconds) >= size) {
                    return format.format(Math.round(seconds / size), unit);
                }
            }

            return format.format(0, "minute");
        }

        return date.toLocaleString(lang, { dateStyle: "medium", timeStyle: "short" });
    }

    /**
     * Translates a text of the core.
     * @param {string} key - The key without namespace.
     * @returns {string} The text.
     */
    _t(key) {
        return webexpress.webui.I18N.translate("kleenestar.core:" + key);
    }
}
