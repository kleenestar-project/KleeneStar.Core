![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Hierarchy Path Concept

The object tables of **KleeneStar** - issues, assets and the objects tab of an insight - can be drawn as a tree, and the reader chooses which tree. The data model holds four relationships, and each answers a different question:

|Relationship      |Stored in             |Answers
|------------------|----------------------|------------------------------------------------------------
|Class structure   |`Class.ParentId`      |In which folder or topic area is a class filed?
|Inheritance       |`Class.InheritedId`   |Which classes specialize a common base?
|Object hierarchy  |`Object.ParentId`     |What does a project break down into?
|Object links      |`ObjectRelation`      |What blocks, references or replaces what?

A **hierarchy path** combines them. It is a chain of **levels**; each level holds one or more **rules** - the relationships it nests by, merged - and an optional WQL filter. A level goes one step down; a rule's switch *all depths* unfolds its whole tree within the level. The Quickhierarchy chip of the table's quickbar picks a path, its entry *None* returns to the flat list, and a dialog manages the user's own paths. The table itself stays the same table: columns, sorting, search and quickfilters work as before.

The risk of such a feature is that nobody understands it. The answer is the presets: most readers only ever pick one of four built-in paths, and the first of them is the tree the tables always drew. The path editor is for those who need more, and it reads the whole path back as a sentence while it is edited.

## Presets

Presets are built in, not stored (`WebHierarchy/HierarchyPathPresets`). They cannot be edited or removed.

|Id               |Levels (every rule with *all depths*)          |Shows
|-----------------|-----------------------------------------------|---------------------------------------------
|`hp_parent`      |object hierarchy                               |objects below their parent (the default)
|`hp_folders`     |class structure → object hierarchy             |the objects inside the folder tree of their classes
|`hp_inheritance` |inheritance → object hierarchy                 |the objects below their classes, classes below their base
|`hp_dependencies`|link (`blocks`, outgoing)                      |blocking chains unfolded from their head

The chip starts on `hp_parent` (`ControlQuickbarArrangeItem.Default`); the reader's choice, including *None*, is kept per bar in the browser. A table request without `h` is the flat list.

## Semantics

**Rows.** A row shows a class or an object. A class row carries the name in the first visible column and the class icon; it has no menu, no link and no inline edit, and its id is `class:{id}`. The same record may appear below several rows - an object linked from two others - because a row is a place in the tree, not the record.

**Levels.** A level goes **one step** down: two levels of class structure show the top folders and the classes filed directly in them, not the whole folder tree. A rule's switch *all depths* (`recursive`) unfolds its whole tree within the level instead - the folder tree, the derived classes, the sub-objects, a chain of links. Level *n+1* is applied below **every** row level *n* produced, including the rows a rule nested within level *n*. Within a level the rows of all rules are merged; a row appears once per parent. A row a level finds nothing below is carried on to the next level: with *class structure → inheritance → object hierarchy*, a class without derived classes still shows its objects. (A base class that has derived classes hands the next level to them; to show its own objects as well, put *object hierarchy* beside *inheritance* in the same level.)

**Rules** (`WebHierarchy/Rules`):

|Rule              |At the root                                        |Below a class                                  |Below an object
|------------------|---------------------------------------------------|-----------------------------------------------|---------------
|Class structure   |classes without a parent                           |the classes filed in it                        |nothing
|Inheritance       |classes deriving from none                         |the classes derived from it                    |nothing
|Object hierarchy  |objects without a parent in the table              |the objects of the class (with *all depths*: nested within the class)|its sub-objects
|Object link       |the heads of the link chains among the table's objects|the objects of the class holding such a link|the objects it links to

With *all depths* every rule nests on from the rows it yields: the folders inside a folder, the classes derived from a derived class, the sub-objects of a sub-object, the links of a linked object.

- *Below a class* is the bridge from class levels to object levels: the object rules take the objects **of** that class. A sub-object of another class is shown in its own class, not a second time below its parent.
- A link rule takes relation types (none means every type), a direction (`outgoing`: what the object links to; `incoming`: what links to it) and the switch *follow the chain* (`recursive`), which follows the chain within the level. Only relations between objects count (`RelationSystem.Object`); obsolete ones are history, not structure. A linked object outside the table - another kind, another workspace - is read through `ObjectManager`, so security levels and read grants apply; what the caller may not read is left out.
- At the root a link rule shows each chain once, from its head; objects that only reach each other in a ring are all heads, so none disappears.

**Level filter.** A level's WQL is compiled for objects and for classes (`WqlFilter.Compile<Object>`, `<Class>`); it narrows the rows of its kind and leaves the other kind alone, so `Summary ~ "server"` on a mixed level does not remove the classes. A refused row stays only as **context** of an accepted row below it. An object a level filter refused is left out on purpose; it is not added back at the end.

**Table filters.** The search, the WQL of the advanced search and the quickfilters decide the table's **matches** among the objects of its lifecycle scope (active or, with the archived chip, archived). A row stays when it is a match or holds one below it; an object kept only for the path down to a match is marked as context (`Context = true`, drawn dimmed). Class rows that hold no match are dropped - unless the path has no object rule, which shows the classes themselves. Linked records hang below kept rows whatever the table filters say: they are attached information. A match the path reaches nowhere is added at the end as a row of its own, so no result disappears.

**Order.** Classes come first, by name; objects follow in the order of the table (the requested column, else the most recently updated first) at every level.

**Bounds.** A branch ends where it would return to a record already on its path, and at depth 64 (`HierarchyBuildContext.MaxDepth`). A response holds at most 5000 rows (`DefaultBudget`); a larger tree is cut. Paging counts root rows, as before.

## Storage and permissions

A user-defined path is a `HierarchyPath` row: name, `ViewKey` (`issues`, `assets`, `insight`), `ContextKey` (the workspace key, or the insight id), `Levels` (the JSON document `HierarchyPathDefinition` reads, `{ levels: [{ rules: [{ key, relationTypes, direction, recursive }], wql }] }`), `OwnerId`, `SharedWith`, `Ordinal`. Its option id is `hp_custom_{id}`.

- **Share with.** `SharedWith` is a list of account and group ids (JSON column). A path is offered to its owner and to everyone the list names in its view and context: an account directly, a group through its members, and the built-in group *Signed-in users* (`Group.AuthenticatedId`, implicit membership) to every account. An empty list keeps the path to its owner. Nobody signed in is offered no user path. The question is answered by `HierarchyPathSupport.Principals` (the account, its groups, the signed-in and the anonymous group) and `IsVisibleTo`; the dialog's picker lists, under the headings *People* and *Groups*, the active accounts except the caller with their portrait (else their initials on their accent colour, drawn round) and the active groups with the group icon (signed-in users first, the anonymous group left out) (`/api/1/hierarchypaths/principals`; the headings travel as the selection items' `group`). On save `HierarchyPathSupport.Recipients` keeps known accounts and groups once each and drops the owner and the anonymous group. The migration `HierarchyPathSharedWith` turned the former flag *Visible to everyone* into a share with the signed-in users.
- Only the owner edits or removes a path (`/api/1/hierarchypaths`: `GET ?id`, `POST`, `PUT ?id`, `DELETE ?id`, the latter answering the removed id; nobody signed in defines nothing, the chip then offers no *New…*). Sharing grants reading the definition, nothing more.
- A path names no records, only rules, relation types and filters, so it grants nothing: the rows are read through the same managers as the flat table.
- The check before storing (`HierarchyPathSupport.Validate`): a name; one to six levels; one to eight rules per level; known rules; existing relation types; a filter that compiles for objects or classes; no class rule below a level that yields objects only.
- Paths are excluded from workspace transfer (per-user view configuration).

