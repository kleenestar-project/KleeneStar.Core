var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-gantt as an editor add-on: the objects a filter selects as a plan that is only
 * looked at.
 */
webexpress.webui.EditorAddOns.register("ks-gantt", {
    label: kleenestar.core.EditorAddons.t("gantt.label"),
    description: kleenestar.core.EditorAddons.t("gantt.description"),
    icon: "chart-gantt",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.filterProperty("filter.wql.hint", "Kind = \"issue\""),
        {
            name: "scale", label: kleenestar.core.EditorAddons.t("gantt.scale"), type: "select", default: "week",
            options: ["day", "week", "month"].map((value) => ({ value, label: kleenestar.core.EditorAddons.t("gantt.scale." + value) }))
        }
    ],
    upgrade: (data) => kleenestar.core.EditorAddons.upgradeFilter(data),
    build: (data) => kleenestar.core.EditorAddons.el("div", {
        class: "ks-addon-gantt wx-kleenestar-addon-gantt",
        ...kleenestar.core.EditorAddons.filterAttributes(data),
        "data-scale": data.scale || "week"
    }, kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The plan: the Gantt control of the framework (ControlDataGantt), handed its data instead of a
 * service, so there is nothing it could write to.
 */
kleenestar.core.GanttAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._gantt = null;
        this._destroyed = false;
        this._load();
    }

    /**
     * Reads the plan and draws it.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;

        try {
            const { workspace, kind, wql } = addons.filterOf(this._element);
            const data = await addons.query({ workspace, kind, wql }, addons.PLAN_META_NAME);

            if (!this._destroyed) {
                this._draw(data);
            }
        } catch (error) {
            addons.quiet(this._element, error && error.reason ? error.reason : addons.t("error"));
        }
    }

    /**
     * Draws the plan and tells what is not on it.
     * @param {object} data - The answer ({ tasks, links, calendar, undated, truncated }).
     */
    _draw(data) {
        const addons = kleenestar.core.EditorAddons;
        const Gantt = window.webexpress?.webapp?.GanttCtrl;
        const tasks = data.tasks || [];
        const notes = [
            data.truncated ? addons.t("gantt.truncated") : null,
            data.undated > 0 ? addons.t(data.undated === 1 ? "gantt.undated.one" : "gantt.undated").replace("{0}", String(data.undated)) : null
        ].filter(Boolean).map((text) => addons.el("div", { class: "ks-addon-quiet" }, text));

        if (tasks.length === 0) {
            this._element.replaceChildren(addons.note(addons.t("gantt.none")), ...notes);
            return;
        }

        if (!Gantt) {
            addons.quiet(this._element, addons.t("error"));
            return;
        }

        const host = addons.el("div", { "aria-label": addons.t("gantt.label"), "data-scale": this._element.dataset.scale, "data-readonly": "true", "data-columns": "name,start,end,progress" });

        // the state the island of a rendered control would have carried
        host._wxState = { tasks, links: data.links || [], calendar: data.calendar, readonly: true };

        this._element.replaceChildren(host, ...notes);
        this._gantt = new Gantt(host);
    }

    /**
     * Releases the plan together with the add-on.
     */
    destroy() {
        this._destroyed = true;
        this._gantt?.destroy?.();
        super.destroy();
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-gantt", kleenestar.core.GanttAddonCtrl);
