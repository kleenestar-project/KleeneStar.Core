var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers the KleeneStar-specific dashboard widgets with the client widget
 * registry. The framework ships the base registry, the widget "…" settings
 * dialog and the default widgets; this file only adds the app's own items.
 *
 * The widget strings live in the app's regular i18n (Internationalization/en|de,
 * namespace "kleenestar.core"); IncludeDashboardWidgetsScript links the client
 * translations ahead of this script, so the I18N lookups below resolve.
 */
webexpress.webui.DashboardWidgets.register("widget_kleenestar_note", {
    title: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.title"),
    description: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.description"),
    icon: "fas fa-note-sticky",

    settings: [
        {
            key: "text",
            label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.text"),
            type: "text",
            default: ""
        },
        {
            key: "tone",
            label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone"),
            type: "select",
            default: "secondary",
            options: [
                { value: "secondary", label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone.neutral") },
                { value: "primary", label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone.primary") },
                { value: "success", label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone.success") },
                { value: "warning", label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone.warning") },
                { value: "danger", label: webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget.note.tone.danger") }
            ]
        }
    ],

    /**
     * Renders the note into the widget body as a toned alert.
     * @param {HTMLElement} container - The widget body element.
     * @param {object} data - The widget data, whose params carry the text and tone.
     */
    render: function (container, data) {
        const params = data.params || {};
        const tone = params.tone || "secondary";

        const note = document.createElement("div");
        note.className = "alert alert-" + tone + " mb-0";
        note.textContent = params.text || "";

        container.appendChild(note);
    }
});

/**
 * Translates a text of the core's dashboard widgets.
 * @param {string} key - The key below kleenestar.core:dashboard.widget.
 * @returns {string} The text.
 */
kleenestar.core.dashboardText = function (key) {
    return webexpress.webui.I18N.translate("kleenestar.core:dashboard.widget." + key);
};

/**
 * Returns the setting of a WQL filter.
 * @param {string} [placeholder] - The example shown in the empty field.
 * @returns {object} The setting.
 */
kleenestar.core.dashboardWqlSetting = function (placeholder) {
    return {
        key: "wql",
        label: kleenestar.core.dashboardText("setting.wql"),
        type: "text",
        default: "",
        placeholder: placeholder || kleenestar.core.dashboardText("setting.wql.placeholder")
    };
};

/**
 * Returns the setting of the number of entries.
 * @param {number} fallback - The number of a new widget.
 * @param {number} max - The largest number.
 * @returns {object} The setting.
 */
kleenestar.core.dashboardLimitSetting = function (fallback, max) {
    return {
        key: "limit",
        label: kleenestar.core.dashboardText("setting.limit"),
        type: "number",
        default: String(fallback),
        min: 1,
        max: max
    };
};

/**
 * Returns the settings saying which columns a list of objects shows. The defaults match the
 * server's (ObjectWidgetColumns).
 * @returns {object[]} The settings, one checkbox per column.
 */
kleenestar.core.dashboardColumnSettings = function () {
    return [["key", true], ["class", false], ["workspace", false], ["assignee", false],
        ["creator", false], ["created", false], ["updated", true], ["state", true]]
        .map(([name, shown]) => ({
            key: "col_" + name,
            label: kleenestar.core.dashboardText("setting.column") + ": " + kleenestar.core.dashboardText("column." + name),
            type: "checkbox",
            default: shown ? "true" : "false"
        }));
};

webexpress.webui.DashboardWidgets.register("kleenestar_objects", {
    title: kleenestar.core.dashboardText("objects.title"),
    description: kleenestar.core.dashboardText("objects.description"),
    icon: "fas fa-list",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        {
            key: "hierarchy",
            label: kleenestar.core.dashboardText("setting.hierarchy"),
            type: "checkbox",
            default: "false"
        },
        ...kleenestar.core.dashboardColumnSettings()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_count", {
    title: kleenestar.core.dashboardText("count.title"),
    description: kleenestar.core.dashboardText("count.description"),
    icon: "fas fa-hashtag",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        {
            key: "label",
            label: kleenestar.core.dashboardText("setting.label"),
            type: "text",
            default: ""
        }
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_breakdown", {
    title: kleenestar.core.dashboardText("breakdown.title"),
    description: kleenestar.core.dashboardText("breakdown.description"),
    icon: "fas fa-chart-bar",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        {
            key: "groupBy",
            label: kleenestar.core.dashboardText("setting.groupby"),
            type: "select",
            default: "status",
            options: ["status", "category", "class", "assignee", "workspace"].map((value) => ({
                value: value,
                label: kleenestar.core.dashboardText("setting.groupby." + value)
            }))
        },
        kleenestar.core.dashboardLimitSetting(8, 20)
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_progress", {
    title: kleenestar.core.dashboardText("progress.title"),
    description: kleenestar.core.dashboardText("progress.description"),
    icon: "fas fa-bars-progress",
    settings: [
        kleenestar.core.dashboardWqlSetting()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_assigned", {
    title: kleenestar.core.dashboardText("assigned.title"),
    description: kleenestar.core.dashboardText("assigned.description"),
    icon: "fas fa-user-check",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_news", {
    title: kleenestar.core.dashboardText("news.title"),
    description: kleenestar.core.dashboardText("news.description"),
    icon: "fas fa-newspaper",
    settings: [
        kleenestar.core.dashboardLimitSetting(5, 20),
        {
            key: "teaser",
            label: kleenestar.core.dashboardText("setting.teaser"),
            type: "checkbox",
            default: "true"
        }
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

/**
 * Returns the setting naming one object.
 * @returns {object} The setting.
 */
kleenestar.core.dashboardKeySetting = function () {
    return {
        key: "key",
        label: kleenestar.core.dashboardText("setting.key"),
        type: "text",
        default: "",
        placeholder: kleenestar.core.dashboardText("setting.key.placeholder")
    };
};

webexpress.webui.DashboardWidgets.register("kleenestar_reported", {
    title: kleenestar.core.dashboardText("reported.title"),
    description: kleenestar.core.dashboardText("reported.description"),
    icon: "fas fa-bullhorn",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_watched", {
    title: kleenestar.core.dashboardText("watched.title"),
    description: kleenestar.core.dashboardText("watched.description"),
    icon: "fas fa-eye",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_approvals", {
    title: kleenestar.core.dashboardText("approvals.title"),
    description: kleenestar.core.dashboardText("approvals.description"),
    icon: "fas fa-stamp",
    settings: [
        kleenestar.core.dashboardWqlSetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    // follows the search and the quickbar of the board (IDashboardWidget.FiltersObjects)
    queryable: true,
    render: (container, data, query) => kleenestar.core.DashboardWidget.render(container, data, query)
});

webexpress.webui.DashboardWidgets.register("kleenestar_object", {
    title: kleenestar.core.dashboardText("object.title"),
    description: kleenestar.core.dashboardText("object.description"),
    icon: "fas fa-file-lines",
    settings: [
        kleenestar.core.dashboardKeySetting()
    ],
    render: (container, data) => kleenestar.core.DashboardWidget.render(container, data)
});

webexpress.webui.DashboardWidgets.register("kleenestar_children", {
    title: kleenestar.core.dashboardText("children.title"),
    description: kleenestar.core.dashboardText("children.description"),
    icon: "fas fa-sitemap",
    settings: [
        kleenestar.core.dashboardKeySetting(),
        kleenestar.core.dashboardLimitSetting(10, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    render: (container, data) => kleenestar.core.DashboardWidget.render(container, data)
});

webexpress.webui.DashboardWidgets.register("kleenestar_related", {
    title: kleenestar.core.dashboardText("related.title"),
    description: kleenestar.core.dashboardText("related.description"),
    icon: "fas fa-link",
    settings: [
        kleenestar.core.dashboardKeySetting(),
        kleenestar.core.dashboardLimitSetting(5, 50),
        ...kleenestar.core.dashboardColumnSettings()
    ],
    render: (container, data) => kleenestar.core.DashboardWidget.render(container, data)
});
