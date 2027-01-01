var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Closes the gaps the framework's controls leave for keyboard and screen reader.
 *
 * The controls concerned are WebExpress's, so a gap is repaired there; this script serves older
 * packages only. docs/kleenestar.accessibility.md (The Bridge) names what each part stands in for
 * and when the script goes; nothing is added to it. Every part leaves an element alone that is already right.
 *
 * - A control with an action but without an address is an anchor or a card no key reaches: it
 *   gets a tab stop, the role of a button, and answers Enter and Space.
 * - The category of a new comment, decorative pictures and the editor get the name, or the
 *   explicit absence of one, they lack.
 * - The focus that is lost because the focused element was replaced or disabled for a moment (a
 *   dialog loading its content, a wizard turning its page, a table paging) returns to where the
 *   reader was, and a dialog opened from a menu gives it back to the button of that menu.
 * - A dialog that opens puts the focus on its first field, one without a field on the button that
 *   cancels it.
 */
kleenestar.core.Accessibility = new class {
    /**
     * The elements that carry an action and may lack a way to reach it by keyboard. Table rows
     * and list entries are left out: their controls handle the keys themselves.
     */
    ACTION_SELECTOR = "a[data-wx-primary-action]:not([href]):not([tabindex]), .wx-tile-card[data-wx-primary-action]:not([tabindex])";

    /**
     * What the keyboard reaches without help.
     */
    FOCUSABLE_SELECTOR = "a[href], button:not([disabled]), input:not([type=hidden]):not([disabled]), select:not([disabled]), textarea:not([disabled]), summary, [contenteditable=true], [tabindex]:not([tabindex='-1'])";

    /**
     * What a dialog asks for: the first of these takes the focus once the content is there.
     */
    FIELD_SELECTOR = "input:not([type=hidden]):not([disabled]), select:not([disabled]), textarea:not([disabled]), [contenteditable=true], .wx-selection-trigger:not([disabled]), [role=combobox], [role=option][tabindex='0'], [role=radio][tabindex='0']";

    /**
     * Watches the page and the keys.
     */
    constructor() {
        this._scheduled = false;
        this._focused = null;
        this._waiting = null;
        this._moving = false;
        this._opened = null;
        this._openers = new WeakMap();

        new MutationObserver(() => this._schedule())
            .observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ["disabled"] });
        document.addEventListener("keydown", (event) => this._onKeyDown(event));
        document.addEventListener("focusin", (event) => this._onFocusIn(event), true);
        // these events do not bubble, the capture phase passes the document all the same
        document.addEventListener("close", (event) => this._onClose(event), true);
        document.addEventListener("toggle", (event) => {
            if (event.target.tagName === "DIALOG" && event.newState === "open") {
                this._opened = event.target;
                this._schedule();
            }
        }, true);
        // a reader who acts is not waiting for the content of a dialog any more, and a press
        // beside every control takes the focus away on purpose
        document.addEventListener("keydown", (event) => {
            this._waiting = null;
            this._moving = event.key === "Tab";
        }, true);
        document.addEventListener("pointerdown", () => {
            this._waiting = null;
            this._focused = null;
            this._moving = true;
        }, true);
        this._schedule();
    }

    /**
     * Collects the changes of one moment into a single pass over the page.
     */
    _schedule() {
        if (this._scheduled) {
            return;
        }

        this._scheduled = true;
        setTimeout(() => {
            this._scheduled = false;
            this.update();
        }, 0);
    }

    /**
     * Repairs what is on the page now.
     */
    update() {
        document.querySelectorAll(this.ACTION_SELECTOR).forEach((element) => this._makeOperable(element));
        document.querySelectorAll("img.wx-icon:not([alt])").forEach((image) => image.setAttribute("alt", ""));
        document.querySelectorAll("select.wx-comment-composer-cat:not([aria-label])").forEach((select) => {
            select.setAttribute("aria-label", webexpress.webui.I18N.translate("kleenestar.core:accessibility.comment.category"));
        });
        document.querySelectorAll(".wx-editor-region:not([aria-labelledby])").forEach((region) => this._nameEditor(region));
        this._restoreFocus();
    }

    /**
     * Gives an element with an action a tab stop and the role of a button.
     * @param {HTMLElement} element - The element carrying the action.
     */
    _makeOperable(element) {
        // a card with controls of its own is operated through them
        if (element.querySelector(this.FOCUSABLE_SELECTOR)) {
            return;
        }

        const role = element.getAttribute("role");
        if (!role || role === "group") {
            element.setAttribute("role", element.closest("[role=menu]") ? "menuitem" : "button");
        }

        element.dataset.ksOperable = "true";
        element.tabIndex = this._isDisabled(element) ? -1 : 0;
    }

    /**
     * Tells whether an element is marked as disabled.
     * @param {HTMLElement} element - The element carrying the action.
     * @returns {boolean} True when it must not act.
     */
    _isDisabled(element) {
        return element.classList.contains("disabled") || element.getAttribute("aria-disabled") === "true";
    }

    /**
     * Runs the action of an element this class made operable, the way a button answers a key.
     * @param {KeyboardEvent} event - The key.
     */
    _onKeyDown(event) {
        const element = event.target;
        if (event.defaultPrevented || (event.key !== "Enter" && event.key !== " ")
            || event.ctrlKey || event.altKey || event.metaKey
            || !(element instanceof HTMLElement) || element.dataset.ksOperable !== "true") {
            return;
        }

        // the space bar would scroll the page
        event.preventDefault();
        // the state is the one of this moment, not the one the element was made operable in
        if (!event.repeat && !this._isDisabled(element)) {
            element.click();
        }
    }

    /**
     * Names the text area of an editor after the label of its field, or after the heading of the
     * form it stands in; the framework names every one of them alike.
     * @param {HTMLElement} region - The text area.
     */
    _nameEditor(region) {
        const id = region.closest(".wx-editor")?.id;
        const label = (id ? document.getElementById(id + "_label") ?? document.querySelector(`label[for="${CSS.escape(id)}"]`) : null)
            ?? region.closest(".wx-comment-composer-form")?.querySelector(".wx-comment-composer-title");

        if (!label?.textContent.trim()) {
            return;
        }

        label.id ||= "ks-label-" + (this._labels = (this._labels ?? 0) + 1);
        region.setAttribute("aria-labelledby", label.id);
    }

    /**
     * Remembers what has the focus and where it stands, to find its successor when it is replaced.
     * @param {FocusEvent} event - The focus event.
     */
    _onFocusIn(event) {
        const element = event.target;
        if (!(element instanceof HTMLElement) || element === document.body) {
            return;
        }

        const dialog = element.closest("dialog[open]");
        const before = this._focused?.element;
        if (dialog && before && !dialog.contains(before) && !this._openers.has(dialog)) {
            this._openers.set(dialog, before);
        }

        // a dialog that opens gives the focus to its first button, one of the window buttons in
        // the header; the reader wants the first field, and gets it as soon as it is there
        if (dialog && !this._moving && element.closest(".modal-header")) {
            this._waiting = element;
            this._schedule();
        }

        this._moving = false;

        const ancestors = [];
        for (let parent = element.parentElement; parent; parent = parent.parentElement) {
            ancestors.push(parent);
        }

        this._focused = { element, ancestors, id: element.id, key: this._keyOf(element), step: this._stepOf(this._wizardOf(element)) };
    }

    /**
     * Returns the focus to the button of the menu a dialog was opened from. The browser returns
     * it to the entry, which is gone with the menu.
     * @param {Event} event - The close event of the dialog.
     */
    _onClose(event) {
        const dialog = event.target;
        const opener = this._openers.get(dialog);
        this._openers.delete(dialog);

        // the event may come before the browser has taken the focus out of the closed dialog
        const active = document.activeElement;
        const menu = opener?.closest("[popover]");
        if (menu?.id && (active === document.body || dialog.contains(active)) && !this._isVisible(opener)) {
            document.querySelector(`[popovertarget="${CSS.escape(menu.id)}"], [aria-controls="${CSS.escape(menu.id)}"]`)?.focus({ preventScroll: true });
        }
    }

    /**
     * Returns what an element and its replacement have in common.
     * @param {HTMLElement} element - The element.
     * @returns {string} Tag, role and name.
     */
    _keyOf(element) {
        const name = element.getAttribute("aria-label") || element.title || element.textContent.trim().slice(0, 200);

        return [element.tagName, element.getAttribute("role") ?? "", element.getAttribute("name") ?? "", name].join("|");
    }

    /**
     * Returns the focus to the replacement of the element that had it, or into the open dialog.
     */
    _restoreFocus() {
        const active = document.activeElement;
        // the one opened last lies on top and makes every other one inert
        const dialog = this._opened?.open ? this._opened : Array.from(document.querySelectorAll("dialog[open]")).at(-1);
        const lost = this._focused;

        if (lost?.element.isConnected) {
            // busy, not gone: a wizard locks its buttons while it loads the next step. the
            // browser takes the focus from a locked button a moment later
            lost.locked = lost.element.disabled || (lost.locked && active !== lost.element);
        }

        if (this._waiting && active === this._waiting && dialog?.contains(active)) {
            this._enter(dialog);
            return;
        }

        if (active && active !== document.body) {
            return;
        }

        if (lost?.element.isConnected && lost.element.disabled) {
            return;
        }

        // the focus on a window button or on the one that cancels was given by the browser or by
        // this class while the dialog was still empty, not chosen by the reader
        const chosen = !dialog || !(lost?.placed || lost?.ancestors.some((ancestor) => ancestor.classList.contains("modal-header")));
        if (lost?.element.isConnected && lost.locked && chosen) {
            lost.locked = false;

            // a new step is read from its first field, the same step goes on at its button
            const wizard = this._wizardOf(lost.element);
            if (wizard && (this._stepOf(wizard) !== lost.step || !this._isVisible(lost.element)) && this._focusFirstField(wizard)) {
                return;
            }

            if (this._isVisible(lost.element)) {
                lost.element.focus({ preventScroll: true });
                return;
            }
        }

        if (lost && !lost.element.isConnected && chosen) {
            const home = lost.ancestors.find((ancestor) => ancestor.isConnected);
            const successor = home && Array.from(home.querySelectorAll(this.FOCUSABLE_SELECTOR))
                .find((element) => this._isVisible(element) && (lost.id ? element.id === lost.id : this._keyOf(element) === lost.key));

            if (successor && (!dialog || dialog.contains(successor))) {
                successor.focus({ preventScroll: true });
                return;
            }
        }

        if (dialog) {
            this._enter(dialog);
        }
    }

    /**
     * Puts the focus where a reader starts in a dialog: on the first field, without one on the
     * button that cancels the dialog, and on the dialog itself when it has neither. A field that
     * arrives later still gets the focus, unless the reader has acted by then.
     * @param {HTMLDialogElement} dialog - The dialog.
     */
    _enter(dialog) {
        if (this._focusFirstField(dialog)) {
            return;
        }

        const buttons = Array.from(dialog.querySelectorAll("[data-wx-dismiss='modal']"))
            .filter((button) => this._isVisible(button) && !button.disabled);
        const target = buttons.find((button) => button.closest(".modal-footer")) ?? buttons[0] ?? dialog;

        if (target === dialog && !dialog.hasAttribute("tabindex")) {
            dialog.tabIndex = -1;
        }

        if (document.activeElement !== target) {
            target.focus({ preventScroll: true });
        }

        this._waiting = target;
        if (this._focused) {
            this._focused.placed = true;
        }
    }

    /**
     * Returns the wizard an element belongs to; in a dialog its buttons stand in the footer.
     * @param {HTMLElement} element - The element.
     * @returns {HTMLElement|null} The wizard or the dialog around it.
     */
    _wizardOf(element) {
        return element.closest(".wx-restwizard-root, dialog[open]");
    }

    /**
     * Returns what a wizard says about the step it shows.
     * @param {HTMLElement|null} wizard - The wizard.
     * @returns {string|undefined} The text of its counter.
     */
    _stepOf(wizard) {
        return wizard?.querySelector(".wx-restwizard-counter")?.textContent;
    }

    /**
     * Moves the focus to the first field of a dialog or a wizard.
     * @param {HTMLElement} container - The dialog or the wizard.
     * @returns {boolean} True when there was one.
     */
    _focusFirstField(container) {
        const field = Array.from(container.querySelectorAll(this.FIELD_SELECTOR))
            .find((element) => this._isVisible(element) && !element.closest(".modal-footer"));

        if (!field) {
            return false;
        }

        this._waiting = null;
        field.focus({ preventScroll: true });

        return document.activeElement === field;
    }

    /**
     * Checks whether an element can be seen.
     * @param {HTMLElement} element - The element.
     * @returns {boolean} True when it is rendered and not hidden.
     */
    _isVisible(element) {
        return element.checkVisibility({ visibilityProperty: true });
    }
};
