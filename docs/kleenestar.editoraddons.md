![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Editor Add-ons

The WYSIWYG editor every document, blog entry and description is written in is the framework's (`ControlDataModalEditor`, `TypeEditTextFormat.Wysiwyg`). It offers a registry of **add-ons** - `webexpress.webui.EditorAddOns` - blocks and inline elements an author picks from the add-on library (`{{` or the puzzle button in the toolbar), configures in a property dialog and places in the text. The framework ships generic ones (box, styled line, ...). KleeneStar adds the ones a knowledge base and a service desk ask for, in the category *KleeneStar*.

|Add-on                                 |Type      |What it shows
|---------------------------------------|----------|------------------------------------------
|`ks-object` *Object reference*         |inline    |An issue, asset or page, looked for by key or title: icon, key, title as a link, current state, and the opening of the description when the reader points at the title. [Pasting the link](#pasting-the-link-of-an-object) of an object creates one. A key the reader cannot open reads as struck through, *not found or not visible to you*.
|`ks-list` *Object list*                |block     |A live list of the objects a [WQL statement](#the-filter-of-an-add-on) selects, up to a maximum, with state chips and "n more". With *Columns* it is a table, with *Hierarchy* a tree, see [below](#columns-and-hierarchy-of-a-list), and as [tiles](#list-or-tiles) the objects stand side by side.
|`ks-count` *Key figure*                |block     |The number of objects a WQL statement selects, as a large figure with a caption.
|`ks-attachments` *Attachment carousel* |block     |The pictures attached to the object, oldest first, as a carousel; no picture has to stand in the text (the framework's image carousel shows only the pictures laid into it). Property: the pace; *Automatic* (default) turns every 10 seconds and respects the reader's reduced motion, a chosen time turns regardless (the same holds for the framework's image carousel); alignment and width are the image carousel's, a block can stand left, centred, right or be flowed around by the text. Read from `/api/1/editor/media` (meta `kleenestar.editor.media`).
|`ks-children` *Child pages*            |block     |The pages below the page it stands on, by title, each level indented. Properties: the depth (1 to 6, default 1) and the number of entries (default 50, at most 200); a note says when the list was cut.
|`ks-include` *Include page*            |block     |The content of a document or a blog post, looked for by key or title, see [below](#pages-within-pages).
|`ks-related` *Related pages*           |block     |The pages that belong to the page it stands on, the most relevant first, under the title *Related pages*; how many is a property (default 5, at most 50).
|`ks-history` *History*                 |block     |Changes of the page it stands on in one of three views: the last change with its author, a table of the changes (number, time, author, kind, and the comment where at least one change has one), or the contributors with the number of their changes and their last one. How many rows is a property (default 10, at most 100).
|`ks-labels` *Labels*                   |block     |The labels of the objects a WQL statement selects (default those of the page's workspace) with the number of objects, by name or the last used first. A click opens the search for the label within the same statement (`hasLabel`, see [search](kleenestar.search.md)).
|`ks-gantt` *Schedule*                  |block     |The objects a WQL statement selects as a read-only Gantt chart by day, week or month. Objects without dates are counted in a note.
|`ks-news` *News*                       |block     |The latest blog posts, all or those a WQL statement selects, exactly as the blog overview and the start page show them: teaser, pictures, labels, likes, comments, read marker, *show more posts*.
|`ks-toc` *Table of contents*           |block     |Built from the headings of the document; in the reading view the entries link to anchors it gives the headings. The property *Number headings automatically* numbers the headings of the document and the entries (CSS counters only, the text is not changed); without it the list carries no numbers. *Heading levels* (1 to 6, default 6) limits the entries and the numbers, counted from the highest level used. *Hide where another page shows this one as page content* (off by default) leaves the list out within `ks-include`, where the other page has contents of its own. `toc.js` adds the three by replacing the framework's `toc` definition (unregister first: the registry reads the first entry of an id).
|`ks-callout` *Notice*                  |container |A box the author writes into, as info, tip, warning or danger, with an optional title.
|`ks-status` *Status label*             |inline    |A coloured label in the text - *In progress*, *Approved*.
|`ks-pagebreak` *Page break*            |block     |What follows begins on a new page, see [below](#on-paper).
|`ks-orientation` *Page orientation*    |container |Its content stands on landscape pages, or on portrait ones, see [below](#on-paper).

Plugins add their own: `ks-calendar` *Calendar* shows the coming entries of a workspace calendar, or those a WQL statement selects, and belongs to `KleeneStar.Calendar` (`kleenestar.calendar.md`); `ks-diagram` *Diagram* draws with the editor of draw.io and belongs to the optional plugin `KleeneStar.Diagram`, which is installed as a package (`kleenestar.diagram.md`). Sections as tabs (`tabs`), columns beside each other and tables the reader can sort and filter are the framework's.

The framework migration delegates `ks-toc` and `ks-status` to WebExpress's `toc` and `status` definitions while preserving the identifiers in existing documents. The library offers the framework's names only; the old ones stay registered with a `parent`, which keeps them out of it. The legacy `ks-callout` definition remains available because stored notices use `variant`, including `tip`, whereas the framework notice uses `tone`. New documents can use the framework definitions directly. The compatibility registrations do not rewrite persisted content.

## How an add-on lives

The document stores an add-on as a node `{ type: "addon", attrs: { name, data, inline, container } }` - its **name and its properties, nothing it displays**. The editor and the reading view (`ControlContent`, client side) both draw it anew through the add-on's `renderer`, and a controller registered for the rendered element (`webexpress.webui.Controller.registerClass`) brings it to life. So a list in a page is as current as the issues it names, every time the page is opened, and a saved document never carries a stale copy of somebody else's data.

The application definitions live in `Assets/js/editor/addons/` - written like the framework's own add-ons: `common.js` (the helpers singleton `kleenestar.core.EditorAddons`), then one file per add-on with its registration and its control (`object.js` `kleenestar.core.ObjectAddonCtrl`, `list.js` `ListAddonCtrl`, `count.js` `CountAddonCtrl`, `news.js` `NewsAddonCtrl`, `children.js` `ChildrenAddonCtrl`, `related.js` `RelatedAddonCtrl`, `include.js` `IncludeAddonCtrl`, `history.js` `HistoryAddonCtrl`, `labels.js` `LabelsAddonCtrl`, `gantt.js` `GanttAddonCtrl`, `print.js` the page break and the orientation, `legacy.js` the `ks-toc`/`ks-status` delegations, `callout.js`; `missing.js` stands in for [add-ons without their plugin](#without-its-plugin)) - included on every page of the application with the client translations it is labelled with (`IncludeEditorAddonsScript`: `Assets/js/i18n/en.js`, `de.js`, keys `kleenestar.core:editor.addon.*`) - every page, because documents are edited in dialogs and read in panes on pages that are no object page, and an add-on the registry does not know is drawn as nothing. The looks are in `kleenestar.css` under *editor add-ons*, those the portal needs too in `kleenestar.addon.css`.

## Where the data comes from

`/api/1/editor/objects` (`WWW/Api/_1_/Editor/Objects.cs`), whose address every page names in `<meta name="kleenestar.editor.objects">` (`EditorAddonMetaFragment`), because a script cannot know the application's base path:

- `?key=SD-12` - one object;
- `?parent=<key or id>&depth=&max=` - the documents below it (`EditorObjectQuery.Children`);
- `?related=<key or id>&max=` - the documents related to it, the most relevant first (`EditorRelatedPages.Find`, default `EditorRelatedPages.DefaultMax`, 5);
- `?wql=&columns=&hierarchy=1&max=` - a filter (`EditorObjectQuery.Run`); `workspace`, `class`, `kind`, `state=open|done` and `mine=1` narrow it further for [documents written before](#the-filter-of-an-add-on). `newest=1` puts the objects created last first, whatever order the statement names.

With `tiles=1` the last three also tell what a [tile](#list-or-tiles) shows of an object.

The other add-ons read endpoints of their own beside it, named by a meta element each: `Include` (`kleenestar.editor.include`), `History` (`kleenestar.editor.history`), `Labels` (`kleenestar.editor.labels`) and `Plan` (`kleenestar.editor.plan`). What a setting can name is found at `Choices` (`kleenestar.editor.choices`), see [below](#settings-that-name-something). What they share - reading parameters, finding the page or the workspace, answering - is `WebRestApi/EditorAddonApi`, which a plugin's add-on uses too.

Every read goes through `ObjectManager`, so **the answer is the reader's**: permissions and security levels narrow it, the same list in the same document shows different objects to different readers, and a reference to a classified record is answered as not found rather than described.

The whole filter narrows in the database, and the total is the exact number of matches. The order of the statement is that of the list, without one the objects changed last come first; `take` and `skip` are not regarded, the maximum is a property of the add-on. A WQL statement that does not parse is refused with 400 and the parser's reason, translated; the list shows it in place of its rows, so the author learns why it stays empty.

*News* is not drawn by KleeneStar at all: its controller builds the blog overview's own `webexpress.webapp.FeedCtrl` over `/api/1/blogs/feed` (`?wql=` for the posts a statement selects; `/api/1/blogs/{workspacekey}/feed` for a document that names a workspace) (address in `<meta name="kleenestar.editor.news">`). A feed normally takes its data service from a `wx-service` island the server writes into its host; the editor's widget sanitizer lets no such element through, so the controller puts the descriptor the island would have carried where the service registry keeps parsed islands (`host._wxServiceDescriptors`) and constructs the feed itself.

*Related pages* weighs every active document connected to the page and lists the heaviest (`WebRestApi/EditorRelatedPages`): a page it references with `ks-object` (5), a page a relation joins to it in either direction (5), a page referencing it (4), its parent and the pages beside it below the same parent (2 each), and every label the two share (1 each, compared without case). Equal weight is ordered by the order of the references in the page, then by title. The page itself and its children (what `ks-children` lists) are left out, as are other kinds and archived pages. References and relations reach any workspace; referencing pages, the tree and the labels are read in the workspace of the page, bounded by `EditorRelatedPages.ScanLimit` (2000). Every candidate is read through `ObjectManager`, so the list is the reader's. `UnitTestEditorRelatedPages`.

*Child pages* and *Related pages* need to know which page they stand on: the detail pages name the object in `<meta name="kleenestar.object">`, the edit routes carry the key in the address; on a page not yet saved it says so.

## The filter of an add-on

Which objects an add-on shows is one setting, *Filter (WQL)*, stored as `wql`. It is the prompt of the search (`webexpress.webapp.WqlPromptCtrl` over `/api/1/objects/wql`, address in `<meta name="kleenestar.editor.wql">`) with its completion, its check while typing and its history: `Workspace.Key = "SD" and Kind = "issue" and isOpen() and Assignee = currentUser()`. `isOpen()` and `isDone()` read the category of the state (see [search](kleenestar.search.md)). `kleenestar.core.EditorAddons.filterProperty(hint)` defines the setting, for a plugin's add-on too; the hint says what an empty filter means. A new add-on starts without a filter.

|Add-on        |Without a filter
|--------------|--------------------------------------------
|`ks-list`     |every object
|`ks-count`    |every object
|`ks-gantt`    |every object
|`ks-labels`   |the labels of the page's workspace
|`ks-news`     |the posts of all workspaces, always the newest first
|`ks-calendar` |the calendar of the page's workspace

**Documents written before.** Add-ons used to store `workspace`, `class`, `kind`, `state` and `mine` beside a condition. They show what they showed: the settings are still sent and still narrow. When an author opens the settings of such an add-on, the dialog shows them as one statement (`upgradeFilter`, called through the framework's `upgrade` of a definition), and saving stores that statement alone. WQL's `=` searches a text as a phrase and not as the whole value: `Workspace.Key = "KB"` also finds a workspace `KBX`.

## Settings that name something

A setting that names something else of the application is never typed: the author searches it and picks a result. `kleenestar.core.EditorAddons.lookup(name, of, label, placeholder, options)` defines such a setting, for a plugin's add-on too; it is a property of the type `search` of the framework (`docs/js/editor.md`, *Add-on properties*). The placeholder says what it means that nothing is chosen, such as *None: a plain list*.

`GET /api/1/editor/choices?of=&q=&value=` (`WebRestApi/EditorChoices`) answers at most 50 entries, of which the menu shows the first 25; the search finds the others.

|`of`     |Finds                                                                                                               |The document stores
|---------|--------------------------------------------------------------------------------------------------------------------|---------------------
|`object` |Active objects by key or title. Without a search the ones the author opened last, then the ones changed last.       |the key
|`page`   |The same among documents and blog posts, without spreadsheets and without the page the add-on stands on (`object`). |the key
|`column` |The properties of an object, then the fields of the classes whose objects `wql` selects, inherited ones included; without a statement, and while it selects nothing, those of all classes. Several can be chosen, in the order the list shows them. |the names, separated by commas

- The documents store what they stored when keys and names were typed, so older ones need no conversion, and templates, imports and help pages write them as before.
- What is chosen already (`value`) is named in every answer. A key that no longer exists, or that the author may not see, is not: the dialog shows it as it is written and keeps it, so saving the settings never loses it.
- Everything is narrowed to the author, objects by `ObjectManager`, the others by `ContentVisibility`.
- The menu asks anew whenever it opens, so the columns follow a filter changed a moment before.

A WQL condition, titles and captions are still written.

## Columns and hierarchy of a list

*Columns* names what the list shows beside the title, chosen from a search, at most 12 (`WebRestApi/EditorObjectColumns`): `Key`, `Class`, `Workspace`, `Assignee`, `Creator`, `Created`, `Updated`, `State`, or a field of the classes by its name, compared without case. The properties win over a field of the same name. The names are what the document stores. A column names the fields of all classes in the list, so records of different classes share it. This is how a page shows the properties of others: they are fields of a class, not a table in a text.

- A name no property and no field answers to - the field was renamed or removed - keeps its column, marked as unknown, so its author sees it.
- A password gives nothing away, not even that there is one; attachments and avatars are not shown either. A field value the reader may not read (`FieldReadValuesPermission`) is empty, as if there were none.
- A reference shows the titles of its targets as links; a target the reader may not open is left out.
- A list without columns, which every list saved before is, looks as it always did.

*Hierarchy* (off by default) arranges the objects as the dashboard widget `kleenestar_objects` does, through the same `ObjectWidgetTree`: children below their parents, in the order of the statement. A parent the filter did not select is shown muted and does not count. Both answer the same order and number for the same filter (`UnitTestEditorObjectQuery`). Without it the list stays ordered by the last change.

## List or tiles

`ks-list`, `ks-children`, `ks-related`, `ks-news` and `ks-calendar` have the setting *View* (`layout`): `list`, the default and what every document saved before shows, or `tiles`. The tiles stand side by side, as many as fit the width, and the whole tile leads to the page of its object.

|Add-on        |What its tile shows beside icon and title
|--------------|--------------------------------------------
|`ks-list`     |picture, key, opening of the description, state, workspace and last change; with *Columns* the chosen columns in place of all but the picture, without those that are empty
|`ks-children` |picture, opening of the page, workspace and last change
|`ks-related`  |the same
|`ks-news`     |picture, opening of the post, date, author and workspace; the newest first, with a button for the next ones (50 at most)
|`ks-calendar` |the leaf of the day in place of the icon, *today* or *tomorrow*, time and place

- **Picture**: the first one of the description that has an address (`EditorObjectTile`). As soon as one tile has a picture, all of them have a place for it; one without, or whose picture cannot be loaded, shows the icon of its class on a tinted surface. Without any picture there is no such place.
- **Tree**: a tile is not indented. One below another names its parent (*Below …*), and a parent the filter did not select has no tile of its own.
- Likes, comments, labels and the read marker of a post are shown in the list of `ks-news` alone.

A plugin's add-on offers the setting through three members of `kleenestar.core.EditorAddons`: `layoutProperty()` among its properties, `layoutAttributes(data)` on its element, and `tiles(items, describe)` where `showsTiles(element)` says so. `describe` answers what a tile shows beside the title; `leaf(date, today)` is the emblem of a tile about a day.

## Child pages

The depth is read level by level through `ObjectManager` (`EditorObjectQuery.Children`). A page the reader may not see is left out with everything below it, so its place in the tree does not show. The number of entries counts all levels, in the order of the tree.

## Pasting the link of an object

The address of an object's page - copied with the browser's *Copy link* or from the address bar, or a link dropped into the text - becomes a `ks-object` in every editor of the core. `object.js` registers an editor plugin of the framework (`EditorPlugins`, `onTransfer`) that asks `kleenestar.core.EditorAddons.keyOf(text)`: the text has to be nothing but the address, on this installation (its own origin or the one the page was opened under), and end with the key. The addresses the detail pages begin with stand in `<meta name="kleenestar.editor.pages">`, one per object kind (`IObjectKind.DetailUri`), so the kinds of plugins count too. Nothing is asked of the server before the reference stands; one undo takes it away.

An address stays an address where it is meant as one: pasted onto selected text it links the text, in code it is text, and with a query or a fragment it leads to something within the page.

**Where the reference cannot be drawn** - the portal, the PDF, a mail, a line of plain text - the key stands in its place (`WebControl/ObjectReferences`), as a link where the reader may open the object. `ProseText.ToPlainText` and `ToNodes` do this themselves; whoever hands a stored document to a page outside the core or to the PDF calls `ObjectReferences.ToLinks`. The title is never told there. `UnitTestObjectReferences`, `editor.addon.test.mjs`.

## Pages within pages

`ks-include` reads the content anew for every reader (`WebRestApi/EditorInclude`), so it is as current as the page it comes from and shows nobody more than that page does. The author picks the page from a search. A key that is unknown and one the reader may not open are answered alike, like `ks-object`. A form or a spreadsheet has no text to include and is only linked, as is an empty page.

The reading view draws the content, so the add-ons in it come to life. Each included page names itself on its element (`data-ks-page`), and an add-on in it - child pages, history, another include - is about that page (`currentObject`). An include sends the pages around it; the server refuses a page that is already among them, the page itself included, and the fourth level (`EditorInclude.MaxDepth` 3). In both cases a link with the reason stands in its place. The included headings are left out of the contents and the numbering of the outer page.

## History, labels and schedule

- **History** (`WebRestApi/EditorObjectHistory`) reads the commits of the page without their values: who, when and what kind of change, never what a field was. All three views need the permission to read the history; without it the endpoint answers 404 and the add-on says that it is not available.
- **Labels** (`WebRestApi/ObjectLabels`) counts only active objects the reader may read. A label that stands on hidden objects alone does not appear. Spellings that differ in case are one label.
- **Schedule** (`WebRestApi/EditorObjectPlan`) uses the framework's Gantt chart and the tasks and links of the kind's Gantt view (`RestApiObjectKindGantt.Tasks`, `Links`), at most 200 bars. Dates the reader may not read count as missing.

## On paper

The PDF export of an object (`WebReport/Formats/PdfObjectExportFormat`) keeps the headings, paragraphs, lists, tables and columns of a document. An add-on that means something on paper is an `IPdfPlugin` of WebExpress, a `public sealed` class whose `[Name]` is the name of the add-on (`PageBreakPdfAddon`, `OrientationPdfAddon`); one without, but with a stored picture or formula, is [that picture or its LaTeX](#without-its-plugin), and any other block shows its content.

`ks-pagebreak` begins a page; several in a row leave no empty one. `ks-orientation` turns the pages of its content alone, and what follows returns to the orientation of the document. Within a table, a column, a list or a notice it has no page of its own and does nothing. In the browser's own print both work through `break-after` and named pages. The reading view shows nothing of either; the editor marks them.

## Without its plugin

An add-on whose plugin is removed or not active stays in the document with its settings, but nobody registers it, and the framework draws it as nothing. One that keeps its picture as a file of the installation is shown by that picture instead (`missing.js`, `kleenestar.core.MissingAddons`), in the reading view and in the editor, and in the PDF (`PicturePdfAddon`, which reads attachments only, each as visible as its object). One that keeps a formula is shown by its LaTeX in the same places (`missing.js`; `WrittenFormulas` in the PDF), also within a sentence. The core names no plugin for this; a plugin's block add-on takes part by the names of its settings:

|Setting|Meaning
|-------|-------------------------------------------------------------------------------------------
|`image`|The path of the picture, an address that works without the plugin (an attachment). Another host is never asked.
|`alt`  |The alternative text
|`width`|The share of the line in percent: 20 to 95 in steps of five, or 100. The page knows no other and fills the line then. Blank for the natural size, two pixels of the file for each of the page
|`align`|`left`, `center` or `right`; `wrap-left` or `wrap-right` for the side with the text flowing around it. In the PDF no text flows around it, it keeps its side

A formula, as a block or within the text:

|Setting|Meaning
|-------|-------------------------------------------------------------------------------------------
|`latex`|The formula as LaTeX, shown as it was written. An add-on with an `image` is shown by that
|`align`|`left`, `center` or `right`, for a block
|`tag`  |The number beside a block, without its brackets

The portal embeds `common.js`, `missing.js` and `kleenestar.addon.css` (`IncludeEditorAddons`) and shows the same there. A plugin whose add-on is to be drawn in the portal as well names both applications, as KleeneStar.Math does; without that it is shown there as if its plugin were missing.

A picture that was deleted or may not be seen reads *The picture is not available*; the PDF leaves it out. The document is not changed: saving it without the plugin keeps the add-on, and with the plugin it is itself again.

## Traps the implementation handles

- **The controller registry removes the class it adopted an element by.** A widget styled by its registration class loses its looks the moment it comes to life. Every widget therefore carries two classes: `ks-addon-*` for the stylesheet and `wx-kleenestar-addon-*` for the registry. The same holds for the framework's own hosts: the reading view's `wx-webui-content` is gone once adopted - it marks its host `wx-content` instead.
- **The reading view keeps the author's spaces** (`white-space: pre-wrap`), and that inherits into a widget: a line break between two list items in the content of a widget is a blank line on the page. A widget is therefore built from elements (`build` of the add-on, helper `el` in `common.js`), never from a string of markup, and the add-on roots reset `white-space: normal`.
- **The reading view builds the document detached** and inserts it in one piece, and the registry adopts a widget while it is still detached. The table of contents therefore waits until its element is connected before it looks for headings and for the document they belong to.
- **Only the add-on's properties are persisted.** A controller may rewrite the widget's inner markup freely: the editor reads an add-on back from its frame's name and data attributes, never from its body (verified: the saved state of a document with a live list carries only `{ name, data }`).
- **The reading view indents every list of the prose**, so the add-on lists name their host in the selector to take the indent back.
- **A notice's title is a property, not text**, so it is drawn from the `data-title` the reading block carries (`::before`); in the editor the frame's header names the add-on instead.
- **A notice is styled through `bodyClass`, not through the frame.** The framework puts `ks-addon-callout` on the editable body in the editor and on the reading block in the reading view, so the box is one rule. Its variant is a data attribute, which sits on the frame in the editor and on the block in the reading view - only the variant rules name both.

## Known limits

- The portal (a second application) does not include the add-ons of the core; a portal page showing a description with one draws it as nothing, except an object reference, which is told by its key. Add-ons of plugins are shown as described in [Without its plugin](#without-its-plugin).
- Searching the settings needs a WebExpress package whose property dialog knows the type `search`. With an older one of the same version the settings are plain text fields, which take the key or the name.
- The live content of an add-on (lists, tiles, labels, schedules, included pages) is not part of the PDF; its place is empty there.
- The server-side preview delegates to `EditorState.ToPlainText`. Stored titles, text properties and child content contribute words; live object query results are not fetched during extraction.
