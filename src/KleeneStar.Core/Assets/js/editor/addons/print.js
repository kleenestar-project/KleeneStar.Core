var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-pagebreak and ks-orientation as editor add-ons: what they do shows on paper, in the
 * PDF export (PageBreakPdfAddon, OrientationPdfAddon) and in what the browser prints. The editor
 * marks them, the reading view shows nothing of them but the content of an orientation.
 */
webexpress.webui.EditorAddOns.register("ks-pagebreak", {
    label: kleenestar.core.EditorAddons.t("pagebreak.label"),
    description: kleenestar.core.EditorAddons.t("pagebreak.description"),
    icon: "file-export",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [],
    build: () => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-pagebreak" },
        kleenestar.core.EditorAddons.el("span", null, kleenestar.core.EditorAddons.t("pagebreak.label")))
});

webexpress.webui.EditorAddOns.register("ks-orientation", {
    label: kleenestar.core.EditorAddons.t("orientation.label"),
    description: kleenestar.core.EditorAddons.t("orientation.description"),
    icon: "rotate-right",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    isContainer: true,
    bodyClass: "ks-addon-orientation",
    properties: [
        {
            name: "orientation", label: kleenestar.core.EditorAddons.t("orientation.orientation"), type: "select", default: "landscape",
            options: ["landscape", "portrait"].map((value) => ({ value, label: kleenestar.core.EditorAddons.t("orientation." + value) }))
        }
    ],
    build: () => kleenestar.core.EditorAddons.el("p", null, kleenestar.core.EditorAddons.t("orientation.content"))
});
