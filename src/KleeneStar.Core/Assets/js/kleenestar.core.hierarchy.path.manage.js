var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * The dialog managing the hierarchy paths of a view: the caller's paths on the master side of a
 * master-detail composite, the selected path - or a new one - with its tabs on the detail side.
 *
 * The host (WebFragment/HierarchyPath/HierarchyPathManageFragment) wraps the composite and
 * carries the address creating a path under a placeholder name (data-create-uri), the address
 * of the edit form with the placeholder {id} (data-edit-uri) and the path to open first
 * (data-select: an option id, or "new" to create one).
 *
 * The controller ties the halves together:
 * - a button above the list creates a path at once - a placeholder name, nested by parent -
 *   which appears in the list and opens on the detail side;
 * - every change on the detail side is saved at once, whichever tab it was made on: a change
 *   of a text field once the field is left, a choice the moment it is made. Only a real change
 *   is saved - the form announces its load as a change too, and a form just opened differs in
 *   nothing - and it is saved by the form it was made in, even when another path was opened
 *   meanwhile (leaving a text field by clicking another path is such a change). The form's own
 *   submit button and its success banner are hidden; a status in the dialog's footer, beside
 *   Close, tells what became of the change;
 * - the sentence reading the whole path is lifted out of the levels tab above the tab bar, so it
 *   stays in sight on every tab;
 * - once a path was created or saved, the list reloads and every quickbar of the page offers
 *   the path and switches to it;
 * - moving up and down is offered by the menu of each entry (HierarchyPathMoveAction); the
 *   list and the quickbars reload once the move was answered;
 * - removing is offered by the menu of each entry, which asks in the page's form dialog; once
 *   that confirmation removed a path, the list reloads, the detail side is cleared when it showed
 *   the path, and the quickbars drop it.
 *
 * The composite, the list and the form are adopted by their own controllers, which may start
 * after this one, so they are looked up when they are needed.
 */
