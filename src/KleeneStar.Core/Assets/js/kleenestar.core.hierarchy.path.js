var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The structure editor of the hierarchy path dialog: the folders of a path, each with its chain
 * of levels, in one list - the selected folder open in place below its head, the others closed.
 *
 * A path holds one or more folders. With one folder the table shows its tree directly; with
 * several, each folder is a row of its own named as the folder. The list shows every folder
 * with the number of its levels and a menu moving or deleting it (deleting asks once more, in
 * place), and a button adding one; a folder is renamed in place, through the framework's smart
 * edit. The open folder shows its filter and its levels. Each level is a card - its number, buttons moving and removing
 * it and its entries - and each entry is a row of its
 * own: the kind it is and the settings that kind takes (all depths for class structure,
 * inheritance and sub-objects; the relation, its direction and the chain for a link; the column
 * for a group). *Add…* adds an entry. Only combinations that show something are offered, the
 * checks the server applies (_analyze): a kind, relation or column that would not work or would
 * add nothing in a level is offered disabled with its reason, and an entry made pointless by a
 * change above is marked with it. A sentence reads the selected folder's path, so what the tree
 * will show is visible before it is saved.
 *
 * The host (WebControl/HierarchyPathInput) carries the rules of the catalog (data-rules), the
 * relation types a link entry may follow (data-relations), the columns a group entry may group by
 * (data-groups), the document to start from (data-value) and the limits (data-max-levels,
 * data-max-folders). The folders are submitted through one hidden input as JSON
 * ({ folders: [{ name, wql, levels: [{ rules: [{ key, relationTypes, direction, recursive, field }] }] }] });
 * A folder has one filter, narrowing the rows of all its levels; the filters levels once
 * carried are joined into it by and, as the server reads them (HierarchyPathFolder.Normalize).
 * a document written before folders existed (levels at the top) is read as one folder. The
 * inputs inside carry no name, so they post nothing themselves. Saving is the business of the
 * managing dialog (kleenestar.core.hierarchy.path.manage.js).
 */
