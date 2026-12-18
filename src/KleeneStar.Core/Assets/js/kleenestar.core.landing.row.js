var kleenestar = kleenestar || {};
kleenestar.core = kleenestar.core || {};

/**
 * Draws the items of the entry-path lists (my issues, organization issues, shared with me,
 * watched) in the shape of the start page's rows (LandingRow, .ks-landing-row in kleenestar.css).
 *
 * The lists are WebExpress data lists bound to the framework's search box and pager; their
 * endpoint (/api/1/landing/{key}) names a template per item and hands it the values to draw
 * (rendererOptions). Two templates are registered with the template registry the list draws
 * from: "kleenestar-landing-row" - icon, title as link with its badge right behind the text,
 * one-line teaser, meta line, and the state at the end - and "kleenestar-landing-caption", the
 * caption dividing the kinds of a page. Every value is set as text, never as markup.
 */
kleenestar.core.LandingRow = new class {
    /**
     * Registers the templates.
     */
    constructor() {
        const templates = webexpress.webui.TableTemplates;

        templates.register("kleenestar-landing-row", (value, list, item, cell, name, opts) => this.row(opts || item?.rendererOptions || {}));
        templates.register("kleenestar-landing-caption", (value, list, item, cell, name, opts) => this.caption(opts || item?.rendererOptions || {}));
    }

    /**
     * Builds a row.
     * @param {Object} o - The values: title, uri, image, icon, teaser, meta, badge, badgeTone, state, stateTone, done.
     * @returns {HTMLElement} The row.
     */
    row(o) {
        const row = document.createElement("div");
        row.className = "ks-landing-row";

        if (o.done) {
            row.classList.add("ks-landing-row-done");
        }

        if (o.image) {
            const img = document.createElement("img");
            img.className = "wx-icon ks-landing-row-icon";
            img.src = o.image;
            img.alt = "";
            row.appendChild(img);
        } else {
            const icon = document.createElement("i");
            icon.className = (o.icon || "fas fa-file") + " ks-landing-row-icon";
            icon.setAttribute("aria-hidden", "true");
            row.appendChild(icon);
        }

        const body = document.createElement("div");
        body.className = "ks-landing-row-body";

        const title = document.createElement("a");
        title.className = "ks-landing-row-title";
        title.textContent = o.title || "";
        title.title = o.title || "";
        if (o.uri) {
            webexpress.webui.Url.link(title, o.uri);
        }

        // the badge belongs to the title it qualifies, so it follows the title's text; the
        // state alone closes the row
        const head = document.createElement("div");
        head.className = "ks-landing-row-head";
        head.appendChild(title);

        if (o.badge) {
            head.appendChild(this._chip(o.badge, o.badgeTone || "primary"));
        }

        body.appendChild(head);

        if (o.teaser) {
            body.appendChild(this._text("span", "ks-landing-row-teaser", o.teaser));
        }

        if (o.meta) {
            body.appendChild(this._text("small", "ks-landing-row-meta", o.meta));
        }

        row.appendChild(body);

        if (o.state) {
            const trail = document.createElement("div");
            trail.className = "ks-landing-row-trail";
            trail.appendChild(this._chip(o.state, o.stateTone || "secondary"));
            row.appendChild(trail);
        }

        return row;
    }

    /**
     * Builds the caption dividing the kinds of a page.
     * @param {Object} o - The values: text.
     * @returns {HTMLElement} The caption.
     */
    caption(o) {
        return this._text("small", "ks-landing-caption", o.text || "");
    }

    /**
     * Builds a chip coloured by a tone.
     * @param {string} text - The label.
     * @param {string} tone - The tone (primary, info, success, ...).
     * @returns {HTMLElement} The chip.
     */
    _chip(text, tone) {
        return this._text("span", "ks-co-chip ks-co-tone-" + String(tone).replace(/[^a-z-]/gi, ""), text);
    }

    /**
     * Builds an element holding text.
     * @param {string} tag - The tag name.
     * @param {string} className - The classes.
     * @param {string} text - The text.
     * @returns {HTMLElement} The element.
     */
    _text(tag, className, text) {
        const element = document.createElement(tag);
        element.className = className;
        element.textContent = text;
        return element;
    }
};
