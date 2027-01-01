/**
 * Remembers the approval filter chosen on the page of one approval, so that the list of
 * approvals opens with it. The list restores its quick filters from the same store.
 */
var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

kleenestar.core.ApprovalFilter = new class {
    _prefix = "ks-approval-go-";

    constructor() {
        // capture phase: the choice is stored before the link is followed
        document.addEventListener("click", (event) => this._remember(event), true);
    }

    /**
     * Stores the filter of the clicked entry; "all" clears the approval filters.
     * @param {Event} event The click.
     */
    _remember(event) {
        const link = event.target.closest?.(`[id^="${this._prefix}"]`);
        if (!link) {
            return;
        }

        const entries = document.querySelectorAll(`[id^="${this._prefix}"]`);
        const group = new Set(Array.from(entries, (x) => x.id.substring(this._prefix.length)));
        const chosen = link.id.substring(this._prefix.length);
        const stored = webexpress.webui.LocalStorage.getJson("wx_quickfilters");
        const active = (Array.isArray(stored) ? stored : []).filter((x) => !group.has(x));

        if (chosen !== "all") {
            active.push(chosen);
        }

        webexpress.webui.LocalStorage.setJson("wx_quickfilters", active);
    }
};