kleenestar.core.HierarchyPathCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The prefix of the client translations.
     */
    static PREFIX = "kleenestar.core:hierarchypath.editor.";

    /**
     * The key of the group entry (HierarchyPathRule.GroupKey), which is no rule of the catalog.
     */
    static GROUP = "group";

    /**
     * The number of entries a level may hold (HierarchyPathSupport.MaxRules).
     */
    static MAX_ENTRIES = 8;

    /**
     * Constructor
     * @param {HTMLElement} element - The host element rendered by HierarchyPathInput.
     */
    constructor(element) {
        super(element);
        // a structure editor, not a value: its inputs are not tinted as changed fields
        element.setAttribute("data-wx-changed", "off");

        const id = element.getAttribute("id");
        const name = element.getAttribute("name") || "levels";

        this._rules = this._parse(element.dataset.rules, []);
        this._relations = this._parse(element.dataset.relations, []);
        this._groups = this._parse(element.dataset.groups, []);
        this._maxLevels = parseInt(element.dataset.maxLevels, 10) || 6;
        this._maxFolders = parseInt(element.dataset.maxFolders, 10) || 8;
        this._folders = [];
        this._selected = 0;
        // whether the selected folder is folded away; it stays the folder the sentence reads
        this._collapsed = false;
        // the folder whose deletion waits for its confirmation
        this._confirming = null;

        // the kinds an entry can be: the rules of the catalog, then the grouping
        this._kinds = this._rules.concat([{
            key: kleenestar.core.HierarchyPathCtrl.GROUP,
            label: this._t("group.label", "Group"),
            description: this._t("group.description", "Gathers the objects of the level below a row per value of a column."),
            // the framework names its icons on its own (IconLayerGroup draws "layers")
            icon: "layers",
            yieldsClasses: false,
            yieldsObjects: true,
            appliesBelowObjects: true,
            followsLinks: false,
            group: true
        }]);

        // the prototype of the WQL prompt each level filters with (HierarchyPathInput)
        // looked up by element rather than class, since a dialog taking the form in may drop classes
        this._wqlPrototype = element.querySelector("template")?.content?.firstElementChild || null;

        element.removeAttribute("id");
        element.removeAttribute("name");
        element.classList.add("ks-hierarchypath");

        this._hidden = document.createElement("input");
        this._hidden.type = "hidden";
        this._hidden.name = name;
        if (id) {
            this._hidden.id = id;
        }

        // the folders, one list: the selected folder opens in place with its name, filter and
        // levels
        const layout = document.createElement("section");
        layout.className = "ks-hierarchypath-folders";
        layout.setAttribute("aria-label", this._t("folders", "Folders"));

        const head = document.createElement("div");
        head.className = "ks-hierarchypath-folders-head";
        const caption = document.createElement("span");
        caption.textContent = this._t("folders", "Folders");
        this._addFolderButton = this._button("plus", this._t("folder.add", "Folder"), "btn-primary ks-hierarchypath-folder-add", () => this._addFolder());
        head.append(caption, this._addFolderButton);

        this._folderList = document.createElement("ul");
        this._folderList.className = "ks-hierarchypath-folder-list";
        this._folderList.setAttribute("role", "list");

        this._hint = document.createElement("p");
        this._hint.className = "ks-hierarchypath-folders-hint";

        layout.append(head, this._folderList, this._hint);

        // the content of the selected folder, placed inside its item of the list
        this._detail = document.createElement("div");
        this._detail.className = "ks-hierarchypath-folder-detail";

        this._sentence = document.createElement("p");
        this._sentence.className = "ks-hierarchypath-sentence";
        this._sentence.setAttribute("aria-live", "polite");

        element.replaceChildren(this._hidden, layout, this._sentence);

        // the inputs inside report their own changes; the form hears one change of this
        // control instead, announced by _commit
        element.addEventListener("change", (event) => {
            if (event.target !== this._hidden) {
                event.stopPropagation();
            }
        });
        element.addEventListener("input", (event) => event.stopPropagation());

        this._load(this._parse(element.dataset.value, {}));

        for (const attribute of ["data-value", "data-rules", "data-relations", "data-groups", "data-max-levels", "data-max-folders"]) {
            element.removeAttribute(attribute);
        }
    }

    /**
     * Gets the folders as they are submitted.
     * @returns {string} The JSON document.
     */
    get value() {
        return this._serialize();
    }

    /**
     * Sets the folders, as the JSON document or the parsed object.
     * @param {string|object} value - The document.
     */
    set value(value) {
        this._load(typeof value === "string" ? this._parse(value, {}) : (value || {}));
    }

    /**
     * Replaces the folders. A document written before folders existed - the levels at the top,
     * or their bare list - is one folder. A stored link entry following several relation types
     * becomes one entry per type, since an entry follows one relation.
     * @param {object|Array} document - The document.
     */
    _load(document) {
        let folders = Array.isArray(document?.folders) ? document.folders : null;

        if (!folders) {
            const levels = Array.isArray(document) ? document : (Array.isArray(document?.levels) ? document.levels : []);
            folders = [{ name: null, levels: levels }];
        }

        this._folders = folders.filter((x) => x).map((folder) => {
            const levels = Array.isArray(folder.levels) ? folder.levels : [];
            // one filter per folder: the folder's own and those its levels once carried
            const filters = [folder.wql, ...levels.map((x) => x?.wql)]
                .map((x) => (x || "").trim())
                .filter((x, index, all) => x && all.indexOf(x) === index);
            return {
                name: folder.name || "",
                wql: filters.length > 1 ? filters.map((x) => "(" + x + ")").join(" and ") : (filters[0] || ""),
                levels: levels.map((level) => this._loadLevel(level))
            };
        });

        if (this._folders.length === 0) {
            this._folders.push({ name: "", wql: "", levels: [] });
        }

        for (const folder of this._folders) {
            if (folder.levels.length === 0) {
                folder.levels.push(this._newLevel());
            }
        }

        this._selected = Math.min(this._selected, this._folders.length - 1);
        this._confirming = null;
        this._render();
        this._sync(false);
    }

    /**
     * Reads one stored level.
     * @param {object} level - The stored level.
     * @returns {object} The level.
     */
    _loadLevel(level) {
        return {
            rules: (Array.isArray(level?.rules) ? level.rules : [])
                .filter((rule) => rule && rule.key)
                .flatMap((rule) => {
                    const entry = this._entry(String(rule.key).toLowerCase());
                    entry.direction = rule.direction === "incoming" ? "incoming" : "outgoing";
                    entry.recursive = !!rule.recursive;
                    entry.field = rule.field ? String(rule.field).toLowerCase() : entry.field;
                    const types = Array.isArray(rule.relationTypes) ? rule.relationTypes.filter((x) => x) : [];
                    return types.length > 1
                        ? types.map((type) => Object.assign({}, entry, { relationTypes: [type] }))
                        : [Object.assign(entry, { relationTypes: types })];
                })
        };
    }

    /**
     * Creates a level nesting by parent, the most common step.
     * @returns {object} The level.
     */
    _newLevel() {
        const objects = this._rules.find((x) => x.yieldsObjects && !x.followsLinks);
        return { rules: objects ? [this._entry(objects.key)] : [] };
    }

    /**
     * Creates an entry of a kind with its default settings: a group groups by the first column
     * offered.
     * @param {string} key - The kind.
     * @returns {object} The entry.
     */
    _entry(key) {
        return {
            key: key,
            relationTypes: [],
            direction: "outgoing",
            recursive: false,
            field: key === kleenestar.core.HierarchyPathCtrl.GROUP ? (this._groups[0]?.id || null) : null
        };
    }

    /**
     * Returns the selected folder.
     * @returns {object} The folder.
     */
    get _folder() {
        return this._folders[this._selected];
    }

    /**
     * Draws the folders, the selected folder and the sentence.
     */
    _render() {
        this._renderFolders();
        this._renderDetail();
        this._renderSentence();
    }

    /**
     * Draws the master side: the folders, the button adding one and the hint on what folders do.
     */
    _renderFolders() {
        this._folderList.replaceChildren(...this._folders.map((folder, index) => this._renderFolder(folder, index)));

        // the selected folder holds its content below its head, unless it is folded away or
        // its deletion is asked
        const open = this._collapsed ? null : this._folderList.children[this._selected];
        if (open && !open.classList.contains("ks-hierarchypath-folder-confirm")) {
            open.appendChild(this._detail);
        }

        this._addFolderButton.disabled = this._folders.length >= this._maxFolders;
        this._hint.textContent = this._folders.length === 1
            ? this._t("folders.hint.one", "With one folder, the table shows its tree directly. Add a folder to show several trees side by side, each as a row of its own.")
            : this._t("folders.hint.many", "The table shows each folder as a row of its own, in this order.");
    }

    /**
     * Draws the head of one folder: its name and the number of its levels, which open it, and
     * its menu - or, while its deletion waits, the question confirming it. The open folder
     * receives its content below the head (_renderFolders).
     * @param {object} folder - The folder.
     * @param {number} index - Its position.
     * @returns {HTMLElement} The item.
     */
    _renderFolder(folder, index) {
        const item = document.createElement("li");
        item.className = "ks-hierarchypath-folder" + (index === this._selected ? " active" : "");

        if (this._confirming === folder) {
            item.classList.add("ks-hierarchypath-folder-confirm");
            const question = document.createElement("span");
            question.textContent = this._t("folder.delete.question", "Delete “{0}” with its levels?").replace("{0}", this._folderName(folder, index));
            const yes = this._button("trash", this._t("folder.delete", "Delete"), "btn-danger", () => this._removeFolder(index));
            const no = this._button(null, this._t("folder.delete.cancel", "Cancel"), "btn-outline-secondary", () => {
                this._confirming = null;
                this._renderFolders();
            });
            const actions = document.createElement("div");
            actions.className = "ks-hierarchypath-folder-confirm-actions";
            actions.append(yes, no);
            item.append(question, actions);
            return item;
        }

        const open = index === this._selected && !this._collapsed;
        const head = document.createElement("div");
        head.className = "ks-hierarchypath-folder-head";

        const select = document.createElement("button");
        select.type = "button";
        select.className = "ks-hierarchypath-folder-select";
        select.setAttribute("aria-expanded", open ? "true" : "false");
        const chevron = webexpress.webui.Icon.create(open ? "angle-down" : "angle-right");
        chevron.classList.add("ks-hierarchypath-folder-chevron");
        select.append(chevron, webexpress.webui.Icon.create(open ? "folder-open" : "folder"));
        select.setAttribute("aria-label", this._folderName(folder, index));
        select.addEventListener("click", () => this._selectFolder(index));

        // the name is edited where it stands: the framework's smart edit, a pen on hover and
        // a double click open the field; a click beside it opens the folder
        const text = document.createElement("div");
        text.className = "ks-hierarchypath-folder-text";
        text.addEventListener("click", (event) => {
            // the name of the open folder is for renaming (a double click), not for folding
            if (event.target.closest("form, .wx-smart-edit-icon, i") || (open && event.target.closest(".ks-hierarchypath-folder-name"))) {
                return;
            }
            this._selectFolder(index);
        });
        text.append(this._renderFolderName(folder, index));
        const count = document.createElement("small");
        count.className = "ks-hierarchypath-folder-count";
        count.textContent = folder.levels.length === 1
            ? this._t("folder.levels.one", "1 level")
            : this._t("folder.levels.many", "{0} levels").replace("{0}", String(folder.levels.length));
        text.append(count);

        head.append(select, text, this._renderFolderMenu(folder, index));
        item.appendChild(head);
        return item;
    }

    /**
     * Draws the name of a folder as the framework's smart edit (webexpress.webui.SmartEditCtrl):
     * the name, or its placeholder while it has none, and an inline field to rename it. A
     * saved name becomes the folder's; the field's own form neither reaches the form of the
     * dialog nor posts anything, since the dialog saves the whole path.
     * @param {object} folder - The folder.
     * @param {number} index - Its position.
     * @returns {HTMLElement} The smart edit host.
     */
    _renderFolderName(folder, index) {
        const host = document.createElement("div");
        host.className = "wx-webui-smart-edit ks-hierarchypath-folder-name" + (folder.name.trim() ? "" : " ks-hierarchypath-folder-unnamed");
        host.dataset.placeholder = this._folderName({ name: "" }, index);
        host.title = this._folders.length > 1
            ? this._t("folder.name.help.many", "The table shows the folder under this name.")
            : this._t("folder.name.help.one", "Shown in the table once the path has more than one folder.");

        const input = document.createElement("input");
        input.type = "text";
        input.className = "form-control form-control-sm";
        input.maxLength = 256;
        input.placeholder = this._folderName({ name: "" }, index);
        input.setAttribute("aria-label", this._t("folder.name", "Folder name"));
        input.value = folder.name;
        host.appendChild(input);

        // the smart edit builds its own form and announces its edit; both stay with it, so
        // neither the dialog's form nor its autosave takes them for its own
        host.addEventListener("submit", (event) => event.stopPropagation());
        const Event = webexpress.webui.Event;
        for (const type of [Event.START_INLINE_EDIT_EVENT, Event.BEFORE_SAVE_EVENT, Event.SAVE_INLINE_EDIT_EVENT,
            Event.TASK_START_EVENT, Event.TASK_FINISH_EVENT, Event.SAVED_EVENT, Event.DATA_ERROR_EVENT, Event.END_INLINE_EDIT_EVENT]) {
            if (type) {
                host.addEventListener(type, (event) => event.stopPropagation());
            }
        }
        host.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (event) => {
            event.stopPropagation();
            const name = String(event.detail?.value ?? "").trim();
            if (name !== folder.name.trim()) {
                folder.name = name;
                host.classList.toggle("ks-hierarchypath-folder-unnamed", !name);
                // no redraw: the click that ended the edit may aim at the list being drawn
                this._commit(false);
            }
        });

        // the smart edit saves through the submit of its form, but the dialog's form hears every
        // submit first (in its capture phase) and takes it for a save of the whole path, so the
        // edit would never end. The name is therefore taken over here: the edit is closed
        // unchanged and the typed name set as the smart edit's value, which redraws its view and
        // announces the change
        const save = () => {
            if (!host.querySelector("form")) {
                return;
            }
            const name = input.value;
            host.querySelector(".wx-smart-edit-cancel")?.closest("button")?.click();
            const ctrl = webexpress.webui.Controller.getInstanceByElement(host);
            if (ctrl) {
                ctrl.value = name;
            }
        };

        // the save button: its click would submit
        host.addEventListener("click", (event) => {
            if (event.target.closest(".form-buttons button[type='submit']")) {
                event.preventDefault();
                event.stopPropagation();
                save();
            }
        }, true);

        // Enter saves and Escape cancels, without the dialog hearing either: Escape would
        // close it, Enter submit its form
        input.addEventListener("keydown", (event) => {
            if (event.key === "Enter") {
                event.preventDefault();
                event.stopPropagation();
                save();
            } else if (event.key === "Escape") {
                event.preventDefault();
                event.stopPropagation();
                host.querySelector(".wx-smart-edit-cancel")?.closest("button")?.click();
            }
        });

        // a click beside the field saves, as leaving any field of this dialog does; the smart
        // edit would take it for a cancel. Heard before the smart edit hears it, the save
        // ends the edit and takes its own listener away
        const leave = (event) => {
            if (!host.contains(event.target)) {
                save();
            }
        };
        host.addEventListener(webexpress.webui.Event.START_INLINE_EDIT_EVENT, () => {
            document.addEventListener("mousedown", leave, true);
            document.addEventListener("touchstart", leave, true);
        });
        host.addEventListener(webexpress.webui.Event.END_INLINE_EDIT_EVENT, () => {
            document.removeEventListener("mousedown", leave, true);
            document.removeEventListener("touchstart", leave, true);
        });

        webexpress.webui.Controller.createInstances(host);
        return host;
    }

    /**
     * Draws the menu of a folder: moving it up or down and deleting it. The only folder of a
     * path cannot be deleted.
     * @param {object} folder - The folder.
     * @param {number} index - Its position.
     * @returns {HTMLElement} The menu with its button.
     */
    _renderFolderMenu(folder, index) {
        const wrap = document.createElement("div");
        wrap.className = "ks-hierarchypath-folder-menu dropdown";

        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = "btn btn-sm btn-link";
        toggle.title = this._t("folder.menu", "More actions");
        toggle.setAttribute("aria-label", toggle.title);
        // the framework draws the ellipsis as "more" (IconEllipsisHorizontal)
        toggle.appendChild(webexpress.webui.Icon.create("more"));

        const menu = document.createElement("div");
        menu.className = "dropdown-menu";
        menu.setAttribute("role", "menu");

        const option = (icon, text, enabled, action, css) => {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "dropdown-item" + (css ? " " + css : "");
            button.setAttribute("role", "menuitem");
            button.disabled = !enabled;
            button.appendChild(webexpress.webui.Icon.create(icon));
            button.appendChild(document.createTextNode(" " + text));
            button.addEventListener("click", action);
            menu.appendChild(button);
        };

        option("arrow-up", this._t("folder.up", "Move up"), index > 0, () => this._moveFolder(index, -1));
        option("arrow-down", this._t("folder.down", "Move down"), index < this._folders.length - 1, () => this._moveFolder(index, 1));
        const divider = document.createElement("div");
        divider.className = "dropdown-divider";
        menu.appendChild(divider);
        option("trash", this._t("folder.delete", "Delete"), this._folders.length > 1, () => {
            this._confirming = folder;
            this._renderFolders();
            this._folderList.querySelector(".ks-hierarchypath-folder-confirm .btn-outline-secondary")?.focus({ preventScroll: true });
        }, "text-danger");

        wrap.append(toggle, menu);
        this._bindMenu(toggle, menu);
        return wrap;
    }

    /**
     * Draws the detail side: the name of the selected folder and its levels.
     */
    _renderDetail() {
        const folder = this._folder;
        const nodes = [];


        // the one filter of the folder: the framework's WQL prompt, completing and checking the
        // attributes of objects
        const filter = document.createElement("div");
        filter.className = "ks-hierarchypath-filter";
        const filterCaption = document.createElement("span");
        filterCaption.textContent = this._t("filter", "Filter (WQL)");
        const filterHelp = document.createElement("small");
        filterHelp.className = "ks-hierarchypath-help";
        filterHelp.textContent = this._t("filter.help", "Shows only the objects that match, on every level of the folder; a row above a match stays for context.");
        filter.append(filterCaption, this._renderFilter(folder), filterHelp);
        nodes.push(filter);

        const list = document.createElement("ol");
        list.className = "ks-hierarchypath-levels";
        list.setAttribute("role", "list");
        list.setAttribute("aria-label", this._t("levels", "Levels"));
        const analysis = this._analyze(folder);
        folder.levels.forEach((level, index) => list.appendChild(this._renderLevel(folder, level, index, analysis[index])));
        nodes.push(list);

        const add = this._button("plus", this._t("level.add", "Add level"), "btn-outline-primary ks-hierarchypath-add", () => this._addLevel());
        add.disabled = folder.levels.length >= this._maxLevels;
        nodes.push(add);

        this._detail.replaceChildren(...nodes);
    }

    /**
     * Draws one level.
     * @param {object} folder - The folder.
     * @param {object} level - The level.
     * @param {number} index - Its position.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @returns {HTMLElement} The card.
     */
    _renderLevel(folder, level, index, info) {
        const item = document.createElement("li");
        item.className = "ks-hierarchypath-level";
        // every level steps in below the one above, as its rows will in the tree
        item.style.setProperty("--ks-hierarchypath-depth", String(index));

        const head = document.createElement("div");
        head.className = "ks-hierarchypath-level-head";

        const badge = document.createElement("span");
        badge.className = "ks-hierarchypath-level-number";
        badge.textContent = String(index + 1);
        badge.setAttribute("aria-hidden", "true");

        const title = document.createElement("span");
        title.className = "ks-hierarchypath-level-title";
        const strong = document.createElement("strong");
        strong.textContent = this._t("level.title", "Level {0}").replace("{0}", String(index + 1));
        const where = document.createElement("small");
        where.textContent = index === 0
            ? this._t("level.top", "the rows at the top")
            : this._t("level.below", "below every row of level {0}").replace("{0}", String(index));
        title.append(strong, where);

        const up = this._button("arrow-up", this._t("level.up", "Move up"), "btn-link ks-hierarchypath-icon", () => this._moveLevel(index, -1));
        up.disabled = index === 0;
        const down = this._button("arrow-down", this._t("level.down", "Move down"), "btn-link ks-hierarchypath-icon", () => this._moveLevel(index, 1));
        down.disabled = index === folder.levels.length - 1;
        const remove = this._button("trash", this._t("level.remove", "Remove level"), "btn-link text-danger ks-hierarchypath-icon", () => this._removeLevel(index));
        remove.disabled = folder.levels.length === 1;
        head.append(badge, title, up, down, remove);
        item.appendChild(head);

        const entries = document.createElement("ul");
        entries.className = "ks-hierarchypath-entries";
        entries.setAttribute("role", "list");
        entries.setAttribute("aria-label", this._t("rules", "Entries"));
        level.rules.forEach((entry, position) => entries.appendChild(this._renderEntry(level, entry, position, info)));
        item.appendChild(entries);

        const actions = document.createElement("div");
        actions.className = "ks-hierarchypath-level-actions";
        actions.appendChild(this._renderEntryMenu(level, info));
        if (level.rules.length === 1) {
            actions.appendChild(this._renderEntryMenu(level, info, true));
        }

        item.appendChild(actions);

        return item;
    }

    /**
     * Draws one entry of a level: its kind, the settings that kind takes and a button removing
     * it. The last entry of a level cannot be removed, since a level without one shows nothing.
     * @param {object} level - The level.
     * @param {object} entry - The entry.
     * @param {number} position - Its position in the level.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @returns {HTMLElement} The row.
     */
    _renderEntry(level, entry, position, info) {
        const kind = this._kind(entry.key);
        const row = document.createElement("li");
        row.className = "ks-hierarchypath-entry";

        const name = document.createElement("span");
        name.className = "ks-hierarchypath-entry-name";
        name.title = kind?.description || "";
        if (kind?.icon) {
            name.appendChild(webexpress.webui.Icon.create(kind.icon));
        }
        const label = document.createElement("span");
        label.textContent = kind?.label || entry.key;
        name.appendChild(label);
        row.appendChild(name);

        const issue = info.issues.get(entry);
        if (issue) {
            row.classList.add("ks-hierarchypath-entry-invalid");
            const warning = document.createElement("small");
            warning.className = "ks-hierarchypath-entry-warning";
            warning.textContent = issue;
            row.appendChild(warning);
        }

        const settings = document.createElement("div");
        settings.className = "ks-hierarchypath-entry-settings";
        if (kind?.group) {
            settings.appendChild(this._renderGroup(level, entry, info));
        } else if (kind?.followsLinks) {
            settings.append(this._renderLink(level, entry), this._switch(this._t("link.recursive", "Follow the chain"), entry));
        } else if (kind) {
            settings.appendChild(this._switch(this._t("depth.recursive", "All depths"), entry));
        }
        row.appendChild(settings);

        const remove = this._button("xmark", this._t("entry.remove", "Remove"), "btn-link text-danger ks-hierarchypath-icon ks-hierarchypath-entry-remove", () => {
            level.rules.splice(position, 1);
            this._commit(true);
        });
        remove.disabled = level.rules.length === 1;
        row.appendChild(remove);

        return row;
    }

    /**
     * Draws the menu that adds an entry or replaces the sole entry of a level.
     * Unavailable kinds are disabled and show the reason in place of their description.
     * @param {object} level - The level.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @param {boolean} replace - Whether the chosen kind replaces the sole entry.
     * @returns {HTMLElement} The button with its menu.
     */
    _renderEntryMenu(level, info, replace = false) {
        const wrap = document.createElement("div");
        wrap.className = "ks-hierarchypath-entry-add dropdown";

        const toggle = replace
            ? this._button("pen", this._t("entry.replace", "Replace…"), "btn-link")
            : this._button("plus", this._t("entry.add", "Add…"), "btn-link");
        toggle.disabled = !replace && level.rules.length >= kleenestar.core.HierarchyPathCtrl.MAX_ENTRIES;
        const destination = replace ? { rules: [] } : level;

        const menu = document.createElement("div");
        menu.className = "dropdown-menu";
        menu.setAttribute("role", "menu");

        for (const kind of this._kinds) {
            if (replace && kind.key === level.rules[0].key) {
                continue;
            }
            const option = document.createElement("button");
            option.type = "button";
            option.className = "dropdown-item ks-hierarchypath-kind";
            option.setAttribute("role", "menuitem");
            const reason = this._refusal(destination, kind, info);
            option.disabled = !!reason;
            if (kind.icon) {
                option.appendChild(webexpress.webui.Icon.create(kind.icon));
            }
            const text = document.createElement("span");
            const title = document.createElement("strong");
            title.textContent = kind.label;
            const description = document.createElement("small");
            description.textContent = reason || kind.description || "";
            text.append(title, description);
            option.appendChild(text);
            option.addEventListener("click", () => {
                const entry = this._entry(kind.key);
                // a new entry starts with what this level does not hold yet
                if (kind.group) {
                    const taken = this._takenFields(destination, null, info, true);
                    entry.field = this._groups.find((x) => !taken.has(x.id))?.id || null;
                } else if (kind.followsLinks) {
                    const free = this._linkChoices().find((x) => !this._takenLinks(destination, null).has(x.value.toLowerCase()));
                    if (free) {
                        const [key, direction] = free.value.split("|");
                        entry.relationTypes = key ? [key] : [];
                        entry.direction = direction;
                    }
                }
                if (replace) {
                    level.rules[0] = entry;
                } else {
                    level.rules.push(entry);
                }
                this._commit(true);
            });
            menu.appendChild(option);
        }

        wrap.append(toggle, menu);
        this._bindMenu(toggle, menu);
        return wrap;
    }

    /**
     * Tells why a kind cannot be added to a level, the same reasons the server refuses a path
     * for (HierarchyPathSupport.Validate).
     * @param {object} level - The level.
     * @param {object} kind - The kind.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @returns {string|null} The reason, or null when it can be added.
     */
    _refusal(level, kind, info) {
        const rules = level.rules.filter((x) => !this._isGroup(x));

        if (kind.group && this._groups.length === 0) {
            return this._t("group.nocolumn", "The table offers no column to group by.");
        }

        // an entry placing no objects - a group, the class structure, the inheritance - stands
        // alone in its level; only links and sub-objects share one
        if (level.rules.some((x) => this._standsAlone(x))) {
            return this._t("level.alone", "This level holds an entry that stands alone; add a level.");
        }
        if (level.rules.length > 0 && this._standsAlone(kind)) {
            return this._t("rule.alone", "Stands alone in a level; add a level for it.");
        }

        if (kind.group) {
            const taken = this._takenFields(level, null, info, true);
            if (this._groups.every((x) => taken.has(x.id))) {
                return this._t("group.nofree", "Every column is already used for grouping here.");
            }
            return null;
        }

        if (info.objectsOnly && !kind.appliesBelowObjects) {
            return this._t("rule.blocked", "Finds nothing below the objects of the level above.");
        }
        if (kind.followsLinks) {
            return this._linkChoices().every((x) => this._takenLinks(level, null).has(x.value.toLowerCase()))
                ? this._t("rule.inlevel", "Already in this level.")
                : null;
        }
        if (rules.some((x) => String(x.key).toLowerCase() === String(kind.key).toLowerCase())) {
            return this._t("rule.inlevel", "Already in this level.");
        }
        if (info.exhausted.has(this._signature(this._entry(kind.key)))) {
            return this._t("rule.exhausted", "Finds nothing: a level above already shows all depths of it.");
        }
        return null;
    }

    /**
     * Returns whether an entry, or a kind of entry, stands alone in its level, as
     * HierarchyPathSupport.StandsAlone decides: a group, or a rule placing no objects.
     * @param {object} entry - The entry or the kind.
     * @returns {boolean} True if no other entry may share its level.
     */
    _standsAlone(entry) {
        if (entry.group || this._isGroup(entry)) {
            return true;
        }
        const kind = entry.yieldsObjects === undefined ? this._kind(entry.key) : entry;
        return !!kind && !kind.yieldsObjects;
    }

    /**
     * Returns what a link entry can follow: any link in either direction, then every relation
     * read both ways.
     * @returns {Array<{value: string, text: string}>} The choices, valued key|direction.
     */
    _linkChoices() {
        const choices = [
            { value: "|outgoing", text: this._t("link.any", "Any link") },
            { value: "|incoming", text: this._t("link.anyincoming", "Any link pointing at it") }
        ];
        for (const relation of this._relations) {
            choices.push({ value: relation.key + "|outgoing", text: relation.label });
            choices.push({ value: relation.key + "|incoming", text: relation.inverse || this._t("link.incomingof", "{0} (pointing at it)").replace("{0}", relation.label) });
        }
        return choices;
    }

    /**
     * Returns the choices the other link entries of a level follow.
     * @param {object} level - The level.
     * @param {object|null} except - The entry left out, or null.
     * @returns {Set<string>} The choices, valued key|direction in lower case.
     */
    _takenLinks(level, except) {
        return new Set(level.rules
            .filter((x) => x !== except && this._kind(x.key)?.followsLinks)
            .map((x) => ((x.relationTypes[0] || "") + "|" + x.direction).toLowerCase()));
    }

    /**
     * Draws the choice of a link entry: the relation it follows, read in either direction -
     * the links an object holds or those pointing at it - or any link. A choice another link
     * entry of the level follows is offered disabled.
     * @param {object} level - The level.
     * @param {object} entry - The entry.
     * @returns {HTMLElement} The choice.
     */
    _renderLink(level, entry) {
        const select = document.createElement("select");
        select.className = "form-select form-select-sm";
        select.setAttribute("aria-label", this._t("link.relation", "Relation"));
        const taken = this._takenLinks(level, entry);

        const add = (value, text) => {
            const option = document.createElement("option");
            option.value = value;
            option.textContent = text;
            option.disabled = taken.has(value.toLowerCase());
            select.appendChild(option);
        };

        for (const choice of this._linkChoices()) {
            add(choice.value, choice.text);
        }

        const type = entry.relationTypes[0] || "";
        const current = type + "|" + entry.direction;
        if (type && !Array.from(select.options).some((x) => x.value.toLowerCase() === current.toLowerCase())) {
            // a relation type removed meanwhile stays visible until it is replaced
            add(current, type);
        }
        const selected = Array.from(select.options).find((x) => x.value.toLowerCase() === current.toLowerCase());
        if (selected) {
            selected.disabled = false;
            select.value = selected.value;
        }

        select.addEventListener("change", () => {
            const [key, direction] = select.value.split("|");
            entry.relationTypes = key ? [key] : [];
            entry.direction = direction === "incoming" ? "incoming" : "outgoing";
            this._commit(true);
        });

        return select;
    }

    /**
     * Returns the columns a group entry of a level may not take: those the other groups of the
     * level take and, in a level of groups alone below objects, those the objects already
     * stand grouped by.
     * @param {object} level - The level.
     * @param {object|null} except - The entry left out, or null.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @param {boolean} adding - Whether a group is about to be added.
     * @returns {Set<string>} The column ids.
     */
    _takenFields(level, except, info, adding) {
        const taken = new Set(level.rules
            .filter((x) => x !== except && this._isGroup(x) && x.field)
            .map((x) => x.field));
        const groupsOnly = level.rules.every((x) => this._isGroup(x)) && (adding || level.rules.length > 0);
        if (groupsOnly && info.objectsOnly) {
            info.enclosing.forEach((x) => taken.add(x));
        }
        return taken;
    }

    /**
     * Draws the choice of a group entry: the column of the table it groups by. A column the
     * entry cannot take here is offered disabled.
     * @param {object} level - The level.
     * @param {object} entry - The entry.
     * @param {object} info - What the levels above leave to this level (_analyze).
     * @returns {HTMLElement} The choice.
     */
    _renderGroup(level, entry, info) {
        const wrap = document.createElement("label");
        wrap.className = "ks-hierarchypath-inline";
        const caption = document.createElement("span");
        caption.textContent = this._t("group.field", "Group by");

        const select = document.createElement("select");
        select.className = "form-select form-select-sm";
        const taken = this._takenFields(level, entry, info, false);

        if (!entry.field) {
            const option = document.createElement("option");
            option.value = "";
            option.textContent = this._t("group.nofield", "Choose a column.");
            option.disabled = true;
            select.appendChild(option);
        }

        for (const column of this._groups) {
            const option = document.createElement("option");
            option.value = column.id;
            option.textContent = column.label;
            option.disabled = taken.has(column.id) && column.id !== entry.field;
            select.appendChild(option);
        }

        if (entry.field && !this._groups.some((x) => x.id === entry.field)) {
            // a column the table no longer offers stays visible until it is replaced
            const option = document.createElement("option");
            option.value = entry.field;
            option.textContent = entry.field;
            select.appendChild(option);
        }

        select.value = entry.field || "";
        select.addEventListener("change", () => {
            entry.field = select.value || null;
            this._commit(true);
        });

        wrap.append(caption, select);
        return wrap;
    }

    /**
     * Draws the filter of a folder: the framework's WQL prompt copied from the prototype the
     * server rendered, else a plain text input.
     * @param {object} folder - The folder.
     * @returns {HTMLElement} The filter input.
     */
    _renderFilter(folder) {
        const controller = webexpress.webui.Controller;
        const host = this._wqlPrototype ? this._wqlPrototype.cloneNode(true) : null;

        if (host) {
            host.removeAttribute("id");
            // adopted at once rather than by the observer, so the text can be set right away
            controller.createInstances(host);
            const prompt = controller.getInstanceByElement(host);

            if (prompt) {
                prompt.value = folder.wql || "";
                // the prompt speaks for this editor: its value becomes the level's filter, and
                // neither its value nor a sent query travels further as a change of its own
                host.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (event) => {
                    event.stopPropagation();
                    folder.wql = prompt.value;
                    this._commit();
                });
                host.addEventListener(webexpress.webui.Event.CHANGE_FILTER_EVENT, (event) => event.stopPropagation());
                return host;
            }
        }

        // the prompt is the filter; a plain field stands in only when it cannot be built
        console.warn("kleenestar.core.HierarchyPathCtrl: the WQL prompt is not available; the filter is a plain field.");

        const input = document.createElement("input");
        input.type = "text";
        input.className = "form-control form-control-sm";
        input.placeholder = this._t("filter.placeholder", "e.g. State = \"Open\"");
        input.value = folder.wql || "";
        input.spellcheck = false;
        input.addEventListener("input", () => {
            folder.wql = input.value;
            this._commit();
        });
        return input;
    }

    /**
     * Draws the recursive switch of an entry.
     * @param {string} text - The label.
     * @param {object} entry - The entry.
     * @returns {HTMLElement} The switch.
     */
    _switch(text, entry) {
        const wrap = document.createElement("label");
        wrap.className = "form-check form-switch";
        const toggle = document.createElement("input");
        toggle.type = "checkbox";
        toggle.className = "form-check-input";
        toggle.setAttribute("role", "switch");
        toggle.checked = !!entry.recursive;
        toggle.addEventListener("change", () => {
            entry.recursive = toggle.checked;
            // all depths decides what the levels below can still find
            this._commit(true);
        });
        const label = document.createElement("span");
        label.className = "form-check-label";
        label.textContent = text;
        wrap.append(toggle, label);
        return wrap;
    }

    /**
     * Writes the sentence reading the path of the selected folder, named when the path has
     * several.
     */
    _renderSentence() {
        const folder = this._folder;
        const parts = folder.levels.map((level, index) => {
            const names = level.rules
                .filter((x) => x.key !== kleenestar.core.HierarchyPathCtrl.GROUP)
                .map((x) => this._describe(x));
            const groups = level.rules
                .filter((x) => x.key === kleenestar.core.HierarchyPathCtrl.GROUP)
                .map((x) => this._groups.find((c) => c.id === x.field)?.label || x.field || "?");

            let text = names.length
                ? names.join(" + ")
                : groups.length ? this._t("sentence.objects", "the objects") : this._t("sentence.norule", "no entry yet");
            if (groups.length) {
                text += " " + this._t("sentence.groupedby", "grouped by {0}").replace("{0}", groups.join(" › "));
            }
            return (index + 1) + ". " + text;
        });

        const prefix = this._folders.length > 1 ? this._folderName(folder, this._selected) + ": " : "";
        const filter = folder.wql && folder.wql.trim() ? "  (" + this._t("sentence.where", "where {0}").replace("{0}", folder.wql.trim()) + ")" : "";
        this._sentence.textContent = prefix + parts.join("  →  ") + filter;
    }

    /**
     * Describes a relationship entry for the sentence.
     * @param {object} entry - The entry.
     * @returns {string} The text.
     */
    _describe(entry) {
        const kind = this._kind(entry.key);
        if (!kind) {
            return entry.key;
        }
        if (!kind.followsLinks) {
            return kind.label + (entry.recursive ? " (" + this._t("sentence.alldepths", "all depths") + ")" : "");
        }
        const type = entry.relationTypes[0];
        const relation = type ? this._relations.find((r) => String(r.key).toLowerCase() === type.toLowerCase()) : null;
        const incoming = entry.direction === "incoming";
        const what = relation
            ? (incoming ? relation.inverse || this._t("link.incomingof", "{0} (pointing at it)").replace("{0}", relation.label) : relation.label)
            : type || (incoming ? this._t("link.anyincoming", "Any link pointing at it") : this._t("sentence.anylink", "any link"));
        return kind.label + " (" + what + (entry.recursive ? ", " + this._t("sentence.chain", "as a chain") : "") + ")";
    }

    /**
     * Returns the name a folder is shown by: its own, else a numbered placeholder.
     * @param {object} folder - The folder.
     * @param {number} index - Its position.
     * @returns {string} The name.
     */
    _folderName(folder, index) {
        return folder.name && folder.name.trim()
            ? folder.name.trim()
            : this._t("folder.placeholder", "Folder {0}").replace("{0}", String(index + 1));
    }

    /**
     * Reads a folder from the top as the tree will be built and returns, per level, what the
     * levels above leave to it and what is wrong with its entries - the checks of
     * HierarchyPathSupport.Validate, so the editor offers only what the server keeps:
     * a rule between classes below objects; the same entry twice in a level; an entry a level
     * above already unfolded to all depths (until a level places other rows); a group in a
     * level of classes; a level of groups alone grouping by a column its objects already stand
     * grouped by.
     * @param {object} folder - The folder.
     * @returns {Array<{objectsOnly: boolean, enclosing: Set<string>, exhausted: Set<string>, issues: Map<object, string>}>} Per level.
     */
    _analyze(folder) {
        const result = [];
        let aboveYieldsClasses = true;
        let enclosing = new Set();
        let exhausted = new Set();

        folder.levels.forEach((level, index) => {
            const info = {
                objectsOnly: index > 0 && !aboveYieldsClasses,
                enclosing: new Set(enclosing),
                exhausted: new Set(exhausted),
                issues: new Map()
            };
            result.push(info);

            if (level.rules.length === 0) {
                return;
            }

            const seen = new Set();
            const unfolded = new Set();
            const fields = [];
            let yieldsClasses = false;
            let yieldsObjects = false;
            const issue = (entry, text) => {
                if (!info.issues.has(entry)) {
                    info.issues.set(entry, text);
                }
            };

            for (const entry of level.rules) {
                const kind = this._kind(entry.key);
                if (!kind) {
                    issue(entry, this._t("rule.unknown", "This entry is not available."));
                    continue;
                }
                const signature = this._signature(entry);
                if (seen.has(signature)) {
                    issue(entry, this._t("rule.duplicate", "Appears twice in this level."));
                }
                seen.add(signature);

                if (kind.group) {
                    if (entry.field) {
                        fields.push(entry.field);
                    } else {
                        issue(entry, this._t("group.nofield", "Choose a column."));
                    }
                    continue;
                }
                if (info.objectsOnly && !kind.appliesBelowObjects) {
                    issue(entry, this._t("rule.blocked", "Finds nothing below the objects of the level above."));
                }
                if (exhausted.has(signature)) {
                    issue(entry, this._t("rule.exhausted", "Finds nothing: a level above already shows all depths of it."));
                }
                if (entry.recursive) {
                    unfolded.add(signature);
                }
                yieldsClasses = yieldsClasses || !!kind.yieldsClasses;
                yieldsObjects = yieldsObjects || !!kind.yieldsObjects;
            }

            const groups = level.rules.filter((x) => this._isGroup(x));
            const groupsOnly = groups.length > 0 && groups.length === level.rules.length;

            // an entry placing no objects stands alone in its level
            if (level.rules.length > 1) {
                level.rules.filter((x) => this._standsAlone(x))
                    .forEach((x) => issue(x, this._t("rule.alone", "Stands alone in a level; add a level for it.")));
            }

            if (groupsOnly) {
                if (info.objectsOnly) {
                    groups.filter((x) => x.field && enclosing.has(x.field))
                        .forEach((x) => issue(x, this._t("group.regroup", "The objects are already grouped by this column above.")));
                }
                if (aboveYieldsClasses) {
                    enclosing = new Set();
                }
                fields.forEach((x) => enclosing.add(x));
                yieldsClasses = false;
            } else {
                enclosing = new Set(fields);
                exhausted = unfolded;
            }

            aboveYieldsClasses = yieldsClasses;
        });

        return result;
    }

    /**
     * Returns what tells two entries apart, as HierarchyPathSupport.Signature does: the rule,
     * for a link also the relation and direction, for a group the column.
     * @param {object} entry - The entry.
     * @returns {string} The signature.
     */
    _signature(entry) {
        if (this._isGroup(entry)) {
            return "group|" + (entry.field || "");
        }
        const key = String(entry.key).toLowerCase();
        if (this._kind(entry.key)?.followsLinks) {
            const types = (entry.relationTypes || []).map((x) => String(x).toLowerCase()).sort().join(",");
            return key + "|" + types + "|" + (entry.direction === "incoming" ? "incoming" : "outgoing");
        }
        return key + "||outgoing";
    }

    /**
     * Tells whether an entry is a group.
     * @param {object} entry - The entry.
     * @returns {boolean} True for a group.
     */
    _isGroup(entry) {
        return String(entry.key).toLowerCase() === kleenestar.core.HierarchyPathCtrl.GROUP;
    }

    /**
     * Opens a folder, or folds the open one away and opens it again.
     * @param {number} index - Its position.
     */
    _selectFolder(index) {
        // the selected folder folds away and opens again
        if (index === this._selected) {
            this._collapsed = !this._collapsed;
            this._confirming = null;
            this._renderFolders();
            return;
        }
        this._selected = index;
        this._collapsed = false;
        this._confirming = null;
        this._render();
    }

    /**
     * Adds a folder at the end, nesting by parent, and selects it with its name ready to be
     * typed. A folder that had no name gets its placeholder, since the table now names it.
     */
    _addFolder() {
        if (this._folders.length >= this._maxFolders) {
            return;
        }
        this._folders.forEach((folder, index) => {
            if (!folder.name.trim()) {
                folder.name = this._folderName(folder, index);
            }
        });
        this._folders.push({ name: this._folderName({ name: "" }, this._folders.length), wql: "", levels: [this._newLevel()] });
        this._selected = this._folders.length - 1;
        this._collapsed = false;
        this._confirming = null;
        this._commit(true);

        // the new folder's name opens for typing at once
        const name = this._folderList.children[this._selected]?.querySelector(".ks-hierarchypath-folder-name");
        name?.dispatchEvent(new MouseEvent("dblclick", { bubbles: true }));
        const input = name?.querySelector("input");
        input?.focus({ preventScroll: false });
        input?.select();
    }

    /**
     * Removes a folder; the only one stays.
     * @param {number} index - Its position.
     */
    _removeFolder(index) {
        if (this._folders.length <= 1) {
            return;
        }
        this._folders.splice(index, 1);
        this._confirming = null;
        this._selected = Math.max(0, Math.min(this._selected > index ? this._selected - 1 : this._selected, this._folders.length - 1));
        this._commit(true);
    }

    /**
     * Moves a folder up or down, keeping it selected when it was.
     * @param {number} index - Its position.
     * @param {number} offset - -1 up, 1 down.
     */
    _moveFolder(index, offset) {
        const target = index + offset;
        if (target < 0 || target >= this._folders.length) {
            return;
        }
        const selected = this._folder;
        const [folder] = this._folders.splice(index, 1);
        this._folders.splice(target, 0, folder);
        this._selected = this._folders.indexOf(selected);
        this._commit(true);
    }

    /**
     * Adds a level at the end of the selected folder.
     */
    _addLevel() {
        const levels = this._folder.levels;
        if (levels.length >= this._maxLevels) {
            return;
        }
        levels.push(this._newLevel());
        this._commit(true);
        this._detail.querySelector(".ks-hierarchypath-level:last-child .ks-hierarchypath-entry-add button")?.focus({ preventScroll: false });
    }

    /**
     * Removes a level of the selected folder; the only one stays.
     * @param {number} index - Its position.
     */
    _removeLevel(index) {
        const levels = this._folder.levels;
        if (levels.length <= 1) {
            return;
        }
        levels.splice(index, 1);
        this._commit(true);
    }

    /**
     * Moves a level of the selected folder up or down.
     * @param {number} index - Its position.
     * @param {number} offset - -1 up, 1 down.
     */
    _moveLevel(index, offset) {
        const levels = this._folder.levels;
        const target = index + offset;
        if (target < 0 || target >= levels.length) {
            return;
        }
        const [level] = levels.splice(index, 1);
        levels.splice(target, 0, level);
        this._commit(true);
    }

    /**
     * Stores the document in the hidden input and announces the change; redraws when the
     * structure changed.
     * @param {boolean} [redraw] - Whether everything is drawn anew.
     */
    _commit(redraw = false) {
        if (redraw) {
            this._render();
        } else {
            this._renderSentence();
            // the number of levels and the hint follow without disturbing the field being typed in
            this._renderFoldersLight();
        }
        this._sync(true);
    }

    /**
     * Brings the texts of the master side up to date without redrawing it.
     */
    _renderFoldersLight() {
        this._folders.forEach((folder, index) => {
            const count = this._folderList.children[index]?.querySelector(".ks-hierarchypath-folder-count");
            if (count) {
                count.textContent = folder.levels.length === 1
                    ? this._t("folder.levels.one", "1 level")
                    : this._t("folder.levels.many", "{0} levels").replace("{0}", String(folder.levels.length));
            }
        });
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
     * Serializes the folders; every entry carries the settings of its kind only, and a folder
     * the path holds alone is written without a name unless one was given.
     * @returns {string} The JSON document.
     */
    _serialize() {
        return JSON.stringify({
            folders: this._folders.map((folder) => ({
                name: folder.name && folder.name.trim() ? folder.name.trim() : null,
                wql: folder.wql && folder.wql.trim() ? folder.wql.trim() : null,
                levels: folder.levels.map((level) => ({
                    rules: level.rules.map((x) => {
                        const kind = this._kind(x.key);
                        if (kind?.group) {
                            return { key: x.key, field: x.field };
                        }
                        return kind?.followsLinks
                            ? { key: x.key, relationTypes: x.relationTypes, direction: x.direction, recursive: x.recursive }
                            : { key: x.key, recursive: x.recursive };
                    })
                }))
            }))
        });
    }

    /**
     * Returns a kind of entry: a rule of the catalog or the grouping.
     * @param {string} key - The key.
     * @returns {object|undefined} The kind.
     */
    _kind(key) {
        return this._kinds.find((x) => String(x.key).toLowerCase() === String(key).toLowerCase());
    }

    /**
     * Ties a menu to its button through the framework's native menus.
     * @param {HTMLButtonElement} toggle - The button.
     * @param {HTMLElement} menu - The menu.
     */
    _bindMenu(toggle, menu) {
        if (webexpress.webui.NativeMenu) {
            webexpress.webui.NativeMenu.bind(toggle, menu);
        } else {
            toggle.addEventListener("click", () => menu.classList.toggle("show"));
        }
    }

    /**
     * Creates a small button with an icon and a text.
     * @param {string|null} icon - The icon name, or null for none.
     * @param {string} text - The text.
     * @param {string} css - Further classes.
     * @param {Function} [onClick] - The handler.
     * @returns {HTMLButtonElement} The button.
     */
    _button(icon, text, css, onClick) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm " + css;
        if (icon) {
            button.appendChild(webexpress.webui.Icon.create(icon));
        }
        const label = document.createElement("span");
        label.textContent = text;
        button.appendChild(label);
        if (button.classList.contains("ks-hierarchypath-icon")) {
            button.title = text;
        }
        if (onClick) {
            button.addEventListener("click", onClick);
        }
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
