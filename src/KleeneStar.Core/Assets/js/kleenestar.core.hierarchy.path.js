var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The levels editor of the hierarchy path dialog: a chain of levels, each holding the rules it
 * nests by - several at once, merged - and an optional WQL filter narrowing its rows.
 *
 * The host (WebControl/HierarchyPathInput) carries the rules of the catalog (data-rules, each
 * with what it yields and whether it applies below objects and follows links), the relation
 * types a link rule may follow (data-relations), the levels to start from (data-value), the
 * maximum number of levels (data-max-levels).
 *
 * Every level is a card: its number, buttons moving and removing it, the rules as toggle chips
 * - a rule that cannot yield anything below the level above (a class rule below a level of
 * objects) is disabled with its reason - the settings of a link rule (relation types,
 * direction, recursive), and the filter. A sentence below the levels reads the whole path, so
 * what the tree will show is visible before it is saved.
 *
 * The levels are submitted through one hidden input as JSON
 * ({ levels: [{ rules: [{ key, relationTypes, direction, recursive }], wql }] }); the inputs
 * inside carry no name, so they post nothing themselves. Saving, removing and announcing a
 * path is the business of the managing dialog (kleenestar.core.hierarchy.path.manage.js).
 */
kleenestar.core.HierarchyPathCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The prefix of the client translations.
     */
    static PREFIX = "kleenestar.core:hierarchypath.editor.";

    /**
     * Constructor
     * @param {HTMLElement} element - The host element rendered by HierarchyPathInput.
     */
    constructor(element) {
        super(element);

        const id = element.getAttribute("id");
        const name = element.getAttribute("name") || "levels";

        this._rules = this._parse(element.dataset.rules, []);
        this._relations = this._parse(element.dataset.relations, []);
        this._maxLevels = parseInt(element.dataset.maxLevels, 10) || 6;
        this._levels = [];

        // the prototype of the WQL prompt each level filters with (HierarchyPathInput)
        this._wqlPrototype = element.querySelector("template.ks-hierarchypath-wql")?.content?.firstElementChild || null;

        element.removeAttribute("id");
        element.removeAttribute("name");
        element.classList.add("ks-hierarchypath");

        this._hidden = document.createElement("input");
        this._hidden.type = "hidden";
        this._hidden.name = name;
        if (id) {
            this._hidden.id = id;
        }

        this._list = document.createElement("ol");
        this._list.className = "ks-hierarchypath-levels";
        this._list.setAttribute("role", "list");

        this._add = this._button("plus", this._t("level.add", "Add level"), "btn-link ks-hierarchypath-add", () => this._addLevel());

        this._sentence = document.createElement("p");
        this._sentence.className = "ks-hierarchypath-sentence";
        this._sentence.setAttribute("aria-live", "polite");

        element.replaceChildren(this._hidden, this._list, this._add, this._sentence);

        // the inputs inside report their own changes; the form hears one change of this
        // control instead, announced by _commit
        element.addEventListener("change", (event) => {
            if (event.target !== this._hidden) {
                event.stopPropagation();
            }
        });
        element.addEventListener("input", (event) => event.stopPropagation());

        this._load(this._parse(element.dataset.value, {}));

        element.removeAttribute("data-value");
        element.removeAttribute("data-rules");
        element.removeAttribute("data-relations");
        element.removeAttribute("data-max-levels");
    }

    /**
     * Gets the levels as they are submitted.
     * @returns {string} The JSON document.
     */
    get value() {
        return this._serialize();
    }

    /**
     * Sets the levels, as the JSON document or the parsed object.
     * @param {string|object} value - The levels.
     */
    set value(value) {
        this._load(typeof value === "string" ? this._parse(value, {}) : (value || {}));
    }

    /**
     * Replaces the levels.
     * @param {object|Array} document - The document or the bare list of levels.
     */
    _load(document) {
        const levels = Array.isArray(document) ? document : (Array.isArray(document?.levels) ? document.levels : []);

        this._levels = levels.map((level) => ({
            wql: level?.wql || "",
            rules: (Array.isArray(level?.rules) ? level.rules : [])
                .filter((rule) => rule && rule.key)
                .map((rule) => ({
                    key: String(rule.key).toLowerCase(),
                    relationTypes: Array.isArray(rule.relationTypes) ? rule.relationTypes.slice() : [],
                    direction: rule.direction === "incoming" ? "incoming" : "outgoing",
                    recursive: !!rule.recursive
                }))
        }));

        if (this._levels.length === 0) {
            this._levels.push({ wql: "", rules: [] });
        }

        this._render();
        this._sync(false);
    }

    /**
     * Draws every level, the add button and the sentence.
     */
    _render() {
        this._list.replaceChildren(...this._levels.map((level, index) => this._renderLevel(level, index)));
        this._add.disabled = this._levels.length >= this._maxLevels;
        this._renderSentence();
    }

    /**
     * Draws one level.
     * @param {object} level - The level.
     * @param {number} index - Its position.
     * @returns {HTMLElement} The card.
     */
    _renderLevel(level, index) {
        const item = document.createElement("li");
        item.className = "ks-hierarchypath-level";

        const head = document.createElement("div");
        head.className = "ks-hierarchypath-level-head";

        const title = document.createElement("span");
        title.className = "ks-hierarchypath-level-title";
        title.textContent = this._t("level.title", "Level {0}").replace("{0}", String(index + 1));
        head.appendChild(title);

        const up = this._button("arrow-up", this._t("level.up", "Move up"), "btn-link", () => this._move(index, -1));
        up.disabled = index === 0;
        const down = this._button("arrow-down", this._t("level.down", "Move down"), "btn-link", () => this._move(index, 1));
        down.disabled = index === this._levels.length - 1;
        const remove = this._button("trash", this._t("level.remove", "Remove level"), "btn-link text-danger", () => this._removeLevel(index));
        remove.disabled = this._levels.length === 1;
        head.append(up, down, remove);
        item.appendChild(head);

        // the root offers classes and objects; below, a level holds what the rules above yield
        const above = index === 0 ? null : this._levels[index - 1];
        const objectsOnly = above !== null && above.rules.length > 0 && above.rules.every((x) => {
            const rule = this._rule(x.key);
            return rule && !rule.yieldsClasses;
        });

        const chips = document.createElement("div");
        chips.className = "ks-hierarchypath-rules";
        chips.setAttribute("role", "group");
        chips.setAttribute("aria-label", this._t("rules", "Relationships"));

        for (const rule of this._rules) {
            const chosen = level.rules.some((x) => x.key === rule.key);
            const blocked = objectsOnly && !rule.appliesBelowObjects;
            const chip = document.createElement("button");
            chip.type = "button";
            chip.className = "btn btn-sm ks-hierarchypath-rule" + (chosen ? " active" : "");
            chip.setAttribute("aria-pressed", chosen ? "true" : "false");
            chip.title = blocked
                ? this._t("rule.blocked", "Finds nothing below the objects of the level above.")
                : (rule.description || "");
            chip.disabled = blocked && !chosen;
            if (blocked && chosen) {
                chip.classList.add("ks-hierarchypath-rule-invalid");
            }
            if (rule.icon) {
                chip.appendChild(webexpress.webui.Icon.create(rule.icon));
            }
            const label = document.createElement("span");
            label.textContent = rule.label;
            chip.appendChild(label);
            chip.addEventListener("click", () => this._toggleRule(level, rule));
            chips.appendChild(chip);
        }
        item.appendChild(chips);

        // a level goes one step; the switch of a relationship unfolds its whole tree instead
        const depths = document.createElement("div");
        depths.className = "ks-hierarchypath-depths";
        for (const settings of level.rules) {
            const rule = this._rule(settings.key);
            if (rule?.followsLinks) {
                item.appendChild(this._renderLink(rule, settings));
            } else if (rule) {
                depths.appendChild(this._renderDepth(rule, settings));
            }
        }
        if (depths.childElementCount > 0) {
            item.appendChild(depths);
        }

        const filter = document.createElement("div");
        filter.className = "ks-hierarchypath-filter";
        const caption = document.createElement("span");
        caption.textContent = this._t("filter", "Filter (WQL)");
        filter.append(caption, this._renderFilter(level));
        item.appendChild(filter);

        return item;
    }

    /**
     * Draws the filter of a level: the framework's WQL prompt cloned from the prototype the
     * server rendered, else a plain text input.
     * @param {object} level - The level.
     * @returns {HTMLElement} The filter input.
     */
    _renderFilter(level) {
        const controller = webexpress.webui.Controller;
        const host = this._wqlPrototype ? this._wqlPrototype.cloneNode(true) : null;

        if (host) {
            host.removeAttribute("id");
            // adopted at once rather than by the observer, so the text can be set right away
            controller.createInstances(host);
            const prompt = controller.getInstanceByElement(host);

            if (prompt) {
                prompt.value = level.wql || "";
                // the prompt speaks for this editor: its value becomes the level's filter, and
                // neither its value nor a sent query travels further as a change of its own
                host.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (event) => {
                    event.stopPropagation();
                    level.wql = prompt.value;
                    this._commit();
                });
                host.addEventListener(webexpress.webui.Event.CHANGE_FILTER_EVENT, (event) => event.stopPropagation());
                return host;
            }
        }

        const input = document.createElement("input");
        input.type = "text";
        input.className = "form-control form-control-sm";
        input.placeholder = this._t("filter.placeholder", "e.g. State = \"Open\"");
        input.value = level.wql || "";
        input.spellcheck = false;
        input.addEventListener("input", () => {
            level.wql = input.value;
            this._commit();
        });
        return input;
    }

    /**
     * Draws the switch of a relationship that unfolds its whole tree within the level - the
     * folder tree, the derived classes, the sub-objects - rather than going one step down.
     * @param {object} rule - The rule of the catalog.
     * @param {object} settings - The settings in the level.
     * @returns {HTMLElement} The switch.
     */
    _renderDepth(rule, settings) {
        return this._switch(this._t("depth.recursive", "{0}: all depths").replace("{0}", rule.label), settings);
    }

    /**
     * Draws the recursive switch of a rule.
     * @param {string} text - The label.
     * @param {object} settings - The settings in the level.
     * @returns {HTMLElement} The switch.
     */
    _switch(text, settings) {
        const wrap = document.createElement("label");
        wrap.className = "form-check form-switch";
        const toggle = document.createElement("input");
        toggle.type = "checkbox";
        toggle.className = "form-check-input";
        toggle.setAttribute("role", "switch");
        toggle.checked = !!settings.recursive;
        toggle.addEventListener("change", () => {
            settings.recursive = toggle.checked;
            this._commit();
        });
        const label = document.createElement("span");
        label.className = "form-check-label";
        label.textContent = text;
        wrap.append(toggle, label);
        return wrap;
    }

    /**
     * Draws the settings of a link rule: the relation types, the direction and the switch
     * following links on.
     * @param {object} rule - The rule of the catalog.
     * @param {object} settings - The settings in the level.
     * @returns {HTMLElement} The settings.
     */
    _renderLink(rule, settings) {
        const box = document.createElement("fieldset");
        box.className = "ks-hierarchypath-link";

        const legend = document.createElement("legend");
        legend.textContent = rule.label;
        box.appendChild(legend);

        const types = document.createElement("div");
        types.className = "ks-hierarchypath-link-types";
        for (const relation of this._relations) {
            const option = document.createElement("label");
            option.className = "form-check form-check-inline";
            const check = document.createElement("input");
            check.type = "checkbox";
            check.className = "form-check-input";
            check.checked = settings.relationTypes.some((x) => x.toLowerCase() === String(relation.key).toLowerCase());
            check.addEventListener("change", () => {
                settings.relationTypes = settings.relationTypes.filter((x) => x.toLowerCase() !== String(relation.key).toLowerCase());
                if (check.checked) {
                    settings.relationTypes.push(relation.key);
                }
                this._commit();
            });
            const text = document.createElement("span");
            text.className = "form-check-label";
            text.textContent = settings.direction === "incoming" && relation.inverse ? relation.inverse : relation.label;
            option.append(check, text);
            types.appendChild(option);
        }
        const hint = document.createElement("small");
        hint.className = "text-muted";
        hint.textContent = this._t("link.types.hint", "No type chosen follows every link.");
        types.appendChild(hint);
        box.appendChild(types);

        const row = document.createElement("div");
        row.className = "ks-hierarchypath-link-row";

        const direction = document.createElement("select");
        direction.className = "form-select form-select-sm";
        direction.setAttribute("aria-label", this._t("link.direction", "Direction"));
        for (const [value, label] of [["outgoing", this._t("link.outgoing", "Links it holds")], ["incoming", this._t("link.incoming", "Links pointing at it")]]) {
            const option = document.createElement("option");
            option.value = value;
            option.textContent = label;
            option.selected = settings.direction === value;
            direction.appendChild(option);
        }
        direction.addEventListener("change", () => {
            settings.direction = direction.value;
            this._commit(true);
        });

        row.append(direction, this._switch(this._t("link.recursive", "Follow the chain"), settings));
        box.appendChild(row);

        return box;
    }

    /**
     * Writes the sentence reading the whole path.
     */
    _renderSentence() {
        const parts = this._levels.map((level, index) => {
            const names = level.rules.map((x) => {
                const rule = this._rule(x.key);
                if (!rule) {
                    return x.key;
                }
                if (!rule.followsLinks) {
                    return rule.label + (x.recursive ? " (" + this._t("sentence.alldepths", "all depths") + ")" : "");
                }
                const types = x.relationTypes
                    .map((key) => this._relations.find((r) => String(r.key).toLowerCase() === key.toLowerCase()))
                    .filter((r) => r)
                    .map((r) => x.direction === "incoming" && r.inverse ? r.inverse : r.label);
                const what = types.length ? types.join(", ") : this._t("sentence.anylink", "any link");
                return rule.label + " (" + what + (x.recursive ? ", " + this._t("sentence.chain", "as a chain") : "") + ")";
            });
            const rules = names.length ? names.join(" + ") : this._t("sentence.norule", "no relationship yet");
            const filter = level.wql && level.wql.trim() ? " " + this._t("sentence.where", "where {0}").replace("{0}", level.wql.trim()) : "";
            return (index + 1) + ". " + rules + filter;
        });

        this._sentence.textContent = parts.join("  →  ");
    }

    /**
     * Turns a rule of a level on or off.
     * @param {object} level - The level.
     * @param {object} rule - The rule of the catalog.
     */
    _toggleRule(level, rule) {
        const position = level.rules.findIndex((x) => x.key === rule.key);
        if (position >= 0) {
            level.rules.splice(position, 1);
        } else {
            level.rules.push({ key: rule.key, relationTypes: [], direction: "outgoing", recursive: false });
        }
        this._commit(true);
    }

    /**
     * Adds a level at the end, nesting by parent as the most common next step.
     */
    _addLevel() {
        if (this._levels.length >= this._maxLevels) {
            return;
        }
        const objects = this._rules.find((x) => x.yieldsObjects && !x.followsLinks);
        this._levels.push({ wql: "", rules: objects ? [{ key: objects.key, relationTypes: [], direction: "outgoing", recursive: false }] : [] });
        this._commit(true);
        this._list.lastElementChild?.querySelector(".ks-hierarchypath-rule")?.focus({ preventScroll: false });
    }

    /**
     * Removes a level.
     * @param {number} index - Its position.
     */
    _removeLevel(index) {
        if (this._levels.length <= 1) {
            return;
        }
        this._levels.splice(index, 1);
        this._commit(true);
    }

    /**
     * Moves a level up or down.
     * @param {number} index - Its position.
     * @param {number} offset - -1 up, 1 down.
     */
    _move(index, offset) {
        const target = index + offset;
        if (target < 0 || target >= this._levels.length) {
            return;
        }
        const [level] = this._levels.splice(index, 1);
        this._levels.splice(target, 0, level);
        this._commit(true);
    }

    /**
     * Stores the levels in the hidden input and announces the change; redraws when the
     * structure changed.
     * @param {boolean} [redraw] - Whether the levels are drawn anew.
     */
    _commit(redraw = false) {
        if (redraw) {
            this._render();
        } else {
            this._renderSentence();
        }
        this._sync(true);
    }

    /**
     * Writes the hidden input.
     * @param {boolean} notify - Whether the form hears of the change.
     */
    _sync(notify) {
        const value = this._serialize();
        if (this._hidden.value === value) {
            return;
        }
        this._hidden.value = value;
        if (notify) {
            this._hidden.dispatchEvent(new Event("change", { bubbles: true }));
        }
    }

    /**
     * Serializes the levels.
     * @returns {string} The JSON document.
     */
    _serialize() {
        return JSON.stringify({
            levels: this._levels.map((level) => ({
                rules: level.rules.map((x) => {
                    const rule = this._rule(x.key);
                    return rule?.followsLinks
                        ? { key: x.key, relationTypes: x.relationTypes, direction: x.direction, recursive: x.recursive }
                        : { key: x.key, recursive: x.recursive };
                }),
                wql: level.wql && level.wql.trim() ? level.wql.trim() : null
            }))
        });
    }

    /**
     * Returns a rule of the catalog.
     * @param {string} key - The key.
     * @returns {object|undefined} The rule.
     */
    _rule(key) {
        return this._rules.find((x) => String(x.key).toLowerCase() === String(key).toLowerCase());
    }

    /**
     * Creates a small button with an icon and a text.
     * @param {string} icon - The icon name.
     * @param {string} text - The text.
     * @param {string} css - Further classes.
     * @param {Function} onClick - The handler.
     * @returns {HTMLButtonElement} The button.
     */
    _button(icon, text, css, onClick) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm " + css;
        button.appendChild(webexpress.webui.Icon.create(icon));
        const label = document.createElement("span");
        label.textContent = text;
        button.appendChild(label);
        button.addEventListener("click", onClick);
        return button;
    }

    /**
     * Translates a text of the editor.
     * @param {string} key - The key below the prefix.
     * @param {string} fallback - The text when no translation is known.
     * @returns {string} The text.
     */
    _t(key, fallback) {
        return this._i18n(kleenestar.core.HierarchyPathCtrl.PREFIX + key, fallback);
    }

    /**
     * Parses JSON, answering a fallback for what does not parse.
     * @param {string} text - The JSON.
     * @param {*} fallback - The fallback.
     * @returns {*} The value.
     */
    _parse(text, fallback) {
        if (!text) {
            return fallback;
        }
        try {
            const value = JSON.parse(text);
            return value ?? fallback;
        } catch (error) {
            console.warn("kleenestar.core.HierarchyPathCtrl:", error);
            return fallback;
        }
    }
};

webexpress.webui.Controller.registerClass("wx-kleenestar-hierarchypath", kleenestar.core.HierarchyPathCtrl);
