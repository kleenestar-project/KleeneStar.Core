var kleenestar = kleenestar || {}
kleenestar.core = kleenestar.core || {}

/**
 * Registers ks-news as an editor add-on: the latest blog posts, all or those a filter selects, as
 * the blog overview shows them. The posts are the blog overview's own feed
 * (webexpress.webapp.FeedCtrl) over /api/1/blogs/feed (meta kleenestar.editor.news), so a post
 * looks the same in a page as on the blog overview and the start page.
 */
webexpress.webui.EditorAddOns.register("ks-news", {
    label: kleenestar.core.EditorAddons.t("news.label"),
    description: kleenestar.core.EditorAddons.t("news.description"),
    icon: "newspaper",
    type: "block",
    category: kleenestar.core.EditorAddons.category,
    properties: [
        kleenestar.core.EditorAddons.filterProperty("filter.wql.hint.posts"),
        { name: "count", label: kleenestar.core.EditorAddons.t("news.count"), type: "number", default: 3 }
    ],
    upgrade: (data) => kleenestar.core.EditorAddons.upgradeFilter(data),
    build: (data) => kleenestar.core.EditorAddons.el("div", { class: "ks-addon-news wx-kleenestar-addon-news", ...kleenestar.core.EditorAddons.filterAttributes(data), "data-count": data.count || 3 },
        kleenestar.core.EditorAddons.note(kleenestar.core.EditorAddons.t("loading")))
});

/**
 * The latest blog posts: the blog overview's feed control, handed its data service by hand.
 * A feed on a page gets its service from a wx-service island the server writes into the host;
 * the editor's sanitizer lets no such element into a widget, so the descriptor the island
 * would have carried is put where the service registry looks for parsed islands.
 */
kleenestar.core.NewsAddonCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._feed = null;
        this._destroyed = false;
        this._load();
    }

    /**
     * Checks the filter and hands the posts over to the feed.
     */
    async _load() {
        const addons = kleenestar.core.EditorAddons;
        const element = this._element;
        const base = addons.endpoint(addons.NEWS_META_NAME);
        const Feed = window.webexpress?.webapp?.FeedCtrl;

        if (!base || !Feed) {
            addons.quiet(element, addons.t("error"));
            return;
        }

        const { workspace, wql } = addons.filterOf(element);

        try {
            // the feed stays empty without a word when its filter is refused
            if (wql) {
                await addons.query({ wql, max: 1 });
            }
        } catch (error) {
            addons.quiet(element, error && error.reason ? error.reason : addons.t("error"));
            return;
        }

        if (this._destroyed) {
            return;
        }

        // /api/1/blogs/feed reads every workspace; /api/1/blogs/{key}/feed is the one of a
        // document that names its workspace beside the filter
        const feed = workspace ? base.replace(/\/feed(\?.*)?$/, "/" + encodeURIComponent(workspace) + "/feed$1") : base;
        const uri = wql ? feed + (feed.includes("?") ? "&" : "?") + "wql=" + encodeURIComponent(wql) : feed;
        const count = addons.number(element.dataset.count, 3, 20);

        const host = document.createElement("div");
        host._wxServiceDescriptors = [{ name: "data", kind: "rest", baseUri: uri, method: "GET" }];
        host.dataset.pageSize = String(count);
        host.dataset.moreLabel = addons.t("news.more");
        host.dataset.emptyText = addons.t("news.empty");
        host.dataset.openLabel = addons.t("news.open");

        element.replaceChildren(host);

        this._feed = new Feed(host);
    }

    /**
     * Destroys the control together with its feed.
     */
    destroy() {
        this._destroyed = true;
        this._feed?.destroy?.();
        super.destroy();
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-kleenestar-addon-news", kleenestar.core.NewsAddonCtrl);