kleenestar.core.HierarchyPathManageCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The class marking the confirmation removing a path (HierarchyPathDeleteFormFragment.FormClass).
     */
    static DELETE_FORM = "ks-hierarchypath-delete";

    /**
     * The event announcing on the document that a path was moved (HierarchyPathMoveAction).
     */
    static MOVED_EVENT = "kleenestar.hierarchypath.moved";

    /**
     * The id of the list of paths (HierarchyPathManageFragment.ListId).
     */
    static LIST_ID = "ks-hierarchypath-list";

    /**
     * The id of the composite (HierarchyPathManageFragment.MasterDetailId).
     */
    static MASTER_DETAIL_ID = "ks-hierarchypath-md";

    /**
     * The id of the frame the forms are loaded into (HierarchyPathManageFragment.FrameId).
     */
    static FRAME_ID = "ks-hierarchypath-frame";

    /**
     * How long changes are gathered before they are saved, in milliseconds.
     */
    static DELAY = 400;

    /**
     * Constructor
     * @param {HTMLElement} element - The host element.
     */
    constructor(element) {
        super(element);

        this._createUri = element.dataset.createUri || null;
        this._editUri = element.dataset.editUri || null;
        this._initial = element.dataset.select || null;
        this._saving = false;
        // the form controller whose change waits to be saved, and one changed during a save
        this._target = null;
        this._pending = null;
        this._timer = null;

        element.removeAttribute("data-create-uri");
        element.removeAttribute("data-edit-uri");
        element.removeAttribute("data-select");

        this._createToolbar();
        this._createStatus();

        // a path moved through the menu of the list: the list and the quickbars show the order
        this._onMoved = () => {
            this._list()?.load();
            this._reloadQuickbars(null);
        };
        document.addEventListener(kleenestar.core.HierarchyPathManageCtrl.MOVED_EVENT, this._onMoved);

        // the detail side is replaced whenever another path is opened; each new form is
        // arranged once it arrived and once its controllers adopted it
        this._observer = new MutationObserver(() => this._arrange());
        this._observer.observe(element, { childList: true, subtree: true });
        this._arrange();

        // a text field reports its change when it is left, the levels editor and the share
        // choice the moment they change; the form reports its own load as a change, which is
        // none. The controller is taken now: the field may be left by opening another path
        this._onChange = (event) => {
            if (event?.detail?.source === "load") {
                return;
            }
            const form = this._form();
            if (form?.contains(event.target)) {
                this._schedule(this._formCtrl());
            }
        };
        element.addEventListener("change", this._onChange);
        element.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, this._onChange);

        // a path opened before the list held it is marked once the list's items arrived
        this._wanted = null;
        this._wantedTimer = null;
        this._onListArrived = (event) => this._listArrived(event);
        element.addEventListener(webexpress.webui.Event.DATA_ARRIVED_EVENT, this._onListArrived);

        // a path the user chooses in the list outranks one the dialog still waits for
        element.addEventListener("click", (event) => {
            const list = this._list();
            if (list && list._element.contains(event.target)) {
                this._wanted = null;
            }
        });

        // the confirmation removing a path opens in the page's form dialog, outside the host,
        // so it is heard at the document
        this._onRemoved = (event) => {
            // a dialog opened again copies a fresh host; the former one is gone
            if (!this._element.isConnected) {
                return;
            }
            if (this._isRemoval(event)) {
                this._removed(event?.detail?.data);
            }
        };
        document.addEventListener(webexpress.webui.Event.SAVED_EVENT, this._onRemoved);

        this._openInitial(0);
    }

    /**
     * Removes what lives outside the host.
     */
    destroy() {
        clearTimeout(this._timer);
        clearTimeout(this._wantedTimer);
        this._observer?.disconnect();
        this._status?.remove();
        document.removeEventListener(webexpress.webui.Event.SAVED_EVENT, this._onRemoved);
        document.removeEventListener(kleenestar.core.HierarchyPathManageCtrl.MOVED_EVENT, this._onMoved);
        super.destroy?.();
    }

    /**
     * Puts the button creating a path above the composite.
     */
    _createToolbar() {
        const toolbar = document.createElement("div");
        toolbar.className = "ks-hierarchypath-manage-toolbar";

        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-sm btn-primary";
        button.appendChild(webexpress.webui.Icon.create("plus"));
        const label = document.createElement("span");
        label.textContent = this._i18n("kleenestar.core:hierarchypath.manage.new", "New hierarchy path");
        button.appendChild(label);
        button.addEventListener("click", () => this._openNew());

        toolbar.appendChild(button);
        this._element.prepend(toolbar);
    }

    /**
     * Creates the save status: in the footer of the enclosing dialog, ahead of its Close button,
     * or - outside a dialog - in the toolbar above the composite.
     */
    _createStatus() {
        const status = document.createElement("span");
        status.className = "ks-hierarchypath-status me-auto";
        status.setAttribute("role", "status");
        status.setAttribute("aria-live", "polite");

        const footer = this._element.closest("dialog")?.querySelector(".modal-footer");

        if (footer) {
            // the footer outlives the content of a page dialog; a status left by the host of an
            // earlier opening goes
            footer.querySelectorAll(".ks-hierarchypath-status").forEach((x) => x.remove());
            footer.prepend(status);
        } else {
            this._element.querySelector(".ks-hierarchypath-manage-toolbar")?.prepend(status);
        }

        this._status = status;
    }

    /**
     * Shows the save status.
     * @param {string|null} state - "saving", "saved", "failed" or null to clear it.
     */
    _showStatus(state) {
        if (!this._status) {
            return;
        }

        const texts = {
            saving: ["kleenestar.core:hierarchypath.manage.status.saving", "Saving…", "text-body-secondary"],
            saved: ["kleenestar.core:hierarchypath.manage.status.saved", "All changes saved", "text-success"],
            failed: ["kleenestar.core:hierarchypath.manage.status.failed", "Not saved - see the form", "text-danger"],
            createfailed: ["kleenestar.core:hierarchypath.manage.status.createfailed", "The path could not be created", "text-danger"]
        };
        const entry = texts[state];

        this._status.className = "ks-hierarchypath-status me-auto" + (entry ? " " + entry[2] : "");
        this._status.textContent = entry ? this._i18n(entry[0], entry[1]) : "";
    }

    /**
     * Returns the form of the detail side.
     * @returns {HTMLFormElement|null} The form, or null while no path is open.
     */
    _form() {
        return this._element.querySelector("#" + kleenestar.core.HierarchyPathManageCtrl.FRAME_ID + " form");
    }

    /**
     * Returns the controller of the form of the detail side.
     * @returns {object|null} The controller, or null before it is adopted.
     */
    _formCtrl() {
        const form = this._form();
        if (!form) {
            return null;
        }
        const ctrl = webexpress.webui.Controller.getInstanceByElement(form)
            || webexpress.webui.Controller.getClosestInstance?.(form);
        return ctrl && typeof ctrl.save === "function" ? ctrl : null;
    }

    /**
     * Saves a little later, so a burst of changes is saved once. A change of another form - the
     * user moved on to another path - saves the former one at once.
     * @param {object|null} ctrl - The controller of the form the change was made in.
     */
    _schedule(ctrl) {
        if (!ctrl) {
            return;
        }

        if (this._target && this._target !== ctrl) {
            this._autosave(this._target);
        }

        this._target = ctrl;
        clearTimeout(this._timer);
        this._timer = setTimeout(() => {
            const target = this._target;
            this._target = null;
            this._autosave(target);
        }, kleenestar.core.HierarchyPathManageCtrl.DELAY);
    }

    /**
     * Saves a form through its own controller, so validation, the payload and the answer take
     * the path they take from its button. A form without a change is not saved: one just opened
     * or saved differs in nothing. A change made while a save runs is saved after it.
     * @param {object|null} ctrl - The controller of the form.
     */
    async _autosave(ctrl) {
        if (!ctrl || ctrl.dirty === false) {
            return;
        }

        if (this._saving) {
            this._pending = ctrl;
            return;
        }

        this._saving = true;
        this._pending = null;
        this._showStatus("saving");

        let result = null;
        try {
            result = await ctrl.save();
        } catch (error) {
            console.warn("kleenestar.core.HierarchyPathManageCtrl:", error);
        } finally {
            this._saving = false;
        }

        if (result?.ok) {
            this._showStatus("saved");
            this._saved(result.data);
        } else if (result?.error?.kind !== "abort") {
            this._showStatus("failed");
        }

        // a change made meanwhile is saved now
        const pending = this._pending;
        this._pending = null;
        if (pending) {
            this._autosave(pending);
        }
    }

    /**
     * Arranges the form of the detail side: hides its own submit button and lifts the sentence
     * of the levels editor above the tab bar.
     */
    _arrange() {
        const form = this._form();

        if (!form) {
            return;
        }

        for (const submit of form.querySelectorAll('button[type="submit"]')) {
            // the save of an inline edit (a folder name) is that edit's own, not the form's
            if (submit.closest(".wx-smart-edit")) {
                continue;
            }
            if (!submit.classList.contains("d-none")) {
                submit.classList.add("d-none");
            }
            const panel = submit.parentElement;
            if (panel && panel !== form && !panel.classList.contains("d-none")
                && Array.from(panel.children).every((x) => x.classList.contains("d-none"))) {
                panel.classList.add("d-none");
            }
        }

        // the tab controller draws its header from a virtual tree, so the sentence goes ahead of
        // the whole tab group rather than into it
        const sentence = form.querySelector(".ks-hierarchypath-sentence");
        const tabs = form.querySelector(".wx-tab-container, .wx-webui-tab");

        if (sentence && tabs && tabs.previousElementSibling !== sentence) {
            sentence.classList.add("ks-hierarchypath-sentence-lifted");
            tabs.before(sentence);
        }
    }

    /**
     * Opens what the dialog was opened for, once the composite is adopted.
     * @param {number} attempt - How often it was tried.
     */
    _openInitial(attempt) {
        const masterDetail = this._masterDetail();

        if (!masterDetail) {
            if (attempt < 50) {
                requestAnimationFrame(() => this._openInitial(attempt + 1));
            }
            return;
        }

        if (this._initial === "new") {
            this._openNew();
        } else if (this._initial) {
            this._openPath(this._initial);
        }
    }

    /**
     * Creates a path under a placeholder name, lists it and opens it on the detail side.
     */
    async _openNew() {
        if (!this._createUri || this._creating) {
            return;
        }

        this._creating = true;
        this._showStatus(null);

        try {
            const response = await fetch(this._createUri, {
                method: "POST",
                credentials: "same-origin",
                headers: { "Content-Type": "application/json", "Accept": "application/json" },
                body: "{}"
            });
            if (!response.ok) {
                throw new Error(String(response.status));
            }
            const answer = await response.json();
            const id = answer?.data?.id || answer?.id || null;

            // the path opens now; the list marks it once the reload listing it arrived
            this._openPath(id);
            this._list()?.load();
            this._reloadQuickbars(id);
        } catch (error) {
            console.warn("kleenestar.core.HierarchyPathManageCtrl:", error);
            this._showStatus("createfailed");
        } finally {
            this._creating = false;
        }
    }

    /**
     * Opens the edit form of a path on the detail side.
     * @param {string} id - The option id of the path.
     */
    _openPath(id) {
        if (!this._editUri || !id) {
            return;
        }

        this._masterDetail()?.select({ id: id, uri: this._editUri.replace("{id}", encodeURIComponent(id)), reveal: true });
        this._markInList(id);
    }

    /**
     * Marks a path as the list's own selection too, so a reload of the list keeps it rather than
     * the path chosen before. A list that does not hold the path yet - its first load or the
     * reload listing a new path is still out - is told once its items arrived; until then it
     * would select its first item on its own.
     * @param {string} id - The option id of the path.
     */
    _markInList(id) {
        const list = this._list();
        const known = list && typeof list._flatItems === "function"
            && list._flatItems().some((item) => item.id === id);

        if (known) {
            this._wanted = null;
            list.selectItem(id, false);
        } else {
            this._wanted = id;
        }
    }

    /**
     * Opens the path the dialog still waits for once the list has taken its items: the list
     * announces the arrival before and after taking them, so the check runs after both.
     * @param {Event} event - The data arrived event.
     */
    _listArrived(event) {
        const list = this._list();

        if (!this._wanted || !list || event?.target !== list._element) {
            return;
        }

        clearTimeout(this._wantedTimer);
        this._wantedTimer = setTimeout(() => {
            const id = this._wanted;
            if (id && this._list()?._flatItems?.().some((item) => item.id === id)) {
                this._openPath(id);
            }
        }, 0);
    }

    /**
     * Reacts to a form having saved a path: the list shows the new name, the quickbars offer it.
     * @param {object} answer - The answer of the endpoint.
     */
    _saved(answer) {
        const id = answer?.data?.id || answer?.id || null;

        // the list keeps its selection across the reload, so the open path stays open, with
        // the focus where the user left it; a table already showing the path shows it as changed
        this._list()?.load();
        this._reloadQuickbars(id, true);
    }

    /**
     * Reacts to a path having been removed through the confirmation.
     * @param {object} answer - The answer of the endpoint, naming the removed path.
     */
    _removed(answer) {
        const id = answer?.data?.id || answer?.id || null;
        const masterDetail = this._masterDetail();

        this._list()?.load();

        if (masterDetail && (!id || masterDetail.selectedId === id)) {
            masterDetail.clearSelection();
            this._showStatus(null);
        }

        this._reloadQuickbars(null);
    }

    /**
     * Tells whether a saved form was the confirmation removing a path. The page's form dialog
     * keeps only the classes beginning with "wx" when it takes the form in, so the form is
     * recognised by what it did: a deletion through the endpoint this dialog creates paths at.
     * @param {Event} event - The saved event.
     * @returns {boolean} True when a path was removed.
     */
    _isRemoval(event) {
        const form = event?.detail?.form || event?.target;

        if (!form) {
            return false;
        }
        if (form.classList?.contains(kleenestar.core.HierarchyPathManageCtrl.DELETE_FORM)) {
            return true;
        }

        const ctrl = webexpress.webui.Controller.getInstanceByElement(form);
        const path = (uri) => {
            try {
                return uri ? new URL(uri, window.location.origin).pathname.replace(/\/+$/, "").toLowerCase() : null;
            } catch {
                return null;
            }
        };
        const api = path(ctrl?.options?.api);

        return ctrl?.mode === "delete" && api !== null && api === path(this._createUri);
    }

    /**
     * Reloads the hierarchy options of every quickbar of the page.
     * @param {string|null} activateId - The option to switch to, or null.
     * @param {boolean} [refresh] - Whether a bar on which the option already was the active one
     *     re-queries its records: the option kept its id, but the path it names was changed.
     */
    _reloadQuickbars(activateId, refresh = false) {
        for (const element of document.querySelectorAll(".wx-quickbar")) {
            const bar = webexpress.webui.Controller.getInstanceByElement(element);
            if (!bar || typeof bar.reloadArrange !== "function") {
                continue;
            }

            const registry = webexpress.webui.ArrangeRegistry.forElement(element);
            const wasActive = !!activateId && registry.get("hierarchy")?.id === String(activateId);

            Promise.resolve(bar.reloadArrange("hierarchy", activateId || undefined)).then(() => {
                // choosing the active option again changes nothing, so its records are asked
                // for anew; a bar that switched to it has re-queried already
                if (refresh && wasActive && typeof registry.refresh === "function") {
                    registry.refresh("hierarchy");
                }
            });
        }
    }

    /**
     * Returns the controller of the composite.
     * @returns {object|null} The controller, or null before it is adopted.
     */
    _masterDetail() {
        const element = this._element.querySelector("#" + kleenestar.core.HierarchyPathManageCtrl.MASTER_DETAIL_ID);
        return element ? webexpress.webui.Controller.getInstanceByElement(element) : null;
    }

    /**
     * Returns the controller of the list of paths.
     * @returns {object|null} The controller, or null before it is adopted.
     */
    _list() {
        // the registry strips the class it adopted the list by, so the list is found by its id
        const element = this._element.querySelector("#" + kleenestar.core.HierarchyPathManageCtrl.LIST_ID);
        const ctrl = element ? webexpress.webui.Controller.getInstanceByElement(element) : null;
        return ctrl && typeof ctrl.load === "function" ? ctrl : null;
    }
}

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-hierarchypath-manage", kleenestar.core.HierarchyPathManageCtrl);

// the move of a path in the menu of the list (HierarchyPathMoveAction): unlike the framework's
// request action, which sends and forgets, it waits for the answer and announces the move, so
// the managing dialog shows the new order
webexpress.webui.Actions.register("kleenestar-hierarchypath-move", {
    execute(element, prefix, controller, event) {
        event?.preventDefault?.();

        const uri = element.getAttribute("data-wx-" + prefix + "-uri");
        if (!uri) {
            return;
        }

        const method = (element.getAttribute("data-wx-" + prefix + "-method") || "PUT").toUpperCase();

        webexpress.webapp.ServiceRegistry.request(uri, { method: method }).then((response) => {
            if (response?.ok === false) {
                console.error("moving the hierarchy path failed", response.status);
                return;
            }
            document.dispatchEvent(new CustomEvent(kleenestar.core.HierarchyPathManageCtrl.MOVED_EVENT));
        }).catch((error) => console.error("moving the hierarchy path failed", error));
    }
});
