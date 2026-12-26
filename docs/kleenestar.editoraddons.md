![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Editor Add-ons

The WYSIWYG editor every document, blog entry and description is written in is the framework's (`ControlDataModalEditor`, `TypeEditTextFormat.Wysiwyg`). It offers a registry of **add-ons** - `webexpress.webui.EditorAddOns` - blocks and inline elements an author picks from the add-on library (`{{` or the puzzle button in the toolbar), configures in a property dialog and places in the text. The framework ships generic ones (box, styled line, ...). KleeneStar adds the ones a knowledge base and a service desk ask for, in the category *KleeneStar*.

| Add-on | Type | What it shows |
|--------|------|---------------|
| `ks-object` *Object reference* | inline | An issue, asset or page by its key: icon, key, title as a link, current state. A key the reader cannot open reads as struck through, *not found or not visible to you*. |
| `ks-list` *Object list* | block | A live list of the objects a filter selects - workspace key, class name, object type, open/done, assigned to the reader, an optional WQL condition, a maximum - with state chips and "n more". |
| `ks-count` *Key figure* | block | The number of objects the same filter selects, as a large figure with a caption. |
| `ks-attachments` *Attachment carousel* | block | The pictures attached to the object, oldest first, as a carousel; no picture has to stand in the text (the framework's image carousel shows only the pictures laid into it). Property: the pace; *Automatic* (default) turns every 10 seconds and respects the reader's reduced motion, a chosen time turns regardless (the same holds for the framework's image carousel); alignment and width are the image carousel's, a block can stand left, centred, right or be flowed around by the text. Read from `/api/1/editor/media` (meta `kleenestar.editor.media`). |
| `ks-children` *Child pages* | block | The pages directly below the page it stands on, by title. |
| `ks-related` *Related pages* | block | The pages that belong to the page it stands on, the most relevant first, under the title *Related pages*; how many is a property (default 5, at most 50). |
| `ks-news` *News* | block | The latest blog posts - of one workspace (key) or of all - exactly as the blog overview and the start page show them: teaser, pictures, labels, likes, comments, read marker, *show more posts*. |
| `ks-toc` *Table of contents* | block | Built from the headings of the document; in the reading view the entries link to anchors it gives the headings. The property *Number headings automatically* numbers the headings of the document and the entries (CSS counters only, the text is not changed); without it the list carries no numbers. *Heading levels* (1 to 6, default 6) limits the entries and the numbers, counted from the highest level used. `toc.js` adds both by replacing the framework's `toc` definition (unregister first: the registry reads the first entry of an id). |
| `ks-callout` *Notice* | container | A box the author writes into, as info, tip, warning or danger, with an optional title. |
| `ks-status` *Status label* | inline | A coloured label in the text - *In progress*, *Approved*. |

The framework migration delegates `ks-toc` and `ks-status` to WebExpress's `toc` and `status` definitions while preserving the identifiers in existing documents. The legacy `ks-callout` definition remains available because stored notices use `variant`, including `tip`, whereas the framework notice uses `tone`. New documents can use the framework definitions directly. The compatibility registrations do not rewrite persisted content.

## How an add-on lives

The document stores an add-on as a node `{ type: "addon", attrs: { name, data, inline, container } }` - its **name and its properties, nothing it displays**. The editor and the reading view (`ControlContent`, client side) both draw it anew through the add-on's `renderer`, and a controller registered for the rendered element (`webexpress.webui.Controller.registerClass`) brings it to life. So a list in a page is as current as the issues it names, every time the page is opened, and a saved document never carries a stale copy of somebody else's data.

The application definitions live in `Assets/js/editor/addons/` - written like the framework's own add-ons: `common.js` (the helpers singleton `kleenestar.core.EditorAddons`), then one file per add-on with its registration and its control (`object.js` `kleenestar.core.ObjectAddonCtrl`, `list.js` `ListAddonCtrl`, `count.js` `CountAddonCtrl`, `news.js` `NewsAddonCtrl`, `children.js` `ChildrenAddonCtrl`, `related.js` `RelatedAddonCtrl`, `legacy.js` the `ks-toc`/`ks-status` delegations, `callout.js`) - included on every page of the application with the client translations it is labelled with (`IncludeEditorAddonsScript`: `Assets/js/i18n/en.js`, `de.js`, keys `kleenestar.core:editor.addon.*`) - every page, because documents are edited in dialogs and read in panes on pages that are no object page, and an add-on the registry does not know is drawn as nothing. The looks are in `kleenestar.css` under *editor add-ons*.

## Where the data comes from

`/api/1/editor/objects` (`WWW/Api/_1_/Editor/Objects.cs`), whose address every page names in `<meta name="kleenestar.editor.objects">` (`EditorAddonMetaFragment`), because a script cannot know the application's base path:

- `?key=SD-12` - one object;
- `?parent=<key or id>` - the documents below it (`EditorObjectQuery.Children`);
- `?related=<key or id>&max=` - the documents related to it, the most relevant first (`EditorRelatedPages.Find`, default `EditorRelatedPages.DefaultMax`, 5);
- `?workspace=&class=&kind=&state=open|done&mine=1&wql=&max=` - a filter (`EditorObjectQuery.Run`).

Every read goes through `ObjectManager`, so **the answer is the reader's**: permissions and security levels narrow it, the same list in the same document shows different objects to different readers, and a reference to a classified record is answered as not found rather than described.

Workspace, class, kind and assignee are columns and narrow the query. The **state** (read from the workflow's status category, as the boards do) and a **WQL** condition cannot - the state is a value row, and a WQL operator such as `~` does not translate to SQL - so they are applied to the rows as they are read, newest first, page by page, bounded by `EditorObjectQuery.ScanLimit` (2000). Beyond that the total is a lower bound, reported as `truncated` and shown as `≥`. A WQL condition that does not parse is refused with 400 and the parser's reason, translated; the list shows it in place of its rows, so the author learns why it stays empty. Blank or `any` as kind means every kind (not `ObjectKind.Normalize`, which reads blank as the default kind).

*News* is not drawn by KleeneStar at all: its controller builds the blog overview's own `webexpress.webapp.FeedCtrl` over `/api/1/blogs/feed` (all workspaces) or `/api/1/blogs/{workspacekey}/feed` (address in `<meta name="kleenestar.editor.news">`). A feed normally takes its data service from a `wx-service` island the server writes into its host; the editor's widget sanitizer lets no such element through, so the controller puts the descriptor the island would have carried where the service registry keeps parsed islands (`host._wxServiceDescriptors`) and constructs the feed itself.

*Related pages* weighs every active document connected to the page and lists the heaviest (`WebRestApi/EditorRelatedPages`): a page it references with `ks-object` (5), a page a relation joins to it in either direction (5), a page referencing it (4), its parent and the pages beside it below the same parent (2 each), and every label the two share (1 each, compared without case). Equal weight is ordered by the order of the references in the page, then by title. The page itself and its children (what `ks-children` lists) are left out, as are other kinds and archived pages. References and relations reach any workspace; referencing pages, the tree and the labels are read in the workspace of the page, bounded by `EditorObjectQuery.ScanLimit`. Every candidate is read through `ObjectManager`, so the list is the reader's. `UnitTestEditorRelatedPages`.

*Child pages* and *Related pages* need to know which page they stand on: the detail pages name the object in `<meta name="kleenestar.object">`, the edit routes carry the key in the address; on a page not yet saved it says so.

## Traps the implementation handles

- **The controller registry removes the class it adopted an element by.** A widget styled by its registration class loses its looks the moment it comes to life. Every widget therefore carries two classes: `ks-addon-*` for the stylesheet and `wx-kleenestar-addon-*` for the registry. The same holds for the framework's own hosts: the reading view's `wx-webui-content` is gone once adopted - it marks its host `wx-content` instead.
- **The reading view keeps the author's spaces** (`white-space: pre-wrap`), and that inherits into a widget: a line break between two list items in the content of a widget is a blank line on the page. A widget is therefore built from elements (`build` of the add-on, helper `el` in `common.js`), never from a string of markup, and the add-on roots reset `white-space: normal`.
- **The reading view builds the document detached** and inserts it in one piece, and the registry adopts a widget while it is still detached. The table of contents therefore waits until its element is connected before it looks for headings and for the document they belong to.
- **Only the add-on's properties are persisted.** A controller may rewrite the widget's inner markup freely: the editor reads an add-on back from its frame's name and data attributes, never from its body (verified: the saved state of a document with a live list carries only `{ name, data }`).
- **The reading view indents every list of the prose**, so the add-on lists name their host in the selector to take the indent back.
- **A notice's title is a property, not text**, so it is drawn from the `data-title` the reading block carries (`::before`); in the editor the frame's header names the add-on instead.
- **A notice is styled through `bodyClass`, not through the frame.** The framework puts `ks-addon-callout` on the editable body in the editor and on the reading block in the reading view, so the box is one rule. Its variant is a data attribute, which sits on the frame in the editor and on the block in the reading view - only the variant rules name both.

## Known limits

- The portal (a second application) does not include the add-ons; a portal page showing a description with an add-on draws it as nothing.
- The filter names a workspace by key and a class by name as typed text - the framework's property dialog knows text, number and fixed choices, not a lookup.
- The server-side preview delegates to `EditorState.ToPlainText`. Stored titles, text properties and child content contribute words; live object query results are not fetched during extraction.