## Extension

The rules are an extension point (`IHierarchyRule`, collected by `HierarchyRuleManager` through WebExpress's `PluginTypeCatalog`): every **public sealed** implementation with a public parameterless constructor. A rule declares what it yields, whether it applies below objects and whether it follows links (which gives it the link settings in the editor), and expands one row - or the root - through `HierarchyBuildContext`, which reads in bulk, caches per build and admits every row against cycles, depth and budget. A stored path naming a rule no plugin offers any more keeps it in its document and leaves it out of the tree.

## Wiring

- `RestApiObjectKindTable`: `?arrange` answers the chip's options (`HierarchyPathSupport.Arrange`); `h` builds the tree (`HierarchyPathBuilder`) over `RetrieveClasses` (the classes of the kind in the workspace and of the listed objects, with the folders and bases above them) and the lifecycle scope. `PathContext` names the context (the insight table overrides both).
- The chip: `WebHierarchy/HierarchyPathChip`, added to the issue, asset and insight-objects bars. Its menu has a search field, lists the paths under the sections the options name (*Built-in*, *My paths*, *Shared with me*; `HierarchyPathSupport.Options`) and carries a star per path; starred paths are listed first under *Starred* (kept by the browser with the arrangement of the bar). Only the list scrolls: the search field and the last entry stay in place. That entry, *Manage hierarchies…* (the item's `ManageAction`), opens the managing dialog (`HierarchyPathModalFragment`, a page dialog `modal-hierarchypaths` on those pages) on `WWW/HierarchyPaths/Index` with `?view=&context=`, and with `id=` of the active path when it is the caller's own. `id=new` creates a path at once.
- The managing dialog (`HierarchyPathManageFragment`) is a master-detail view: the caller's own paths of the view on the master side (`/api/1/hierarchypaths/list`; a path shared with somebody carries the people icon), each with a *…* menu offering *Delete* behind a confirmation (`WWW/HierarchyPaths/Delete`, opened in the page's form dialog; a delete form in a dialog shows only the prolog its load answers, so the endpoint answers `mode=delete` with the framework's general question, without naming the path). The detail side loads `WWW/HierarchyPaths/Edit`, whose form has the tabs *General* (name), *Levels* (the editor) and *Sharing* (*Share with*); the sentence reading the path stands above the tab bar, in sight on every tab. A button above the list (or `id=new`) creates a path at once (`POST /api/1/hierarchypaths?placeholder=true`: the name *New hierarchy path*, numbered from 2 when taken among the owner's paths of the view, nested by parent, shared with nobody), lists it and opens it. There is no Save button: every change saves itself (a text field once it is left, a choice at once, gathered for 400 ms; a change made during a save is saved after it; only a form whose payload differs from the one it loaded or last saved is saved, so the load the form announces as a change saves nothing; a change is saved by the form it was made in, even when leaving a field by clicking another path swapped the detail side), through the form's own controller, so validation and refusals show in the form; the form's success banner is hidden. A status in the dialog's footer, beside *Close*, says *Saving…*, *All changes saved* or *Not saved*. The controller `Assets/js/kleenestar.core.hierarchy.path.manage.js` reloads the list after a save or a removal (the REST list keeps its selection across a reload; a path opened before the list holds it, a new one, is marked once the list's items arrived), clears the detail side when its path was removed, and lets every quickbar of the page reload its hierarchy options (`reloadArrange("hierarchy", id)`), switching to a saved path; a bar on which the saved path already was the active one re-queries its records (`ArrangeRegistry.refresh("hierarchy")`), since choosing the same option again changes nothing. The removal is recognised by the saved form itself - a form in delete mode posting to the dialog's own endpoint - because the page's form dialog keeps only the classes beginning with `wx` when it takes a form in. The page dialog copies the children of the element its selector names, so the controller host sits inside the wrapper `.ks-hierarchypath-manage`.
- The editor: `WebControl/HierarchyPathInput` and `Assets/js/kleenestar.core.hierarchy.path.js`, a plain input posting the levels as JSON.

## Worked examples

**The project manager** keeps projects in folders by department, specializes the class *Project* into *Construction project* and *IT project*, breaks each project into work packages and wants to see what blocks what:

1. Class structure, *all depths* - the department folders.
2. Inheritance, *all depths* - *Project* with its specializations below.
3. Object hierarchy, *all depths* - the projects of each class with their work packages.
4. Object link: `blocks`, outgoing, *follow the chain* - below every work package the chain it holds up.

**The architect** wants the servers of the asset table with what depends on them:

1. Object hierarchy with the filter `Summary ~ "server"` - the servers.
2. Object link: `references`, incoming - below every server the objects that reference it.

The filter sits on the first level because a level filter narrows every row of its level, the linked ones included: on the link level it would leave only the referencing objects that are servers themselves.
