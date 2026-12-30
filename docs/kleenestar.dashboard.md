![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Dashboard Widgets Concept

A dashboard is a board of columns holding widgets. It appears in two places: as the dashboard tab of a workspace overview (issues, assets; `RestApiObjectKindDashboard`, persisted as `KindDashboard`) and as the dashboard tab of an insight (`/api/1/insights/{insightid}/view`, persisted as `DashboardColumn`/`Widget`; see `kleenestar.insight.md`). Both boards start **empty**: a board nobody has arranged has no columns, and the first widget added creates the first column. The board's framework control (`ControlDataDashboard`, WebExpress) handles columns, drag and drop, the settings dialog and saving; this document is about the widgets.

## Places, not pages

A board stands for a **place**, and every widget on it computes within that place:

|Board                        |Workspaces                                  |Objects
|-----------------------------|--------------------------------------------|----------------------------------------------
|Dashboard tab of an overview |the overview's workspace                    |the objects of the overview's kind
|Dashboard tab of an insight  |every active workspace the reader may read  |the objects the insight's query selects

The place is described by `DashboardWidgetContext` (workspaces, kind, insight, reader, settings). `Objects(wql, out error)` builds the object query of a widget: the widget's WQL expression, narrowed to the board's workspaces, kind and insight, archived objects left out, newest change first when the expression names no `order by`, or by relevance when it searches a text (`~ "server"`, see [search](kleenestar.search.md)). Reads go through `ObjectManager`, so class permissions and security levels apply as everywhere else; a widget reading something other than objects (polls, appointments) reads it in `Workspaces` through its own manager and its own read check. `ObjectsOfKind(kind)` reads another kind in the same workspaces (the news widget reads blog posts on the issue board).

## Dashboard search and quickfilters

The dashboard shows the standard object search and quickbar above the board as soon as it contains a widget whose type declares `FiltersObjects`. The workspace dashboards share their kind's Kanban quickfilters, and the insight dashboard shares the insight's board quickfilters. Each tab holds its own selection.

The wiring is the framework's: `DashboardFragmentBase` binds the board to its search with `BindSearch` and to the quickbar of the tab with `BindQuickbar`, as the tables do. The framework board keeps the query, hands it to every widget renderer as its third argument and draws the widgets registered as `queryable` again when it changes; it marks itself `wx-dashboard-queryable` while it holds one, which shows the query surface. A widget type that declares `FiltersObjects` on the server is therefore registered with `queryable: true` on the client and passes the query on (`kleenestar.core.DashboardWidget.render(container, data, query)`); `UnitTestDashboardWidgets` checks that the two agree.

A widget request can carry `search`, `wql` and `filters` alongside its type, settings and offset. The query combines the active search and chips with the widget's stored filter before counting, grouping or paging. Changing the query starts paged widgets on the first page. Widget types that declare `FiltersObjects` use the context's object query methods to apply the dashboard query.

- A plain term means what it means on the Kanban board (`ObjectKindBoardFilter.Matches`: key, summary or description). A WQL search is parsed like a widget's filter and answered with the same translated reason when it is invalid; only its filter counts, an `order by` is left out, since the widget orders what it shows.
- The chips apply to the board's own objects only. `ObjectsOfKind(kind, out error)` narrows another kind by the search alone: the chips and the filters defined for the board's view speak of its kind, and would empty the news widget on the issue board as soon as one is active.

## The catalog

Widget types are an extension point in the usual form: `IDashboardWidget` items, **public sealed** with a public parameterless constructor, collected by `DashboardWidgetManager` (`CoreHub.DashboardWidgetManager`, a `PluginTypeCatalog<IDashboardWidget>`). A plugin contributes widgets by declaring them; they come and go with the plugin. An item has

- `Key` - the client type id the board stores and the registry is keyed by, compared without case;
- `Order` - its place in the add menu (core 10-1000, plugins 200 and up);
- `Load(context)` - the content, or `null` for a widget the client draws from its settings alone (the note).

The add menu of both boards lists exactly the catalog (`DashboardWidgetApi.AvailableWidgets`). The framework's sample widgets (`widget_info`, `widget_bignumber`, `widget_progress`, `widget_list`, `widget_chart`) are no longer offered; boards that stored them keep showing them as the framework draws them.

## Content

The client asks for the content of a widget with a `POST` of `{ "type": "…", "params": { … } }` to the **board's own address**. The endpoint checks the reader as for the `GET` (the tab must belong to the board, the insight must be readable), builds the context and lets `DashboardWidgetApi.Load` call the widget. A widget that throws is logged and answers *The widget could not be loaded.* in its card; one widget never takes the board down. Not found is answered for an unknown widget type or board.

The answer (`DashboardWidgetData`, camel case, empty members left out) has one of four shapes, which the client draws alike for every widget (`Assets/js/kleenestar.core.dashboard.widget.js`, singleton `kleenestar.core.DashboardWidget`):

|Shape      |Members                                         |Drawn as
|-----------|------------------------------------------------|------------------------------------------------
|`list`     |`items` (title, uri, icon, meta, teaser, date, dateStyle, badge, tone), `empty`, `more`, `paging` |entries with a state chip, a pager below
|`number`   |`value` (formatted), `label`                    |one large figure
|`bars`     |`segments` (label, value, tone), `total`, `empty` |one bar per group, measured against the largest
|`progress` |`segments`, `total`, `label`, `empty`           |a stacked bar with legend (`ks-co-bar`)

`error` replaces the content - for example the reason a WQL filter does not parse. Texts are translated on the server; a `date` travels as UTC and is written by the client in the reader's language (`relative`: *3 days ago*). Tones are the overview's (`ks-co-tone-*`); a status chip takes the tone of its status category (`ObjectBoardProjection.CategoryColorCss`). The board renders every widget again whenever its layout changes, so the client keeps each answer for a minute per widget and settings; changing the settings asks anew.

## The widgets

|Key                            |Plugin     |Content                                                        |Settings
|-------------------------------|-----------|---------------------------------------------------------------|-------------------------
|`kleenestar_objects`           |core       |list of the objects a WQL filter selects, with state; paged    |`wql`, `limit` (10, ≤ 50)
|`kleenestar_count`             |core       |number of objects a WQL filter selects                         |`wql`, `label`
|`kleenestar_breakdown`         |core       |bars by status, status category, class, assignee or workspace; groups past the limit summed as *Other* |`wql`, `groupBy`, `limit` (8, ≤ 20)
|`kleenestar_progress`          |core       |stacked bar by status category, share done; objects without workflow left out |`wql`
|`kleenestar_assigned`          |core       |open (not done) objects assigned to the reader                 |`wql`, `limit`
|`kleenestar_news`              |core       |latest blog posts of the workspaces, author, opening lines; paged |`limit` (5, ≤ 20), `teaser`
|`kleenestar_reported`          |core       |open objects the reader created; paged                         |`wql`, `limit`
|`kleenestar_watched`           |core       |objects the reader watches; paged                              |`wql`, `limit`
|`kleenestar_approvals`         |core       |objects whose approval waits for the reader; paged             |`wql`, `limit`
|`kleenestar_object`            |core       |one object by key, with state and opening (editor `ks-object`) |`key`
|`kleenestar_children`          |core       |objects directly below an object (`ks-children`); paged        |`key`, `limit`
|`kleenestar_related`           |core       |related pages of a page (`ks-related`); paged                  |`key`, `limit` (5)
|`widget_kleenestar_note`       |core       |free text in a tone (client only)                              |`text`, `tone`
|`kleenestar_poll_running`      |polls      |running polls, next deadline first, whether the reader voted   |`limit` (5), `unvoted`
|`kleenestar_calendar_upcoming` |calendar   |coming appointments and dated objects, today/tomorrow marked   |`days` (14, ≤ 90), `limit` (8)

**Paging.** A list longer than its `limit` answers `paging` (`offset`, `limit`, `total`) and the client draws one quiet line below it: `‹ 11–20 / 133 ›`. The arrows ask for the neighbouring page with `"offset"` in the body (`DashboardWidgetContext.Offset`, not a setting); `PageOffset` moves a page past the end back to the last one, and the client takes the offset of the answer. The page is kept with the widget on the client until the page is left; changing the settings starts over at the first page. The lists of objects and the news are paged; the polls and the calendar show their first entries only. The pager also jumps to the first and last page.

**Columns.** The lists of objects (objects, *My work*, reported, watched, approvals, children, related) are drawn as a table: the title and the columns the settings choose (`col_key`, `col_class`, `col_workspace`, `col_assignee`, `col_creator`, `col_created`, `col_updated`, `col_state`; key, last change and state unless switched off). The server answers `columns` and, per item, `cells` in the same order (`ObjectWidgetColumns`). The object reference stays a single entry.

**Hierarchy.** The object list can arrange its entries by the object hierarchy (`hierarchy`, off by default, `ObjectWidgetTree`): every object below its parent, siblings in the order of the first selected object of their branch. A parent the filter did not select stands muted above its children; only selected objects are counted and paged, and a page repeats the ancestors of its entries. The tree is built from at most 2,000 objects.

The widgets about a key read through `ObjectManager` in any workspace the reader may open, not only the board's.

The breakdown and the progress count at most 2,000 objects; the state of an object is its workflow field's value, read in bulk per widget (`ObjectWidgetStates`).

## Adding a widget

1. A `public sealed` class implementing `IDashboardWidget` in the plugin, answering one of the shapes.
2. A client registration in the plugin's `Assets/js/widgets/<plugin>.js`: `webexpress.webui.DashboardWidgets.register(key, { title, description, icon, settings, render })` whose `render` calls `kleenestar.core.DashboardWidget.render(container, data)`. Settings are the framework's field types (text, number, select, checkbox, color); every value is stored as text in the widget's params.
3. An unscoped `IInclude` naming the plugin's client translations and the widget file (the widgets must be registered before the board is built).
4. Server texts in the plugin's `Internationalization/en|de`, client texts in `Assets/js/i18n/en.js|de.js`.

Tests construct `DashboardWidgetContext` directly; `Link` replaces the address of an object's page, which a fixture cannot build (`UnitTestDashboardWidgets`, `UnitTestRunningPollsWidget`, `UnitTestUpcomingAppointmentsWidget`).
