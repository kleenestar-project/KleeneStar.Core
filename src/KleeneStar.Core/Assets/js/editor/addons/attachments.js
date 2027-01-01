var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-attachments as an editor add-on: the pictures attached to the object the text
 * belongs to, as a carousel. The framework's image carousel shows the pictures laid into its
 * own frame; this one needs none placed. It borrows that carousel's classes, so it looks the
 * same.
 */
webexpress.webui.EditorAddOns.register("ks-attachments", {
    label: kleenestar.core.EditorAddons.t("attachments.label"),
    description: kleenestar.core.EditorAddons.t("attachments.description"),
    icon: "paperclip",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [{
        name: "interval", label: webexpress.webui.I18N.translate("webexpress.webui:editor.addon.document.carousel.interval"), type: "select", default: "auto",
        options: ["auto", "0", "10", "5", "3", "2"].map((value) => ({
            value,
            label: value === "auto"
                ? kleenestar.core.EditorAddons.t("attachments.auto")
                : webexpress.webui.I18N.translate("webexpress.webui:editor.addon.document.carousel.interval." + value)
        }))
    },
    // placed like the framework's image carousel: alignment and width are its own properties
    ...(webexpress.webui.EditorAddOns.get("carousel")?.properties ?? []).filter((prop) => prop.name === "align" || prop.name === "width")],
    build: (data) => kleenestar.core.EditorAddons.el("div", {
        class: "wx-document-carousel wx-kleenestar-addon-attachments",
        "data-interval": data?.interval || "auto"
    }, kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The slides of the pictures attached to the object the page shows.
 */
kleenestar.core.AttachmentsAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._carousel = null;
        this._destroyed = false;
        this._load();
    }

    /**
     * Reads the pictures and draws them.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const object = addons.currentObject(this._element);

        if (!object) {
            addons.quiet(this._element, addons.t("attachments.unsaved"));
            return;
        }

        try {
            const data = await addons.query({ object }, addons.MEDIA_META_NAME);

            if (!this._destroyed) {
                this._draw(data.items || []);
            }
        } catch {
            addons.quiet(this._element, addons.t("error"));
        }
    }

    /**
     * Builds the carousel of the framework around the pictures.
     * @param {Array<object>} items - The pictures ({ name, image }), the latest first.
     */
    _draw(items) {
        const addons = kleenestar.core.EditorAddons;

        if (items.length === 0) {
            addons.quiet(this._element, addons.t("attachments.none"));
            return;
        }

        // the pictures were attached one after the other; the slides tell them in that order
        const slides = [...items].reverse().map((item) =>
            addons.el("div", { class: "carousel-item" }, addons.el("img", { src: item.image, alt: item.name })));
        // "automatic" turns every ten seconds and respects reduced motion, a chosen time does not
        const pace = this._element.dataset.interval || "auto";
        const carousel = addons.el("div", { class: "carousel", "data-wx-interval": Number(pace === "auto" ? 10 : pace) * 1000,
            "data-wx-motion": pace === "auto" ? null : "always" },
            addons.el("div", { class: "carousel-inner" }, ...slides));

        if (slides.length > 1) {
            for (const [direction, label] of [["prev", "previous"], ["next", "next"]]) {
                carousel.append(addons.el("button", {
                    class: "carousel-control-" + direction, type: "button", "data-wx-slide": direction,
                    "aria-label": webexpress.webui.I18N.translate("webexpress.webui:carousel." + label)
                }, addons.el("span", { class: "carousel-control-" + direction + "-icon", "aria-hidden": "true" })));
            }

            carousel.append(addons.el("div", { class: "carousel-indicators" }, ...slides.map((slide, index) =>
                addons.el("button", { type: "button", "data-wx-slide-to": index, "aria-label": index + 1 }))));
        }

        this._element.replaceChildren(carousel);
        this._carousel = new webexpress.webui.CarouselCtrl(carousel);
    }

    /**
     * Stops the timer of the slides.
     */
    destroy() {
        this._destroyed = true;
        this._carousel?.destroy();
        super.destroy();
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-attachments", kleenestar.core.AttachmentsAddonCtrl);
