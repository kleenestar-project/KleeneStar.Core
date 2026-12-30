/**
 * Gives the framework's table of contents (toc) three options: numbering the headings of the
 * document, how many heading levels the list and the numbers cover, and whether it is left out
 * where the page is shown in another one (ks-include). All are data attributes of the rendered
 * list; numbers and limits are pure style sheet rules (kleenestar.css, "heading numbering"), so
 * no text of the document changes, and include.js takes the list out. Loaded ahead of legacy.js,
 * whose ks-toc takes over the definition registered here.
 */
(function () {
    const addons = kleenestar.core.EditorAddons;
    const definition = webexpress.webui.EditorAddOns.get("toc");

    if (!definition) {
        return;
    }

    // the registry appends and reads the first entry of an id, so the framework's own
    // definition has to go before this one can take its place
    webexpress.webui.EditorAddOns.unregister("toc");
    webexpress.webui.EditorAddOns.register("toc", {
        ...definition,
        properties: [
            ...(definition.properties || []),
            {
                name: "numbered", label: addons.t("toc.numbered"), type: "switch", on: "yes", off: "no", default: "no"
            },
            {
                name: "levels", label: addons.t("toc.levels"), type: "select", default: "6",
                options: ["1", "2", "3", "4", "5", "6"].map((value) => ({ value, label: value }))
            },
            {
                name: "hideIncluded", label: addons.t("toc.hideincluded"), type: "switch", on: "yes", off: "no", default: "no"
            }
        ],
        build: (data) => addons.el("nav", {
            class: "wx-document-toc wx-webui-document-toc",
            "data-numbered": data && data.numbered === "yes" ? "yes" : null,
            "data-levels": data && /^[1-5]$/.test(data.levels) ? data.levels : null,
            "data-hide-included": data && data.hideIncluded === "yes" ? "yes" : null
        })
    });
})();
