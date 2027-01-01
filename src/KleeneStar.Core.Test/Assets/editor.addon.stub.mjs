import { readFileSync } from "node:fs";
import { runInNewContext } from "node:vm";

/**
 * A node of the document the add-ons are drawn into: as much of the DOM as they use.
 */
class Node {
    parentElement = null;

    /**
     * Gets the text of the node and everything in it.
     */
    get textContent() {
        return this.data ?? this.childNodes.map((x) => x.textContent).join("");
    }
}

/**
 * A text node.
 */
class TextNode extends Node {
    /**
     * Constructor
     * @param {string} data - The text.
     */
    constructor(data) {
        super();
        this.data = data;
    }
}

/**
 * An element.
 */
class Element extends Node {
    childNodes = [];
    attributes = {};
    style = {};
    listeners = {};

    /**
     * Constructor
     * @param {string} tag - The tag name.
     */
    constructor(tag) {
        super();
        this.tag = tag;
        this.dataset = new Proxy({}, {
            get: (_, name) => this.attributes["data-" + String(name).replace(/[A-Z]/g, (x) => "-" + x.toLowerCase())],
            set: (_, name, value) => {
                this.attributes["data-" + name.replace(/[A-Z]/g, (x) => "-" + x.toLowerCase())] = String(value);
                return true;
            }
        });
        this.classList = {
            contains: (name) => this.classes.includes(name),
            add: (name) => this.classList.toggle(name, true),
            toggle: (name, force) => {
                const rest = this.classes.filter((x) => x !== name);
                this.attributes.class = (force ?? rest.length === this.classes.length ? [...rest, name] : rest).join(" ");
            }
        };
    }

    get classes() {
        return (this.attributes.class || "").split(" ").filter(Boolean);
    }

    get children() {
        return this.childNodes.filter((x) => x instanceof Element);
    }

    setAttribute(name, value) {
        this.attributes[name] = String(value);
    }

    getAttribute(name) {
        return this.attributes[name] ?? null;
    }

    removeAttribute(name) {
        delete this.attributes[name];
    }

    addEventListener(name, listener) {
        this.listeners[name] = listener;
    }

    focus() {
        this.focused = true;
    }

    appendChild(node) {
        node.parentElement = this;
        this.childNodes.push(node);

        return node;
    }

    remove() {
        this.parentElement.childNodes = this.parentElement.childNodes.filter((x) => x !== this);
        this.parentElement = null;
    }

    replaceChildren(...nodes) {
        this.childNodes = [];
        nodes.forEach((x) => this.appendChild(x instanceof Node ? x : new TextNode(String(x))));
    }

    /**
     * Checks a simple selector: a tag, classes and attributes.
     */
    matches(selector) {
        return selector.split(",").some((part) => {
            const [, tag, rest] = part.trim().match(/^([a-z0-9]*)(.*)$/);

            return (!tag || tag === this.tag)
                && [...rest.replace(/\[[^\]]*\]/g, "").matchAll(/\.([\w-]+)/g)].every(([, name]) => this.classes.includes(name))
                && [...rest.matchAll(/\[([\w-]+)(?:="([^"]*)")?\]/g)].every(([, name, value]) => name in this.attributes && (value === undefined || this.attributes[name] === value));
        });
    }

    closest(selector) {
        return this.matches(selector) ? this : this.parentElement?.closest(selector) ?? null;
    }

    querySelectorAll(selector) {
        return this.children.flatMap((x) => [...(x.matches(selector) ? [x] : []), ...x.querySelectorAll(selector)]);
    }

    querySelector(selector) {
        return this.querySelectorAll(selector)[0] ?? null;
    }
}

/** The scripts of the core. */
export const CORE = new URL("../../KleeneStar.Core/Assets/js/", import.meta.url);

/**
 * Loads the editor add-ons of the core as a page does, against endpoints that answer from memory.
 * @param {object} [options] - What the page is.
 * @param {string} [options.language="en"] - The language of the texts.
 * @param {string|null} [options.page="page-1"] - The object the page shows, null for a new one.
 * @param {(uri: URL) => object} [options.answer] - Answers a request ({ status, ...data }).
 * @param {object} [options.framework] - The add-ons the framework registered before, by name.
 * @param {Array<URL>} [options.scripts] - Further scripts, after those of the core.
 * @returns {object} The page: registered add-ons, controllers, plugins, requests and helpers.
 */
export function load({ language = "en", page = "page-1", answer = () => ({}), framework = {}, scripts = [] } = {}) {
    const addons = new Map(Object.entries(framework));
    const controllers = {};
    const plugins = new Map();
    const texts = {};
    const requests = [];
    const head = new Element("head");
    const body = new Element("body");
    const observers = [];
    const missing = new Set();

    /** Builds an element for a test. */
    const element = (tag, attributes = {}, ...children) => {
        const node = new Element(tag);

        Object.entries(attributes).forEach(([name, value]) => node.setAttribute(name, value));
        children.forEach((x) => node.appendChild(typeof x === "string" ? new TextNode(x) : x));

        return node;
    };

    for (const name of ["editor.objects", "editor.media", "editor.news", "editor.include", "editor.history", "editor.labels", "editor.plan", "editor.choices", "editor.wql", "calendar.upcoming"]) {
        head.appendChild(element("meta", { name: "kleenestar." + name, content: "https://ks.example/api/" + name }));
    }

    head.appendChild(element("meta", { name: "kleenestar.editor.pages", content: "https://ks.example/kleenestar/issue/ https://ks.example/kleenestar/document/" }));

    if (page) {
        head.appendChild(element("meta", { name: "kleenestar.object", content: page }));
    }

    const webexpress = {
        webui: {
            Ctrl: class {
                constructor(node) {
                    this._element = node;
                }

                destroy() {
                    this._element = null;
                }
            },
            Controller: { registerClass: (name, type) => { controllers[name] = type; } },
            EditorAddOns: { register: (name, definition) => addons.set(name, definition), unregister: (name) => addons.delete(name), get: (name) => addons.get(name) },
            EditorPlugins: { register: (name, position, definition) => plugins.set(name, definition) },
            EditorModel: { node: (type, children, attrs) => ({ type, children, attrs }) },
            I18N: {
                register: (lang, plugin, entries) => {
                    if (lang === language) {
                        Object.entries(entries).forEach(([key, value]) => { texts[plugin + ":" + key] = value; });
                    }
                },
                translate: (key) => {
                    // the texts of the framework are not loaded here
                    if (key.startsWith("kleenestar.") && !(key in texts)) {
                        missing.add(key);
                    }

                    return texts[key] ?? key;
                }
            },
            IconSet: { resolve: (name) => "icon-" + name },
            ContentCtrl: class {
                constructor(host) {
                    this.host = host;
                    this.host.content = this;
                }

                get value() {
                    return this.document;
                }

                set value(document) {
                    this.document = document;
                    this.host.replaceChildren(...(result.content || []));
                }

                destroy() {
                    this.destroyed = true;
                }
            }
        },
        webapp: {
            GanttCtrl: class {
                constructor(host) {
                    host.gantt = this;
                    this.state = host._wxState;
                }
            }
        }
    };
    const context = {
        webexpress, Node, console, URLSearchParams, URL,
        MutationObserver: class {
            constructor(callback) {
                this.callback = callback;
            }

            observe() {
                observers.push(this.callback);
            }
        },
        location: { pathname: "/kleenestar/new", origin: "https://intranet.example" },
        document: {
            documentElement: body,
            createElement: (tag) => new Element(tag),
            createTextNode: (text) => new TextNode(text),
            querySelector: (selector) => head.querySelector(selector),
            querySelectorAll: (selector) => [...head.querySelectorAll(selector), ...body.querySelectorAll(selector)]
        },
        fetch: async (address) => {
            const uri = new URL(address);

            requests.push(uri);

            const { status = 200, ...data } = answer(uri);

            return { ok: status < 400, status, json: async () => data };
        }
    };

    context.window = context;

    const include = readFileSync(new URL("../../KleeneStar.Core/WebInclude/IncludeEditorAddonsScript.cs", import.meta.url), "utf8");
    const files = [...include.matchAll(/\[Asset\("\/assets\/js\/([^"]+)"\)\]/g)].map((x) => new URL(x[1], CORE));

    [...files, ...scripts].forEach((file) => runInNewContext(readFileSync(file, "utf8"), context, { filename: file.pathname }));

    const result = {
        addons, controllers, plugins, requests, missing, texts, files, element, body,

        /** Tells the scripts watching the page that its body has changed. */
        changed: () => observers.forEach((x) => x()),

        /** Returns the key of the object an address leads to. */
        keyOf: (text) => context.kleenestar.core.EditorAddons.keyOf(text),

        /** What the reading view draws of a document, for a test that looks into it. */
        content: null,

        /**
         * Draws an add-on the way the reading view does and waits for its content.
         * @param {string} name - The name of the add-on.
         * @param {object} [data] - Its settings.
         * @param {Element} [parent] - The element it stands in.
         * @returns {Promise<Element>} The element of the add-on; its controller is in "ctrl".
         */
        async draw(name, data = {}, parent = element("div")) {
            const node = parent.appendChild(addons.get(name).build(data));
            const adopted = node.classes.find((x) => controllers[x]);

            if (adopted) {
                node.classList.toggle(adopted, false);
                node.ctrl = new controllers[adopted](node);
                // the answer, its body and the drawing follow each other
                await new Promise((resolve) => setTimeout(resolve, 0));
            }

            return node;
        }
    };

    return result;
}
