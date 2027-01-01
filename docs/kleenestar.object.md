![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Object Management Concept

Object management in **KleeneStar** forms the central foundation for structured, traceable, and scalable data management. An object represents a concrete instance of a class and corresponds to an individual record, such as an incident, a document, or any business entity. Objects are always assigned to a workspace and inherit its structural, security-related, and organizational constraints.

An object aggregates business data values, relationships to other objects, and accompanying metadata such as comments, versioning, file attachments, or audit information. This combination enables a holistic view of the data context and supports both operational and analytical requirements.

The object management is fully implemented server-side, multi-tenant, and audit-proof. The lifecycle of an object in **KleeneStar** essentially consists of the states "active" and "archived". Within the active state, however, an object can traverse various status values controlled by the workflow of the associated class. This workflow defines states, transitions, validation rules, and the business logic linked to them. This makes it possible to model and automate complex processes.

Interaction with objects takes place via dynamically generated forms that ensure consistent, validated, and role-based data entry and presentation. The form logic takes into account both the structure of the class and the current object configuration and workflow state. In addition, a REST API, automations and webhooks are available to integrate external systems and enable automated processes.

The object model in **KleeneStar** combines semantic modeling at the class level with operational data management at the instance level. It thereby creates a robust, rule-based system that ensures both business consistency and technical extensibility.

## Lifecycle and States

Object management in **KleeneStar** is based on a dual lifecycle model that considers both administrative and business aspects. The administrative lifecycle of an object comprises the states "active" and "archived", while the business progression is controlled by the workflow associated with the class.

An object in the "active" state is productively usable and passes through the status values defined in the workflow within this framework, such as "Open", "In Progress", or "Closed". These status values reflect the business dynamics of the object and enable regular operations as well as defined state transitions. The workflow allows flexible modeling of processes without altering the overarching lifecycle.

If an object is no longer needed actively, it can be archived together with its sub-objects and restored later ([hierarchy](kleenestar.hierarchy.md), *operations*). An archived object leaves the lists and widgets that show active work; all data and relationships are retained. An archived object can still be changed; write protection for a single object is planned, not implemented. The objects of an archived [workspace](kleenestar.workspace.md) are read-only.

Additionally, an object can be permanently deleted. This step can be performed from either the active or archived state and is irreversible. The deletion is executed immediately.

The following state diagram illustrates this model and shows the possible transitions between lifecycle states as well as the embedding of the business status logic within the active area:

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                            KleeneStar Object State Diagram                           ║
╠══════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                      ║
║                               ┌───────────────────┐                                  ║
║                               │     archive       │                                  ║
║                      new  ╔════════╗         ┌────▼─────┐                            ║
║                        ───► active ║         │ archived │                            ║
║                           ╚══════▲═╝         └─┬──────┬─┘                            ║
║                             │    │   restore   │      │                              ║
║                             │    └─────────────┘      │                              ║
║                             │                         │                              ║
║                             │      ╔═════════╗        │                              ║
║                             └──────► deleted ◄────────┘                              ║
║                                    ╚═════════╝                                       ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

## Data Model

The object data model is a central component of the **KleeneStar** Core Data Models and forms the basis for structured management of business content. Each object is an instance of exactly one class and inherits its field definitions, ensuring a consistent and typed data structure.

The concrete values of an object are stored in so-called `Value` instances. These provide the link between an object and a specific field of its class and enable the storage and validation of data content. Relationships between individual objects (such as links, references, or hierarchies) are represented via `Link` instances, which define both the direction and the type of relationship.

To improve traceability and documentation, objects can be enriched with additional metadata. These include comments (`Comment`) for content explanations, commits (`Commit`) for the change history, and attachments (`Attachment`) for files. These modular extensions make the data model not only transparent and auditable, but also flexible and extensible for complex application scenarios.

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                             KleeneStar Core Data Model                               ║
╠══════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                      ║
║                         ┌────────────────┬────────────────────────────────┐          ║
║                         │ *              │ *                              │          ║
║                   ┌─────▼────┐     ┌─────▼────┐      ┌──────┐ 1           │          ║
║                   │ Workflow │     │ Priority │      │ Form ├───┐         │          ║
║                   └─────┬────┘     └─────┬────┘      └───┬──┘   │         │          ║
║                         │ *              │ *             │ *    │         │          ║
║                         └────────────────┼───────────────┘      │         │          ║
║                                          │                      │         │          ║
║                                          │ 1                    │ *       │          ║
║          ┌───────────┐ *           * ┌───▼───┐ 1          * ┌───▼───┐ 0,1 │          ║
║          │ Workspace ├───────────────► Class ◄──────────────┤ Field ├─────┘          ║
║          └─────┬─────┘               └───▲───┘              └─▲───▲─┘                ║
║                │ 1                       │ 1                  │ 1 │ 1                ║
║                └────────────────────┐    │              ┌─────┘   └──────┐           ║
║                                     │ *  │ *            │ *              │ *         ║
║    ┌─────────┐    ┌──────┐ *    2 ┌─▼────┴─┐ 1    * ┌───┴───┐        ┌───┴────┐      ║
║    │ Insight │    │ Link ├────────► Object ◄────────┤ Value │        │ Change │      ║
║    └────┬────┘    └──────┘        └─▲──▲──▲┘        └───────┘        └───┬────┘      ║
║         │ 1                       1 │  │ 1│ 1                            │ *         ║
║         │              ┌────────────┘  │  └──────────────┐    ┌──────────┘           ║
║         │ *            │ *             │ *               │ *  │ 1                    ║
║  ┌──────▼──────┐  ┌────┴────┐    ┌─────┴─────────┐     ┌─┴────▼─┐                    ║
║  │ InsightView │  │ Comment │    │ FileReference │     │ Commit │                    ║
║  └─────────────┘  └─────────┘    └───────────────┘     └────────┘                    ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Standard Fields

Every object in KleeneStar carries a set of built-in attributes that exist independently of its class, its workflow and its object kind. They are columns of the `Object` entity itself, whereas the business fields of a class are stored as `Value` rows (one per field). The standard attributes provide the common foundation for identification, navigation, search, security, auditing and lifecycle management across the platform.

The most visible standard fields are **Summary** and **Description**. The summary is the title of the object (required, at most 64 characters) and is used throughout lists, searches, dashboards, menus and link dialogs. The description is the main content of the object. Like every description in KleeneStar it is an editor document: the prose editor stores its JSON (`{"version":1,"doc":…}`), plain text and markup are derived through `ProseText`, and an untouched editor counts as empty although it is no empty string. Which surface edits it (prose editor, structured form, spreadsheet) is decided by the class's [renderer](kleenestar.renderer.md).

For identification every object has a database id (`RawId`, internal only), a globally unique identifier (`Id`) and a human-readable key (`Key`). The key is unique across all workspaces and is issued by `ObjectManager.NextObjectKey` as `{workspace key}-{number}` (for example `DEV-10000`). Asking for it takes it: `ModelHub.ReserveObjectKey` writes the number behind the highest one ever used into `IssuedObjectKey`, whose unique index gives requests asking at the same moment a key each. It is therefore asked for right before the object is added, and a number whose object was never stored stays unused. The key of a deleted object is never issued again, nor is one given up by an object moved to another workspace: that stays an alias of the object.

Each object belongs to exactly one workspace (`Workspace`) and is an instance of exactly one class (`Class`). The object kind (`Kind`) is not chosen per object: the `ObjectManager` stamps the kind of the class onto every add and update (see *Persistence*). The icon (`Icon`) is a copy written once at creation; the icon shown is always taken from the class (`ObjectIcon`).

The attribute `State` is the **archival state** (`Active` or `Archived`), not a workflow state. The workflow status of an object is not a standard attribute: it is the `Value` of a workflow field of its class, changed only by transitions (`IWorkflowManager.ExecuteTransition`), and a class may carry more than one such field.

For traceability each object records when it was created (`Created`) and last changed (`Updated`), together with the identities that did so (`Creator`, `Updater`). Both identity references are optional: an object written by the system or by nobody signed in carries no creator resp. updater (`Guid.Empty` is never stored). The complete change history is kept by the commits of the object (`kleenestar.commit.md`) and the audit log (`kleenestar.audit.md`); `Updated`/`Updater` only summarize its latest step.

Further standard attributes support the platform functions: the security level (`SecurityLevel`) narrows who may read the object, the portal flag (`PortalRestricted`) keeps a portal request to its participants, the parent (`Parent`) places the object in the object hierarchy (`kleenestar.hierarchy.md`), and the assignee (`Assignee`) names who works on it.

Other information about an object is kept in separate tables and not on the object row: field values (`Value`), relations (`ObjectRelation`), comments, file references, commits and changes, drafts (`ObjectDraft`), visits and favorite marks (`ObjectVisit.Favorite`), watchers, tags and shares. Objects carry **no permission grants** of their own: permissions are granted on class and workspace, and reads are narrowed by the security level and `ContentVisibility` (see *Permissions Model*).

|Attribute        |Type             |Description
|-----------------|-----------------|------------------------------------------------------------------------------------------------
|RawId            |int              |Internal database key (`[IndexIgnore]`).
|Id               |Guid             |Globally unique identifier of the object.
|Key              |string (≤ 64)    |Human-readable identifier `{workspace key}-{number}`, unique across all workspaces.
|Summary          |string (≤ 64)    |Title of the object used throughout the user interface; required.
|Description      |string           |Main content as editor document JSON; empty is `""`, never `null`.
|Kind             |string (≤ 64)    |Object kind key (`document`, `blog`, `issue`, `asset`, plugin kinds such as `appointment`, `poll`); always the kind of the class.
|Icon             |ImageIcon        |Copy of the class icon written at creation; not used for display.
|State            |WorkspaceState   |Archival state: `Active` or `Archived`.
|Workspace        |Workspace        |Workspace the object belongs to (`WorkspaceId`, required).
|Class            |Class            |Class defining the fields, forms, workflows, renderer and kind of the object (`ClassId`, required).
|SecurityLevel    |SecurityLevel    |Optional classification; one of the levels of the class. Without level the object is visible to everyone (`kleenestar.securitylevel.md`).
|PortalRestricted |bool             |Restricts a portal request to its requester and the identities it was shared with.
|Parent           |Object           |Optional parent in the object hierarchy (`ParentId`, restricting foreign key); `null` for a root object. An object with children cannot be removed (`HierarchyConflictException` before the `Deleted` commit, hidden children counted); a subtree is deleted recursively or dissolved (`kleenestar.hierarchy.md`).
|Creator          |Identity         |Identity that created the object (`CreatorId`); `null` when unknown or created by the system.
|Created          |DateTime         |Time of creation.
|Updater          |Identity         |Identity that performed the last modification (`UpdaterId`); `null` when unknown.
|Updated          |DateTime         |Time of the last modification.
|Assignee         |Identity         |Identity the object is assigned to (`AssigneeId`); `null` when unassigned.

#### Scrum planning (beside the object)

Sprint, rank and estimate are no standard attributes: they matter to the Scrum views of the issue kind only (backlog, sprint board and burndown of the issue overview - `IssueTabScrum…`, `ScrumBacklog`, `SprintManager` - and the Scrum tab of an insight), so the object row does not carry them.

- **Sprint and rank** live in the table `ObjectPlanning`, at most one row per object (unique on the object, removed with it). `SprintId` names the sprint the object is committed to, `null` the product backlog of its workspace; `Rank` is 1-based within the sprint or the backlog, `0` not ranked yet. An object without a row sits unranked in the backlog. The backlog of a workspace lists the issues plus the objects that have a row, so documents and blogs never fill it; a row of another kind arises only when an insight backlog, which takes whatever its query returns, plans one. Rows are read through `ISprintManager.GetPlanning` (once per workspace and reading request) and written by `MoveObjectToSprint`, which keeps the ranks of both groups dense. Deleting a sprint moves its objects behind the backlog; moving an object into another workspace moves it back to the backlog, because sprints belong to a workspace. Planning is no commit: the history shows no sprint moves (entries of the retired properties `sprint`, `sprintrank` and `storypoints` written before stay readable).
- **The estimate** is the value of the first active field of the type `Estimate` of the object's class, inherited fields included (`WebManager/ObjectEstimate`); it is written as a field change in the commit history. An object whose class has no such field carries no estimate (`null`), one with the field but no value counts as `0`. The Scrum views count in story points when at least one object of the group (sprint, backlog section, team member, velocity) has the field, otherwise they count objects: the backlog then shows neither points nor an estimate input, and sprint overview, burndown and capacity are in items (`RestApiScrumEstimate`, unit `points` or `items`).

The standard attributes are part of every object regardless of the configuration of its class. They are the baseline that search, reporting, security enforcement, auditing and integrations rely on. WQL addresses exactly these attributes: the parser resolves an attribute as a property path of `Object` (`Summary`, `Key`, `State`, also across references such as `Workspace.Key`), and KleeneStar adds the predicate `within("KEY")` for subtrees. The values of class fields, the workflow status included, are `Value` rows and no property of the object, so WQL cannot reach them; views that filter on them (boards, editor add-ons) narrow in memory.

### Persistence

The **class is the single source of the kind**: `Class.Kind` is chosen in the class add/edit/copy forms ("Object type"), and every object of the class carries that kind. The `ObjectManager` stamps the class kind onto `Object.Kind` on every add and update, and changing a class's kind re-stamps the existing objects of the class, so the kind overviews immediately reflect the change. The object-side copy exists purely for efficient querying (the kind overviews filter on the indexed `Object.Kind` column).

Both kinds are persisted as plain, lower-case string keys (defaulting to `issue`) rather than enums. This keeps the set of kinds **open**: add-ons may introduce further keys without touching the data layer, without a schema change, and without the ordinal-shift hazards of persisted enums. Unknown keys survive in the database, so content of an add-on kind outlives the add-on itself. The `ObjectKind` class in the model defines the well-known keys and the normalization rule (trim, lower-case, empty → `issue`).

### Extensibility (add-ons)

The UI-side counterpart of the persisted key is the `IObjectKind` descriptor (key, i18n label, icon, order, overview route, and the per-kind **detail route** `DetailUri(objectKey)` plus an optional **edit route** `EditUri(objectKey)`) registered in the `ObjectKindManager`. Because each kind now owns its own detail view (see *Object Detail View* below), `CoreHub.ObjectKindManager.ResolveDetailUri(object)` and `ResolveEditUri(object)` are the **single dispatch points** every object link uses to reach the view matching an object's kind; an unknown key (e.g. of an uninstalled add-on) falls back to the issue route. The core registers its three built-in kinds; an add-on introduces a new kind by:

1. implementing `IObjectKind` — including `DetailUri`/`EditUri` — as a **public sealed** class with a public parameterless constructor, which the `ObjectKindManager` finds in the plugin's assembly (no registration; `Register` stays for a kind that is no type),
2. contributing an overview page for the kind (a workspace-scoped page like `WWW/Documents/{workspacekey}`) and a detail page (an object-scoped page like `WWW/Document/{objectkey}`) that `DetailUri` returns,
3. deriving a sidebar link from `ObjectKindSidebarLinkFragment` and scoping it to the kind overviews and the per-kind detail pages,
4. contributing the kind's view fragments scoped to its overview and detail pages, and
5. where an object of the kind needs more than its fields (an appointment its time, a poll its options), offering a **public sealed** `IObjectKindCreator` (`WebContent`), through which a caller without a form, the MCP server, creates one: `Prepare` checks the arguments before anything is written and answers what completes the created object.

Because the sidebar links and views compose declaratively via Section/Scope attributes, no core code changes are needed. The catalog does not gate persistence — it is the lookup UI components use to resolve a key to its presentation. Registered kinds automatically appear as options in the "Object type" selection of the class forms.

### Navigation and favorites

Every per-kind detail page carries the **same sidebar as its kind overview** — the workspace header and icon, the kind links (Documents, Blogs, Issues), the workspace settings toolbar, and, for documents and blogs, the document tree resp. blog timeline — so navigation stays continuous when moving from the overview into an object. In that tree/timeline the entry of the currently displayed document (or post) is highlighted as **active** and the path down to it is expanded so it is on screen. The kinds thus stay switchable from everywhere. The issue overview is the workspace's content landing page; the former objects overview has been removed entirely (its `/objects/{workspacekey}` route no longer exists), and the organize dialog now lives under `/issues/{workspacekey}/organize`. Only the add-object wizard keeps its `/objects/add` route. Every identity can additionally **mark objects as favorites**: the favorite toggle lives in the object headline's more menu and in the issue overview's row menu, and favorite issues surface under the issue overview's "favorite" quickfilter. The favorite mark is stored per identity on the object visit row (`ObjectVisit.Favorite`), mirroring the combined favorite/recency design of the workspace bookmark. The per-kind menus of the header (*Documents*, *Blogs*, *Issues*, *Assets*; `RestApiObjectKindDropdown`) show the same favorite mark on every entry, like the workspace menu: the recently opened objects of the kind, then the favorites not opened recently, the favorites listed first under *Favorites*; the favorite mark toggles in the menu itself (`POST /api/1/objects/favorite` `{ id, favorite }`, read through `ObjectManager`, so an object the caller may not read is answered as unknown; nobody signed in sees no favorites).

### Known limitations

- The kind is class-wide by design: an object cannot override the kind of its class. To move a single object into another kind overview, move it to a class of that kind.
- The document and blog detail views show the title and the body of the record (plus a date/author line for posts), without the comment thread or the attachment area of the issue view. To capture a discussion on such an object, model it with a class of the issue kind. *Resolved since:* which surface the body is read and written through is no longer fixed per kind — the class's [renderer](kleenestar.renderer.md) decides between the prose editor and the structured mask of the class's forms, so a document with structured fields is a document class rendered as a form. *Resolved since:* the reading view behind an editing dialog is brought up to date — every object detail page reloads after a dialog has changed the record it shows (the structured edit mask, the prose editor's publish, the security-level and organize dialogs), the same way a workflow transition on the page already ends in a reload; `IncludeObjectRefreshScript` and `ObjectRefreshFragment` are the two halves, and a dialog that writes something else on the page is left alone.
- The document tree and blog timeline in the sidebars render the first 200 objects of their kind ("top 200") to keep the pages responsive; there is no paging within the trees yet.
- The document overview of a workspace shows its **home page**, a dedicated document referenced by `Workspace.HomeId` (`IWorkspaceManager.GetHome`, `EnsureHome`). It is the same for every reader. It is not part of the page tree, has no detail page (`/document/{key}` redirects to the overview) and takes no comments; the overview renders it with the like count. A caller with write permission on it edits it on the overview (*Edit home page*, prose editor with drafts and publishing). Its initial content is declared by the workspace template (see [workspace templates](kleenestar.workspacetemplate.md)).
- The issue overview filters and pages in memory (the favorite scope is a per-identity projection a WebIndex query cannot express); the advanced-search box only feeds the plain-text `q` filter — full WQL is not wired to this projection.

## Software Architecture

The class diagram of this chapter shows the design. The managers have the interfaces it names; the data types it draws as interfaces are plain entity classes of `KleeneStar.Model` in the code (`IClass` = `Class`, `IField` = `Field`, `IObject` = `Object`, `IPermissionsProfile` = `PermissionAssignment`, `IValue` = `Value`, `IWorkflowState` = `Status`, `IWorkspace` = `Workspace`).

The architecture of object management follows a modular and decoupled principle. The central control element is the `ObjectManager`, which is responsible for the entire lifecycle and access to all objects within a workspace. It manages object instances, provides a controlled interface for all interactions, and is closely integrated with the `ClassManager`, `FieldManager`, and `WorkflowManager`.

New objects are created exclusively through the `ObjectManager`. This process ensures that the object is correctly initialized, assigned to a class, and given an initial workflow status. For a reactive and loosely coupled architecture, the `ObjectManager` raises the .NET events `ObjectAdded`, `ObjectUpdated`, `ObjectRemoved` and `ObjectMoved`. Other system components can subscribe to these events to react to changes without being directly dependent on the manager.

The `ObjectManager` stores the objects and their values in the database, in one transaction per change; the history of the changes is kept as commits ([commit](kleenestar.commit.md)). Every read is narrowed to what the caller may see: by the grants on workspace and class, and by the security level of the object ([security level](kleenestar.securitylevel.md)).

Changes of field values, transitions and removals are recorded in the history of the object and in the audit log ([audit](kleenestar.audit.md)). Reads and permission checks are not recorded.

```
╔KleeneStar.Core═══════════════════════════════════════════════════════════════════════╗
║                                                                                      ║
║                              ┌────────────────────┐                                  ║
║                              │ <<Interface>>      │                                  ║
║                              │ IComponentManager  │                                  ║
║                              ├────────────────────┤                                  ║
║                              └────────Δ───────────┘                                  ║
║                                       ¦                                              ║
║                                       ¦                                              ║
║                     ┌─────────────────┴─────────────────────┐                        ║
║                     │ <<Interface>>                         │                        ║
║         ┌-----------┤ IObjectManager                        │                        ║
║         ¦           ├───────────────────────────────────────┤                        ║
║         ¦           │ ObjectCreated:Event                   │                        ║
║         ¦           │ ObjectUpdated:Event                   │                        ║
║         ¦           │ ObjectDeleted:Event                   │                        ║
║         ¦           │ ObjectTransitioned:Event              │                        ║
║         ¦           ├───────────────────────────────────────┤ 1                      ║
║         ¦           │ GetObject(key):IObject                ├───────┐                ║
║         ¦           │ GetObjects(query):IEnumerable<IObject>│       │                ║
║         ¦           │ CreateObject(class, values):IObject   │       │                ║
║         ¦           │ UpdateObject(key, values):IObject     │       │                ║
║         ¦           │ DeleteObject(key):void                │       │                ║
║         ¦           │ TransitionObject(key, transition):    │       │                ║
║         ¦           │   IObject                             │       │                ║
║         ¦           └───────────────────────────────────────┘       │                ║
║         ¦                                                           │                ║
║         ¦                                                           │                ║
║         ¦                            ┌───────────────┐              │                ║
║         ¦                            │ <<Interface>> │              │                ║
║         ¦                            │ IModel        │              │                ║
║         ¦                            ├───────────────┤              │                ║
║         ¦                            └───────Δ───────┘              │                ║
║         ¦                                    ¦                      │                ║
║         ¦                                    ¦                      │                ║
║         ¦               ┌────────────────────┴───────────────┐ *    │                ║
║         ¦               │ <<Interface>>                      ◄──────┘                ║
║         ¦               │ IObject                            │                       ║
║         ¦               ├────────────────────────────────────┤                       ║
║         ¦               │ Id:Guid                            │                       ║
║         ¦               │ Key:String                         │                       ║
║         ¦               │ Summary:String                     │                       ║
║         ¦               │ Description:String                 │                       ║
║         ¦               │ Class:IClass                       │                       ║
║         ¦               │ Workspace:IWorkspace               │                       ║
║         ¦               │ State:IWorkflowState               │ 1                     ║
║         ¦               │ Values:IEnumerable<IValue>         ├─────────┐             ║
║         ¦               │ Created:DateTime                   │         │             ║
║         ¦               │ Updated:DateTime                   │         │             ║
║         ¦               │ PermissionsProfiles:               │         │             ║
║         ¦               │   IEnumerable<IPermissionsProfile> │         │             ║
║         ¦               └──────────────────Δ─────────────────┘         │             ║
║         ¦                                  ¦                           │ *           ║
║         ¦                                  ¦                   ┌───────▼───────┐     ║
║         ¦                                  ¦                   │ <<Interface>> │     ║
║         ¦                                  ¦                   │ IValue        │     ║
║         ¦                                  ¦                   ├───────────────┤     ║
║         ¦                                  ¦                   │ Id:Guid       │     ║
║         ¦                                  ¦                   │ Field:IField  │     ║
║         ¦                                  ¦                   │ Value:Object  │     ║
║         ¦                                  ¦                   └───────────────┘     ║
║         ¦ create        ┌──────────────────┴─────────────────┐                       ║
║         └---------------► Object                             │                       ║
║                         ├────────────────────────────────────┤                       ║
║                         │ Id:Guid                            │                       ║
║                         │ Key:String                         │                       ║
║                         │ Summary:String                     │                       ║
║                         │ Description:String                 │                       ║
║                         │ Class:IClass                       │                       ║
║                         │ Workspace:IWorkspace               │                       ║
║                         │ State:IWorkflowState               │                       ║
║                         │ Values:IEnumerable<Value>          │                       ║
║                         │ Created:DateTime                   │                       ║
║                         │ Updated:DateTime                   │                       ║
║                         │ PermissionsProfiles:               │                       ║
║                         │   IEnumerable<IPermissionsProfile> │                       ║
║                         └────────────────────────────────────┘                       ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

The **KleeneStar**.Core model describes a modular, object-oriented architecture for managing structured data objects within a systematic and extensible framework. It is based on the principle of separation of concerns and clear definition of interfaces for key functions such as object management, data modeling, and access control.

At the center is the `IComponentManager` interface, which serves as the overarching management unit. Derived from it is `IObjectManager`, a specialized interface that provides all essential operations for object lifecycle management. These include creating, fetching, updating, deleting, and transitioning objects. Each change is announced by an event, such as `ObjectAdded` or `ObjectUpdated`.

Objects themselves are the entity `Object` of `KleeneStar.Model`. In addition to a unique key, they contain metadata such as class, workspace, and current state. The content data of an object is organized as `Value` rows, each representing a field and its value. An object carries no grants of its own; what narrows the access to a single object is its security level.

Beyond its class, every object carries a kind, a coarse subtype that decides how the object is presented and navigated. The kind partitions the objects of a workspace into content families with distinct overview experiences:

- **Document:** This kind is designed for structured knowledge organization and permanent documentation. Content is arranged in a hierarchical parent-child page tree, which is mirrored in the sidebar navigation, while the main panel opens with the designated home document. Typical use cases include internal wikis, standard operating procedures, manuals, and meeting notes.
- **Blog:** This kind handles time-sensitive updates, corporate communication, and chronological announcements. The sidebar displays a timeline sorted by year and month with the newest entries listed first, while the main panel serves a stream of the latest articles. Common examples are company news, product launch logs, and team updates.
- **Issue:** This kind manages active work items, task lifecycles, and operational workflows. It serves as the default behavior for unclassified objects and features dynamic, tabbed views including Kanban boards, Scrum backlogs, and lists that users can customize via templates. It is heavily used for tracking software bugs, customer incidents, and project tasks.
- **Asset:** This category represents digital files and binary resources uploaded from external sources, strictly distinguishing them from physical capital assets or financial asset management. Digital assets do not possess their own navigation structure but are instead attached to or embedded within documents, blogs, or issues to support them as reference materials. Examples include images, PDF documents, spreadsheets, and video clips.


## UI Concepts and Pages

The **KleeneStar** WebApp user interface translates the abstract data models and lifecycle rules of object management into a concrete and user-friendly application. The goal is to enable intuitive, efficient, and secure interaction with structured objects and their metadata.

The design follows the established UI patterns of the **KleeneStar** WebApp. This creates strong familiarity, easing onboarding and significantly shortening the learning curve. The planned UI mockups serve as visual drafts for later implementation. They define:

- navigation within the application,
- the arrangement of controls,
- the presentation of different system states.

They illustrate how users are guided through the application to perform common tasks, such as creating new objects, viewing and editing existing entries, performing workflow transitions, or deleting objects.

### Object Management - Object Search (Page)

The global search feature, accessible via the main navigation, is a central tool for fast and precise information retrieval. It enables full-text search across all objects and fields that are visible to the user according to their permissions. The search is workspace-wide, meaning it spans all workspaces to which the user has access, and delivers consolidated results independent of the currently open context. In addition, precise filter criteria such as class, status, priority, or assignee can be combined to further narrow down the results.

The search page offers an interactive interface where queries can be formulated directly and results are displayed immediately. The search syntax is based on WQL (WebExpress Query Language) and can be saved and reused if needed. The result list shows a compact overview of matches, including status and relevance, and allows direct navigation to the respective object detail.

The search supports both temporary filters (e.g., "Recently updated") and user-defined favorites, making frequently used queries quickly accessible. Actions such as "Edit", "Copy", or "Delete" are available directly from the result list, depending on the user’s permissions.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Search                                                                           │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Filter────────────────┐ ┌Search Content─────────────────────────────────────────────┐║
║│             [Search] │░│                                                           │║
║│ Filters:             │░│ WQL: [ Text~"vpn-gateway" and Assignee="Max Power"][Save] │║
║│ - All                │░│                                                           │║
║│ - Active             │░│ Summary                           | Status | Impact     + │║
║│ - Archived           │░│-----------------------------------|--------|--------------│║
║│ - My Objects         │░│ VPN connection disrupted          | Open   | High     […] │║
║│ - Created recently   │░│ ▼ VPN Access for new employee     | Done   | Medium    ¦  │║
║│ - Updated recently   │░│  - AD account created for new empl| Done  ┌────────────┴┐ │║
║│ - Viewed recently    │░│  - VPN credentials sent via email | Done  │ Edit        │ │║
║│                      │░│                                           │ Copy        │ │║
║│ Favorites:           │<│                                   ‹ Prev  │ Permissions │ │║
║│ - My Tasks           │<│                                           │ <section>   │ │║
║│ - New                │<│                                           ├─────────────┤ │║
║│ - In Progress        │░│                                           │ Delete      │ │║
║│ - Resolved           │░│                                           └─────────────┘ │║
║│                      │░│                                                           │║
║│ My Filters:          │░│                                                           │║
║│ - All Tasks          │░│                                                           │║
║│ - My Tasks           │░│                                                           │║
║├──────────────────────┤░│                                                           │║
║│ [+] | [Settings]  << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Object Overview (Page)

The object overview page is the central view for displaying objects of a specific class within a workspace. It provides a tabular or card-based list that can be searched, filtered, and sorted. Each object is displayed with its most important attributes. New objects can be created via the "+ Add Object" button. Context menus on each object provide direct access to actions such as editing, deleting, or performing workflow transitions.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk                                                                     │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workspace─────────────┐ ┌Object Content─────────────────────────────────────────────┐║
║│[Name]                │░│ Incident                                              […] │║
║│                      │░│ View Dashboard Scrum +                                    │║
║│      [Icon]          │░│ ────                                   [Table|Tile|Split] │║
║│                      │░│                                                  [Search] │║
║│           [ Search ] │░│ Summary                          | Status  | Impact     + │║
║│ Issue                │░│----------------------------------|---------|--------------│║
║│ ├─ Incident          │░│ VPN connection disrupted         | Open    | High     […] │║
║│ ├─ Problem           │░│ Outlook won't start              | Open    | Medium    ¦  │║
║│ └─ ServiceRequest    │░│ Printer on floor 3 offline       | Assigne┌────────────┴┐ │║
║│                      │░│ File upload fails                | In Prog│ Edit        │ │║
║│                      │░│ Remote desktop not reachable     | Open   │ Copy        │ │║
║│                      │<│ Password reset not possible      | Closed │ Permissions │ │║
║│                      │<│ Wi-Fi outage in conference room  | Open   │ <section>   │ │║
║│                      │<│ Teams notifications delayed      | Assigne├─────────────┤ │║
║│                      │░│ Scanner not sending PDFs         | Assigne│ Delete      │ │║
║│                      │░│ SharePoint access denied         | Open   └─────────────┘ │║
║│                      │░│ Software update blocks startup   | In Prog.| High     […] │║
║│                      │░│                                                           │║
║│                      │░│                                   ‹ Prev  1  2  3  Next › │║
║├──────────────────────┤░│                                                           │║
║│ [+] | [Settings]  << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Object Detail View (Page)

Each **kind** owns its own detail view, reached at a kind-specific route resolved through `CoreHub.ObjectKindManager.ResolveDetailUri` (see *Object Kinds*):

- **Issue** — `/issue/{objectKey}`: the full, form-driven work-item view described in the rest of this section and shown below.
- **Document** — `/document/{objectKey}` (reading) and `/document/{objectKey}/edit` (editing).
- **Blog** — `/blog/{objectKey}` (reading) and `/blog/{objectKey}/edit` (editing).

Opening any object link routes to the view matching that object's kind; requesting the wrong route for an object (e.g. a document under `/issue/…`) transparently redirects to the correct one.

The **issue** detail view is presented via a form defined in the form management for the respective object class. This view displays all fields and metadata of the object in a structured form and provides a comprehensive overview of the current state and context. The page is typically divided into sections to present different information areas such as attributes, linked objects, comments, attachments, and version history clearly.

Workflow transitions are prominently offered as actions, enabling the user to advance the process directly from the detail view. These actions are context-sensitive and may offer different options depending on the status and role.

A central component of the detail view is the comment area. Users can add new comments, reply to existing posts, and build a chronological communication history for the object. This supports transparent documentation of decisions, inquiries, and processing steps.

Handling attachments is also user-friendly: files can be dragged and dropped directly into the window, where they are automatically associated with the object and displayed in the "Attachments" section. This makes it easy to quickly add screenshots, documents, or other relevant files without needing separate upload steps. The upload control posts every file on its own to `/issue/{objectKey}/attachments`, whatever the kind of the object: this is the one page that carries the upload for all of them, and a page without it would answer a success and store nothing. An upload that fails is named under the control.

An attachment that is a **picture shows itself** in the list and on the tile instead of the file glyph. The lists read attachments without their payload, so a file is announced as a picture by its stored type or the extension of its name (`WebRestApi/AttachmentImage.IsAnnounced`; imported pictures are stored as `application/octet-stream`). The picture comes from `/attachments/preview?id={guid}` (`WWW/Attachments/Preview`), which reads the payload and serves it inline under the type its leading bytes declare (PNG, JPEG, GIF, WebP, BMP) - necessary because the server sends `nosniff`. Anything else, SVG included, is answered `404`, and the client falls back to the glyph. Visibility follows the object as for `/attachments/download` (`IAttachmentManager.ReachesCaller`). In addition a plugin can show a file to a reader who may not open the object, because it shows them the text the file stands in: a `public sealed` `WebPermission/IAttachmentAudience`, asked for the single file after the object refused. The customer portal does this for the pictures of a request (`PortalAttachmentAudience`); the download stays with the object. The browser keeps a preview privately for an hour. The original is shown scaled down, there is no server-side thumbnail; the pictures load lazily.

A click on a picture or a linked document of a text in the reading view opens WebExpress's **file preview** (`webexpress.webui.FilePreview`: pictures, PDF, DOCX and PPTX as their sheets and slides, CSV and XLSX as a read-only spreadsheet; the attachment lists open it too). In the editor it stays closed: a click selects the picture there, and the bubble menu offers its settings. The editor's link dialog offers the object's attachments first (`/api/1/editor/links?object=`); their address carries the file name as `name`, by which the preview tells the type, and a PDF points to `/attachments/preview`, which serves pictures and PDF files inline.

The **preview pane** (`WWW/Issue/{objectKey}/Preview`, the detail side of a list) carries its identity attributes itself (`ObjectPreviewPropertyFragment`). They are read-only except for the assignee: the pane shows the assignment row of the people card (`ObjectPropertyPeopleCardFragment.BuildAssignee`, `ControlDataAssignment`) with *assign to me*, *unassign* and the search for another assignee, written through `/api/1/assignee/{objectKey}` without reloading the pane.

An **asset carries a QR code** of the absolute address of its full reading view (`WebControl/ObjectQrCode`, drawn by the framework's `ControlBarcode` as SVG): beside the overview of the preview pane and as the card *QR code* at the end of the property column of `/asset/{objectKey}` (`AssetPropertyQrCodeCardFragment`), with the address beneath it. The code carries no data of the record; whoever scans it still passes the page guard and the security level. The address is built by `WebUri/PublicAddress` - on `WebExpress:ExternalUri` when configured, otherwise on the origin the reader's browser used - which also anchors the password reset and recovery links. Other kinds carry no code.

For the **document** and **blog** kinds the detail view is deliberately reduced to prose. The **reading view** presents the object's title (in the headline) and its rich-text body — a blog post additionally shows a date/author line — without the form-driven field structure, comment thread, or attachment area of the issue view. An **Edit** button in the headline opens the **editing view as a fullscreen modal** (hosted by the object's `/…/edit` route): a focused form for just the title and body that persists through the same object REST endpoint and, like the issue edit modal, closes automatically on a successful save, returning to the reading view. The document reading page keeps the workspace's document tree in the sidebar (blogs keep their timeline), so navigation within the kind is preserved while reading.

**Changes of other people while the page is open.** The page follows the data change channel and lays a commit of its object over the view (`kleenestar.core.object.refresh.js`). What the reader is working in is not replaced: the change waits until the focus has left it, and until a field edited in place is saved or cancelled. Beside that, the reader is told who changed the record: `ObjectRefreshFragment` writes the revision the page was rendered at (`kleenestar.object.revision`, the number of the head commit) and the address of `/api/1/objects/changes`; on an announcement `kleenestar.core.object.changes.js` asks that endpoint which commits came after the revision and hands the answer to WebExpress's popup notification control through `MessageQueue.dispatchLocal`. Each person gets one pinned warning (durability -1) with a warning triangle in front of the heading (`headingIcon`) and their picture: *{key} was updated! - The object was changed by {name}.* It stays until the reader closes it, a later change of the same person updates it (id per object and person), the reader's own commits raise none (also not from another tab), and a commit without an author is reported as an automatic change. The notices are not stored on the server and are gone with the page.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / INC-00123                                                         │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workspace─────────────┐ ┌Object Content────────────────────────────┬────────────────┐║
║│[Name]                │░│                                          │                │║
║│                      │░│ INC-00123: VPN connection disrupted  […] │   Status: Open▼│║
║│      [Icon]          │░│                                       ¦  │ Priority: High │║
║│                      │░│ Description: Users cann┌──────────────┴┐.│ Assignee: Max  │║
║│           [ Search ] │░│ Affected CI: vpn-gatewa│ Edit          │ │           Power│║
║│ Issue                │░│ ...                    │ Copy          │ │  Created: 2025 │║
║│ ├─ Incident          │░│                        │ Add Link      │ │           -01  │║
║│ ├─ Problem           │░│ ⠿ Attachments:         │ Add Subobject │ │           -16  │║
║│ └─ ServiceRequest    │░│   - Screenshot.png     │ Show as...    │ │                │║
║│                      │░│                        │ Move          │ │  Watchers:  [+]│║
║│                      │<│                        │ Export        │ │   - Erika Mus x│║
║│                      │<│ ⠿ Comments:            │ Permissions   │ │                │║
║│                      │<│   - Max Power (2025-01-│ <section>     │ │  Link:      [+]│║
║│                      │░│       Can you please ch├───────────────┤ │  - INC-00321  x│║
║│                      │░│       status?          │ Delete        │ │                │║
║│                      │░│                        └───────────────┘ │                │║
║│                      │░│   - Erika Mustermann (2025-01-16 09:15)  │                │║
║│                      │░│       I have checked the logs, no        │                │║
║│                      │░│       errors found.                      │                │║
║├──────────────────────┤░│                                          │                │║
║│ [+] | [Settings]  << │░│ [ Add new comment...                   ] │                │║
║└──────────────────────┘ └──────────────────────────────────────────┴────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Add/Edit Object

The Add Object workflow provides a guided, multi‑step process for creating new objects within **KleeneStar**. It begins with selecting the appropriate workspace, continues with choosing an object template, and concludes with entering the object’s data in a dynamically generated form.

When editing an existing asset or issue, the edit wizard opens for the selected object. The first step contains the title and description. The remaining fields follow in steps based on the populated tabs of the class's edit form and their configured order.

#### Object Management - Select Workspace (Modal)

Clicking the "+ Add Object" button opens a central modal that allows the user to choose a workspace in which the new object will be created. Each workspace is presented as a card containing its name, category, and icon for quick visual recognition. Selecting a workspace determines the context for the new object and filters the available templates accordingly.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectBlueprintModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Create new object                                                    │║     │║
║└─────║├──────────────┬───────────────────────────────────────────────────────┤║─────┘║
║┌Works║│              │ Select an workspace:                         [Search] │║─────┐║
║│[Name║│ - All        │                                                       │║     │║
║│     ║│ - Category 0 │ ┌Workspaces─────────────────────────────────────────┐ │║ […] │║
║│     ║│ - Category 1 │ │                                                  ▲│ │║rch] │║
║│     ║│ - ...        │ │ ┌───────────────────┐  ┌────────────────────┐    ▒│ │║     │║
║│     ║│ - Category n │ │ │ [Icon] SALE       │  │ [Icon] SD          │    ░│ │║-----│║
║│ Issu║│              │ │ │ Sales             │  │ IT Service Desk    │    ░│ │║ […] │║
║│ ├─ I║│              │ │ │ Operations        │  │                    │    ░│ │║ […] │║
║│ ├─ P║│              │ │ └───────────────────┘  └────────────────────┘    ░│ │║ […] │║
║│ └─ S║│              │ │                                                  ░│ │║ […] │║
║│     ║│              │ │ ┌───────────────────┐  ┌────────────────────┐    ░│ │║ […] │║
║│     ║│              │ │ │ [Icon] CMDB       │  │ [Icon] DEV         │    ░│ │║ […] │║
║│     ║│              │ │ │ Configuration     │  │ Software           │    ░│ │║ […] │║
║│     ║│              │ │ │ Database          │  │ Development        │    ░│ │║ […] │║
║│     ║│              │ │ └───────────────────┘  └────────────────────┘    ░│ │║ […] │║
║│     ║│              │ │                                                  ░│ │║ […] │║
║│     ║│              │ │ ┌───────────────────┐  ┌────────────────────┐    ░│ │║ […] │║
║│     ║│              │ │ │ [Icon] FIN        │  │ [Icon] HR          │    ▼│ │║ […] │║
║│     ║│              │ └───────────────────────────────────────────────────┘ │║     │║
║│     ║└──────────────┴───────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                       [Next] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```


#### Object Management - Templates (Modal)

After selecting a workspace, the user is presented with a modal displaying all available object templates. Each template is shown as a card that includes the class name, a short description, and an icon to improve recognizability. Choosing a template initializes a new object with predefined fields, default values, and configuration settings defined in the class blueprint.

The step always offers a way on: beside the templates of the chosen class stands a *no template* card, which is what a class nobody has written a template for is left with. When it is the only card left — the class has no templates — the step **answers itself**: the picker selects the sole remaining choice, so the user is not made to click the one card that can be clicked. The choice is taken back the moment a class with templates is picked instead, and a card the user chose is never overridden. This is the tile picker's general rule for a required single choice with one answer (`InputTileCtrl`, WebExpress.WebUI), not something the wizard does on its own.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectBlueprintModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Create new object                                                    │║     │║
║└─────║├──────────────┬───────────────────────────────────────────────────────┤║─────┘║
║┌Works║│              │ Select an object template:                   [Search] │║─────┐║
║│[Name║│ - All        │                                                       │║     │║
║│     ║│ - Category 0 │ ┌BlueprintGrid──────────────────────────────────────┐ │║ […] │║
║│     ║│ - Category 1 │ │                                                  ▲│ │║rch] │║
║│     ║│ - ...        │ │ ┌───────────────────┐  ┌────────────────────┐    ▒│ │║     │║
║│     ║│ - Category n │ │ │ [Icon] Incident   │  │ [Icon] Problem     │    ░│ │║-----│║
║│ Issu║│              │ │ │        Service    │  │        Technical   │    ░│ │║ […] │║
║│ ├─ I║│              │ │ │        disruption │  │        defect      │    ░│ │║ […] │║
║│ ├─ P║│              │ │ └───────────────────┘  └────────────────────┘    ░│ │║ […] │║
║│ └─ S║│              │ │                                                  ░│ │║ […] │║
║│     ║│              │ │ ┌───────────────────┐  ┌────────────────────┐    ░│ │║ […] │║
║│     ║│              │ │ │ [Icon] ServiceReq │  │ [Icon] Change      │    ░│ │║ […] │║
║│     ║│              │ │ │        Request    │  │        Change      │    ░│ │║ […] │║
║│     ║│              │ │ │        by user    │  │        request     │    ░│ │║ […] │║
║│     ║│              │ │ └───────────────────┘  └────────────────────┘    ░│ │║ […] │║
║│     ║│              │ │                                                  ░│ │║ […] │║
║│     ║│              │ │ ┌───────────────────┐  ┌────────────────────┐    ░│ │║ […] │║
║│     ║│              │ │ │ [Icon] Release    │  │ [Icon] Task        │    ▼│ │║ […] │║
║│     ║│              │ └───────────────────────────────────────────────────┘ │║     │║
║│     ║└──────────────┴───────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                       [Next] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Object Management - New/Edit (Modal)

Creating an object opens the creation wizard. Editing an asset or issue opens a wizard populated from the existing object, and saving on its final step updates that object. Other kinds use their configured editor.

The form layout is dynamically loaded from the form manager, based on the selected class and the current action (create, edit, or workflow transition). The modal mirrors the structure defined in the form designer, including all fields, layout groups, tabs, and input arrangements. All user input is validated server‑side according to field rules, workflow constraints, and class definitions before the object is saved.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectAddEditModal══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Incident / Edit Incident                                         │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│ ┌───────┬───────┬─────┬───────┬────────────────────────────────────┐ │║─────┐║
║│[Name║│ │ Tab 1 │ Tab 2 │ ... | Tab n |                                    │ │║     │║
║│     ║│ │       └───────┴─────┴───────┴────────────────────────────────────┤ │║ […] │║
║│     ║│ │                                                                  │ │║rch] │║
║│     ║│ │     Summary*: [                                                ] │ │║     │║
║│     ║│ │       Status: [ Open                                          ▼] │ │║-----│║
║│ Issu║│ │     Priority: [ Medium                                        ▼] │ │║ […] │║
║│ ├─ I║│ │     Assignee: [                                               ▼] │ │║ […] │║
║│ ├─ P║│ │         Tags: [                                                ] │ │║ […] │║
║│ └─ S║│ │  Description: [                                                ] │ │║ […] │║
║│     ║│ │ Reported At*: [ 2025-11-07 15:00]     Affected CI: [          ▼] │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ └──────────────────────────────────────────────────────────────────┘ │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                       [Save] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Add Link (Modal)

The "Add Link" function enables linking external or internal references directly to an object. It is available within the object view and serves to present relevant information, resources, or relationships clearly and traceably.

Via the "Add Link" button, a user can enter a URL or a system-internal reference. This facilitates orientation and supports collaboration by linking to related issues, documentation, knowledge articles, or external tools, for example. All added links are displayed in the object context and are directly accessible to authorized users. Link management is dynamic. Links can be added, edited, or removed at any time. The function thus contributes significantly to transparency and structured information networking within KleeneStar.

#### Recently viewed

This area displays recently viewed objects that are particularly suitable for quick linking. The list provides a compact overview of titles and statuses of recently viewed entries. This way, frequently used or currently relevant content can be linked directly to the object without lengthy searches.

The search function also enables targeted finding of a specific entry within the recently viewed objects.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectLinkModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add link                                                             │║     │║
║└─────║├────────────────────┬─────────────────────────────────────────────────┤║─────┘║
║┌Works║│                    │ Recently viewed                        [Search] │║─────┐║
║│[Name║│ - Recently viewed  │                                                 │║     │║
║│     ║│ - Recently created │ Summary                        | Status       + │║ […] │║
║│     ║│ - Object Link      │--------------------------------|----------------│║rch] │║
║│     ║│ - Web Link         │ Scanner not sending PDFs       | Assigne        │║     │║
║│ Issu║│                    │ Screen flickers intermittently | Closed         │║-----│║
║│ ├─ I║│                    │ File upload fails              | In Prog.       │║ […] │║
║│ ├─ P║│                    │                                                 │║ […] │║
║│ └─ S║│                    │                         ‹ Prev  1  2  3  Next › │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║     │║
║│     ║└────────────────────┴─────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                        [Add] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Recently created

This area displays recently created objects, for example new incidents, change requests, or service requests. It is especially useful when linking to a newly created item, for documentation or tracking purposes.

Titles and status are provided for quick orientation. The integrated search function helps filter for a specific object and link it directly.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectLinkModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add link                                                             │║     │║
║└─────║├────────────────────┬─────────────────────────────────────────────────┤║─────┘║
║┌Works║│                    │ Recently created                       [Search] │║─────┐║
║│[Name║│ - Recently viewed  │                                                 │║     │║
║│     ║│ - Recently created │ Summary                         | Status      + │║ […] │║
║│     ║│ - Object Link      │---------------------------------|---------------│║rch] │║
║│     ║│ - Web Link         │ SharePoint access denied        | Open          │║     │║
║│     ║│                    │ VPN connection disrupted        | Open          │║-----│║
║│ Issu║│                    │ Outlook won't start             | Open          │║ […] │║
║│ ├─ I║│                    │ Remote desktop not reachable    | Open          │║ […] │║
║│ ├─ P║│                    │ Wi-Fi outage in conference room | Open          │║ […] │║
║│ └─ S║│                    │                                                 │║ […] │║
║│     ║│                    │                         ‹ Prev  1  2  3  Next › │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║     │║
║│     ║└────────────────────┴─────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                        [Add] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Object Link

In this area, internal system objects can be linked directly with each other. Selection is made via a query or filtering, for example by class types or responsibilities. This allows related tickets, tasks, or configuration items to be purposefully connected to transparently represent dependencies or relationships.

The displayed list is based on the defined search query (WQL) and shows relevant objects with title and status. The linking facilitates navigation and improves traceability of complex processes within KleeneStar.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectLinkModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add link                                                             │║     │║
║└─────║├────────────────────┬─────────────────────────────────────────────────┤║─────┘║
║┌Works║│                    │ Object Link                                     │║─────┐║
║│[Name║│ - Recently viewed  │                                                 │║     │║
║│     ║│ - Recently created │ WQL: [class=incident and assignee='Max Power']  │║ […] │║
║│     ║│ - Object Link      │                                                 │║rch] │║
║│     ║│ - Web Link         │ Summary                     | Status          + │║     │║
║│     ║│                    │-----------------------------|-------------------│║-----│║
║│ Issu║│                    │ Printer on floor 3 offline  | Assigne           │║ […] │║
║│ ├─ I║│                    │ Teams notifications delayed | Assigne           │║ […] │║
║│ ├─ P║│                    │ Scanner not sending PDFs    | Assigne           │║ […] │║
║│ └─ S║│                    │                                                 │║ […] │║
║│     ║│                    │                         ‹ Prev  1  2  3  Next › │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║     │║
║│     ║└────────────────────┴─────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                        [Add] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Web Link

External resources such as websites, documentation, or tools can be linked to the object here. The user enters a URL and can optionally add a title to clarify the context.

This function is particularly suitable for integrating knowledge articles, support portals, or external systems. Links are directly accessible to authorized users and can be edited or removed at any time. This creates structured information networking across system boundaries.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectLinkModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add link                                                             │║     │║
║└─────║├────────────────────┬─────────────────────────────────────────────────┤║─────┘║
║┌Works║│                    │ Web Link                                        │║─────┐║
║│[Name║│ - Recently viewed  │                                                 │║     │║
║│     ║│ - Recently created │  Title: [ API documentation                   ] │║ […] │║
║│     ║│ - Object           │   URL*: [ https://example.com/api-docs        ] │║rch] │║
║│     ║│ - Web Link         │                                                 │║     │║
║│     ║│                    │                                                 │║-----│║
║│ Issu║│                    │                                                 │║ […] │║
║│ ├─ I║│                    │                                                 │║ […] │║
║│ ├─ P║│                    │                                                 │║ […] │║
║│ └─ S║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║ […] │║
║│     ║│                    │                                                 │║     │║
║│     ║└────────────────────┴─────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                        [Add] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Object Transition with Form (Modal)

A modal dialog is used to perform a workflow transition. It serves the structured collection of information required for the respective transition (for example a justification, result, or additional details).

The form displayed within the modal is based on the transition form assigned to the transition. This defines which fields are displayed, whether input is mandatory, and which validations apply. This functionality is only available if a form is assigned to the transition. If no form is assigned, no dialog is shown, and the transition is performed directly.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectTransitionModal═══════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Execute Transition: Resolve                                          │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│ The object will be moved to status 'Done'.                           │║─────┐║
║│[Name║│ ┌───────┬──────────────────────────────────────────────────────────┐ │║     │║
║│     ║│ │ Tab 1 │                                                          │ │║ […] │║
║│     ║│ │       └──────────────────────────────────────────────────────────┤ │║rch] │║
║│     ║│ │                                                                  │ │║     │║
║│     ║│ │  Resolution*: [ Done                                          ▼] │ │║-----│║
║│ Issu║│ │     Assignee: [                                               ▼] │ │║ […] │║
║│ ├─ I║│ │  Description: [ Issue resolved by restarting the service.      ] │ │║ […] │║
║│ ├─ P║│ │                                                                  │ │║ […] │║
║│ └─ S║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ │                                                                  │ │║ […] │║
║│     ║│ └──────────────────────────────────────────────────────────────────┘ │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                    [Resolve] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Add Subobject (Modal)

The "Add Subobject" function enables creating a new subobject that is directly linked to the currently opened object. This connection is established via a parent link, where the main object is referenced as the parent element in the newly created subobject.

The subobject is created in a defined target class, typically intended for detailed information, subprocesses, or dependent tasks. The parent link ensures a clear relationship between main and subobject (both technically and visually). In the interface, this relationship is represented through appropriate navigation paths, links, or embedded views.

"Add Subobject" is especially helpful when complex situations need to be structured, for example incidents with associated measures, projects with subtasks, or requests with follow-up processes.

When triggering the function, the template page is displayed first, analogous to the regular object creation process. This serves to select a suitable object class for the new subobject. The selection is filtered so that only classes allowed by the `AllowedChildren` property of the current class and permitted for the user are shown. Only after selecting an allowed class is the input form opened.

The input form for the new subobject corresponds to regular object creation. However, some fields are already inherited and prefilled from the parent object to ensure consistency and efficiency in data capture.

### Object Management - Show as (Modal)

The "Show as…" function makes it possible to view the user interface from the perspective of another person. It is used to check the effect of the permission system and to understand which information is visible to a particular role or group and which is hidden.

When "Show as…" is activated, the view is adjusted as if logged in with the selected user profile. This allows differences in object display, field visibility, and action availability to be seen directly. This function is particularly helpful for administrators to test permissions, validate roles, or analyze support requests.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectShowAsModal═══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Show as...                                                           │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│ Select a person or role whose perspective you want to adopt.         │║─────┐║
║│[Name║│ The view will be adjusted according to that person's permissions.    │║     │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                             [Search] │║     │║
║│     ║│  ▢ Max Mustermann                                                    │║-----│║
║│ Issu║│  ▢ Anna Becker                                                       │║ […] │║
║│ ├─ I║│  ▢ Jonas Richter                                                     │║ […] │║
║│ ├─ P║│  ▢ Lisa Sommer                                                       │║ […] │║
║│ └─ S║│  ▢ Tom Neumann                                                       │║ […] │║
║│     ║│  ▢ Guest user                                                        │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                 [Apply] [Cancel]       ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

It is important to note that the "Show as…" function enables a read-only perspective switch. Write actions such as editing objects, performing workflow transitions, or deleting are fundamentally disabled in this view. The purpose of the function is to check information visibility, not to act on behalf of another person.

When viewing as another person is active, this is clearly indicated at the top edge of the application window. A notice appears with the name of the assumed person and a button to return to one’s own view.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║ Viewing as: Max Mustermann [Return to own view]                                    x ║
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
```

### Object Management - Move Function (Modal)

The "Move" function makes it possible to move an existing object to another class or another workspace. This is particularly helpful when the business assignment of a process changes, an object needs to be reclassified, or organizational restructuring takes place.

When moving, all existing values and fields of the object are retained, even if they are no longer valid or intended in the new configuration. Data integrity is deliberately preserved to avoid loss of information and to enable manual post-editing.

After the move, the object is displayed in the new class and/or workspace. Only on the next edit operation is it checked whether the existing values are compatible with the new class schema. Invalid or no longer supported fields must then be adjusted or removed for the object to be saved successfully.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectMoveModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Move Object                                                          │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│ You can assign this object to another class or another workspace.    │║─────┐║
║│[Name║│                                                                      │║     │║
║│     ║│ New Workspace: [ Service Desk                                     ▼] │║rch] │║
║│     ║│     New Class: [ Incident                                         ▼] │║     │║
║│     ║│                                                                      │║-----│║
║│ Issu║│                                                                      │║ […] │║
║│ ├─ I║│                                                                      │║ […] │║
║│ ├─ P║│                                                                      │║ […] │║
║│ └─ S║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│ Note: All existing values are retained, even if they are not valid   │║ […] │║
║│     ║│       in the new configuration. On the next edit, invalid fields     │║ […] │║
║│     ║│       must be adjusted.                                              │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                       [Move] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Share (Modal)

The entry *Share* of the overflow menu (`ObjectItemShareMoreFragment`) on the issue, asset,
document and blog pages, on the pages of the plugins' kinds and in the preview pane opens
`WWW/Issue/{objectkey}/Share`; it is offered to signed-in callers who may change the object
(`ContentAuthorization.MayShare`, which the dialog and the endpoint ask as well: a visitor never
shares, even where anonymous callers may edit). The dialog names the people, groups and organizations the object is shared with and stores them
through `POST /api/1/shares?object=<id>`.

A share is an invitation, not a grant. In the portal it makes a request visible to whom it names;
in the core, reading stays with the grants and the security level.

- **Notification.** Accounts newly reached by a share (members of a group or an organization
  included) find it in their notification center, if they may read the object. The topic is
  *Sharing*.
- **Comment.** An optional comment (at most 500 characters) goes to everyone named, those the object
  was already shared with included: it stands in the details an entry of the notification bell
  opens, in the notification center and in the mail; the entry itself only names whoever shares. It is no comment of the object's thread.
- **E-mail.** With a mail server configured (`INotificationMailManager.IsAvailable`), *Notify by
  e-mail* writes to everyone named, and *Further e-mail addresses* to addresses outside. Every
  recipient gets a mail of their own with the title, the comment and the link, in the language of
  their account. At most 100 recipients at a time; a wrong address refuses the whole request
  before anything is shared. The mail never holds content, and of an object with a security level
  only the key goes to a recipient who is not known to be cleared (`WebPortal/ObjectShareNotices`).
- **Another place.** An object that is read elsewhere, as an article of a knowledge base is in the
  portal, is shared with a `SharePlace`: it names the address the notification and the mail lead to
  and decides who reads the object there.

### Object Management - Export (Modal)

The entry *Export* of the overflow menu (`ObjectItemExportMoreFragment`) on the issue, asset,
document and blog pages and in the preview pane opens `WWW/Issue/{objectkey}/Export`. The dialog
(`ObjectExportFormFragment`, a REST add form) offers the formats as a tile selection
(`ControlFormItemInputTile` named `Format`, two columns, search field, empty text) of the formats
of `CoreHub.ObjectExportManager`, in their order; the first is preselected
(`WebControl/PresetInputTile`). *Export* posts `Format` to `/api/1/exports/{objectkey}`, which
answers `{ uri }`; the form follows it (`TypeRestFormSuccess.FollowUri`), the browser downloads the
attachment, the dialog closes and the page stays.

**Content.** `ObjectExport.Collect` reads the object through `IObjectManager.GetObjectByKey`, so
content visibility and security levels apply. It exports the system attributes (key, summary,
object type, workspace, class, record state, security level, creator, assignee, created, updated),
the description and the values of the active fields of the class (`ClassFields.Active`). Fields
named `Summary` or `Description` alias system attributes and are not exported as fields. Display
texts follow `ObjectValueFormat` in the request culture; a password field exports no value, only
the mask. Attributes carry a machine value (dates in ISO 8601 UTC) and a display text (dates in the
request culture). The description text of a workbook is `SpreadsheetWorkbook.ToPlainText()`, every
cell without the preview limit of `WorkbookText.ToPlainText` (`ObjectExport.DescriptionText`).

**Formats are registrable classes.** `IObjectExportFormat` (`WebReport/IObjectExportFormat.cs`)
declares key, extension, tile texts (i18n keys), badge, colour, icon, order, the download
parameters (`Parameters`, default none) and `Write(record, request)`, which answers the attachment
(`ObjectExport.Attachment`, `ObjectExport.FileName`). `WebManager/ObjectExportManager` collects
every `public sealed` implementation with a public parameterless constructor from the core and the
plugins through WebExpress's `PluginTypeCatalog`; a plugin adds a format by declaring such a class.
`Register`/`Unregister` take a format that is no plugin type. Without a host `CoreHub` answers from
a detached manager that knows the core's formats. The core ships `WebReport/Formats`:

| Key | Class | Order |
|-----|-------|-------|
| `pdf` | `PdfObjectExportFormat` | 10 |
| `json` | `JsonObjectExportFormat` | 20 |
| `csv` | `CsvObjectExportFormat` (`Parameters`: `delimiter=semicolon` for a culture with a decimal comma) | 30 |

**Relations and comments** (`WebReport/ObjectExport.Activity.cs`); revisions are not exported:

- Relations: `IObjectRelationManager.GetRelations`; the other end is read again through
  `IObjectManager.GetObject`, so a relation to an object the caller may not read is not exported.
  The label is the inverse label when the object is the target of an asymmetric type; an external
  address exports caption and address.
- Comments: `ICommentManager.GetComments` narrowed by `CommentAudience.Filter` (internal notes only
  for the service team), deleted comments omitted, in thread order (a reply follows the comment it
  answers).

| Format | Content |
|--------|---------|
| PDF | `PdfDocument` (WebExpress `WebPdf`): heading `{key} {summary}`, attribute table, description (`EditorContent.ConvertToPdf`: headings, paragraphs, lists, tables and columns are kept, the editor add-ons `ks-pagebreak` and `ks-orientation` begin and turn pages, see [editor add-ons](kleenestar.editoraddons.md#on-paper); a workbook as one table per visible sheet, at most `PdfObjectExportFormat.MaxSheetRows` 500 rows and `MaxSheetColumns` 26 columns, a formula without stored result as the formula), field table, a section each for relations (table) and comments (author, date, internal note and reply markers, content through `EditorContent.ConvertToPdf`), footer `object.export.pdf.footer` |
| JSON | UTF-8, indented, camel case: the attributes as machine values, `description` as plain text, `fields` with `name`, `type`, `value` (stored value) and `text` (display text), `relations`, `comments`, `exported` |
| CSV | `CsvDocument`: one header row (attribute labels, description, field names) and one value row, then a table block each for relations and comments (empty row, title row, header row, entries); the dialog address carries `delimiter=semicolon` when the request culture uses a comma as decimal separator |

The file is named `{key}.{extension}`.

```
╔ObjectExportModal═══════════════════════════════════════════════════════╗
║ Export object                                                          ║
╟────────────────────────────────────────────────────────────────────────╢
║ Format*:                                                               ║
║ ┌Search────────────────────────────────────────────────────────────┐   ║
║ │ Search format...                                                 │   ║
║ └──────────────────────────────────────────────────────────────────┘   ║
║ ┌Tile (selected)───────────────┐ ┌Tile─────────────────────────────┐   ║
║ │ ● PDF                        │ │ ● JSON                          │   ║
║ │ PDF document                 │ │ JSON file                       │   ║
║ │ A print ready document ...   │ │ Structured data for ...         │   ║
║ │ Attributes, description, ... │ │ Attributes, description, ...    │   ║
║ └──────────────────────────────┘ └─────────────────────────────────┘   ║
║ ┌Tile──────────────────────────┐                                       ║
║ │ ● CSV                        │                                       ║
║ │ CSV file                     │                                       ║
║ │ One table row with all ...   │                                       ║
║ │ Header row and one data row  │                                       ║
║ └──────────────────────────────┘                                       ║
║ The export contains the attributes, the description and the values ... ║
╟────────────────────────────────────────────────────────────────────────╢
║                                                    [Export] [Close]    ║
╚════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Delete Object (Modal)

Deleting an object is a critical action that must be performed with particular care. A modal dialog names the object by its key and summary and is confirmed by holding the *Delete* button down for one and a half seconds, which no stray click or double click does. By keyboard the button is held the same way or pressed twice; the second press confirms.

An object deleted from its own page takes that page along, so the browser goes on to the home page of the workspace (`/documents/{workspaceKey}`), which the endpoint names as `uri` (`RestApiDeletedResult`) and `kleenestar.core.object.refresh.js` follows. It takes the place of the deleted page in the history of the browser. An object deleted from a list or a preview pane leaves the reader there.

Every dialog that deletes a record works like this. Its fragment derives from `WebFragment/HoldDeleteFormFragmentBase`, which brings the button (`WebControl/HoldSubmitButton`, the framework's hold button), and its endpoint words the question through `WebRestApi/DeletePrompt.Ask`, which also takes a consequence to name, such as the number of objects a deleted security level had guarded. Two deletions ask for a text to be typed instead, because they take all their objects along: a workspace asks for its key, a class for its name (`RetrieveForDelete` answers it as the item to confirm).

As a rule, deleting objects is only recommended in exceptional cases. A better approach is to keep the object active and instead mark it as "Withdrawn", "Inactive", or "Obsolete" via a status field. This method offers several advantages: traceability is preserved, since historical data remains available, accidental deletions are avoided and there remains the option to reactivate objects or include them in reports if necessary. Using a status field enables transparent, audit-proof, and flexible management of objects without having to carry out irreversible deletion actions.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔ObjectDeleteModal═══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Delete object                                                        │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│ Delete "INC-00123 Mail server down"?                                 │║─────┐║
║│[Name║│                                                                      │║     │║
║│     ║│                                                                      │║ […] │║
║│     ║│ This cannot be undone. Hold the button down to delete.               │║rch] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║-----│║
║│ Issu║│                                                                      │║ […] │║
║│ ├─ I║│                                                                      │║ […] │║
║│ ├─ P║│                                                                      │║ […] │║
║│ └─ S║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                     [Delete] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Object Management - Permissions Management (Modal)

Access rights to individual objects are managed via a special dialog that can be opened directly from an object’s detail view. This permissions modal serves as a central interface to assign policies to groups and thus control access to objects in a granular way.

To use the modal, users need the `object_manage_profiles` permission. After opening, they can select a group and assign an appropriate access policy (for example, view-only, edit, or full administrative rights). The available policies are divided into three levels:

- `object_view_policy` for read access
- `object_edit_policy` for editing rights
- `object_admin_policy` for full control, including rights management

All existing assignments are displayed in a table. They can be adjusted or extended at any time. To maintain an overview even with extensive permission structures, the modal offers a search function and pagination. Changes to permissions take effect immediately and are logged for traceability.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspacePermissionsModal═══════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│  Manage Permissions for 'INC-00123'                                  │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│  Assign Group*: [ Admin ▼]                                           │║     │║
║│     ║│        Policy*: [ object_admin_policy ▼]                             │║ […] │║
║│     ║│                                                                      │║rch] │║
║│     ║│  [+ Assign]                                                          │║     │║
║│     ║│                                                             [Search] │║---- │║
║│ Issu║│                                                                      │║ […] │║
║│ ├─ I║│ Assigned Group       | Effective Policy                            + │║ […] │║
║│ ├─ P║│----------------------|-----------------------------------------------│║ […] │║
║│ └─ S║│ Any                  | object_view_policy                          X │║ […] │║
║│     ║│ IT                   | object_edit_policy                          X │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                             ‹ Prev  1  2  3  Next ›  │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                                [Done]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

## Sitemap

The sitemap describes the structured navigation paths for accessing objects within a workspace and forms the basis for a consistent and intuitive user experience in the application. All routes are organized hierarchically and follow the logical structure by workspaces and object classes.

Each route fulfills a specific function, from the overview of all objects of a class to detail view, editing, or deletion of individual entries. This clear structure ensures that users can always navigate between different views and actions in a traceable and efficient manner.

The sitemap supports both technical integration and conceptual design of the user interface and significantly contributes to the system’s usability and maintainability.

|Path                              |Page/View               |Description
|----------------------------------|------------------------|--------------------------------------------------------------
|`/search`                         |Object search           |Search for objects across all workspaces.
|`/objects/add`                    |Object creation         |Opens the modal for selecting an object template to create a new object.
|`/issue/{objectKey}`              |Issue detail view       |Full, form-driven detail view of an issue (fields, workflow, comments, attachments).
|`/issue/{objectKey}/edit`         |Issue editing           |Modal form for editing an issue's metadata.
|`/issue/{objectKey}/copy`         |Issue copy              |Copy an issue.
|`/issue/{objectKey}/delete`       |Issue deletion          |Confirmation and execution of the deletion process.
|`/issue/{objectKey}/export`       |Issue export            |Export an issue in different formats.
|`/issue/{objectKey}/securitylevel`|Security level          |Change the security level of an issue.
|`/issue/{objectKey}/share`        |Share                   |Invite accounts, groups and organizations to an issue.
|`/issue/{objectKey}/print`        |Issue print             |Printable rendering of an issue.
|`/issue/{objectKey}/preview`      |Preview pane            |Reduced reading view a list opens beside itself (identity, assignment, description, fields; QR code for assets).
|`/attachments/download?id={guid}` |Attachment download     |The stored file under its stored type, as an attachment.
|`/attachments/preview?id={guid}`  |Attachment preview      |A picture attachment inline under the type its bytes declare; `404` for anything else.
|`/document/{objectKey}`           |Document reading view   |Prose reading view of a document (title + rich-text body).
|`/document/{objectKey}/edit`      |Document editing view   |Fullscreen modal form (opened from the reading view) for a document's title and body.
|`/blog/{objectKey}`               |Blog reading view       |Prose reading view of a blog post (date/author + body).
|`/blog/{objectKey}/edit`          |Blog editing view       |Fullscreen modal form (opened from the reading view) for a blog post's title and body.

## API Interfaces (REST Endpoints)

For programmatic interaction with object management, **KleeneStar** provides a REST-compliant API. This interface uses JSON as the data format and is fully integrated into **KleeneStar**’s authentication and authorization model. The API enables access to objects within workspaces and supports all relevant CRUD operations.

|Endpoint                                                                |HTTP Method |Description
|------------------------------------------------------------------------|------------|-----------
|`/api/1/objects`                                                        |GET         |Lists objects across all workspaces the caller may read; `wql` and `q` filter, the answer is paged.
|`/api/1/objects?id={id}`                                                |GET         |Returns one object.
|`/api/1/objects`                                                        |POST        |Creates an object from its class and the field values in the body.
|`/api/1/objects?id={id}`                                                |PUT, PATCH  |Changes the object; a field the payload leaves out stays as it is.
|`/api/1/objects?id={id}`                                                |DELETE      |Deletes the object; the answer names the home page of the workspace as `uri`.
|`/api/1/objects/{workspaceKey}/table?kind={kind}`                       |GET         |Rows of an overview of the workspace; `list`, `tile`, `kanban`, `gantt`, `scheduler` and `dashboard` answer the other views.
|`/api/1/transitions/{objectKey}?fieldid=&stateid=`                      |GET         |Moves the object into another state of its workflow.
|`/api/1/operations/{workspaceKey}`                                      |GET, POST   |Archives, restores, deletes, copies or moves an object with its sub-objects ([hierarchy](kleenestar.hierarchy.md)).
|`/api/1/objects/changes?id={objectId}&after={revision}`                 |GET         |Answers `{ revision, notifications }`: the head revision and, per person other than the caller who committed after `revision`, one pinned popup notification (WebExpress shape). `404` for an object the caller may not see.
|`/api/1/exports/{objectKey}?format={key}`                               |GET         |Exports the object in a format of `IObjectExportManager` (core: `pdf`, `json`, `csv`) as an attachment `{objectKey}.{extension}`; CSV takes `delimiter=semicolon`. Without `format`: `{ "format": "<first key>" }`, the starting values of the export dialog. Unknown format `400`, unreadable object `404`.
|`/api/1/exports/{objectKey}`                                            |POST        |Body `Format` (form data or JSON). Answers `{ "uri": … }`, the address of the matching `GET` with the parameters of the format.
|`/api/1/hierarchy/{objectKey}`                                          |GET         |Returns the hierarchy of the object: the ancestor chain (nearest first), the parent, the object itself, the immediate children (with their resolved workflow status), and the siblings.
|`/api/1/hierarchy/{objectKey}`                                          |PUT         |Sets or clears the parent. Body: `{ "parent": "KEY" }` (object key or id) or `{ "parent": null }`. Validates against self-parenting, cycles, cross-workspace links, and the allowed-children declaration of the parent's class.

Standard error responses include `400 Bad Request` for validation errors (e.g., a key that is already taken), `401 Unauthorized` for missing authentication, `403 Forbidden` for insufficient permissions, and `404 Not Found` if the requested resource does not exist. A successful creation (POST) is acknowledged with `201 Created`, while a successful deletion (DELETE) results in a `204 No Content` response.

## Events

The `ObjectManager` announces changes as ordinary .NET events of its interface `IObjectManager` (`EventHandler<Object>`): they are raised in the process that made the change, after it was stored, and carry the entity itself. The core connects its audit log and its notifications to them, plugins subscribe the same way. They reach neither another process nor an external system; for those there are the webhooks of `KleeneStar.Integration`. What a change consists of tells the commit: `CommitAdded` of the `ICommitManager` names every changed attribute, `TransitionExecuted` of the `IWorkflowManager` the change of a state, `RelationAdded` and `RelationRemoved` of the `IObjectRelationManager` the links.

|Event Name     |Description
|---------------|------------------------------------------------------------
|`ObjectAdded`  |An object was created, also by copying one.
|`ObjectUpdated`|An object was changed.
|`ObjectRemoved`|An object was deleted.
|`ObjectMoved`  |An object was given another parent (`ObjectMovedEventArgs`).

## Permissions Model

The permissions model for object management in **KleeneStar** is based on a context-sensitive and derivative approach. Access rights to individual objects are not granted directly at the object level. Instead, they derive from permissions in the higher-level contexts, specifically the workspace, the object class, and the associated fields. This consolidated rights assignment ensures consistent, maintainable, and traceable access control throughout the system.

Reading an object needs `object_read` on its class or workspace, and the clearance for its security level. Its field values are shown where `field_read_values` is granted. Creating, editing and deleting an object need `object_update`; a workflow transition needs `transition_execute`. The workspace permissions `workspace_read_content` and `workspace_write_content` imply them.

A single object carries no grants. What narrows the access to it is its security level, which names the groups that may see it ([security level](kleenestar.securitylevel.md)). It can restrict the rights derived from the contexts but never extend them.

Object-related permissions control which actions a user may perform on the objects of a workspace. They are granted on the workspace or the class.

|Permission            |Description
|----------------------|-------------------------------------------------------------------
|`object_read`         |Grants read access to an object and its metadata.
|`object_update`       |Authorizes creating, editing and deleting objects.
|`object_comment`      |Allows adding and editing comments on an object.
|`object_attach`       |Enables uploading and managing attachments for an object.
|`object_relation`     |Allows managing relations to other objects and links to external resources.
|`object_read_history` |Allows reading the history of an object ([commit](kleenestar.commit.md)).
|`object_restore_state`|Allows restoring an earlier state of an object.
|`object_manage_profiles`|Declared for grants on a single object, which are planned; not asked today.

Policies bundle individual permissions into meaningful role profiles and enable context-based assignment via workspace profiles. They define which actions users are allowed to perform on objects, depending on their group membership and the profile assigned in the respective workspace.

|Policy                 |Description                                                       |Included permissions
|-----------------------|------------------------------------------------------------------|-------------------------------
|`object_admin_policy`  |Full administrative control over all objects in the workspace.    |All `object_*` permissions
|`object_edit_policy`   |Entitled to actively edit and comment on objects.                 |`object_read`, `object_read_history`, `object_update`, `object_comment`, `object_attach`, `object_relation`, `object_restore_state`
|`object_view_policy`   |Grants read-only access to objects and their content.             |`object_read`, `object_read_history`

## Conclusion

The object management concept defines the fundamental handling of data instances in **KleeneStar**. It integrates seamlessly with the existing concepts of workspaces, classes, fields, workflows, and forms, creating a coherent system as a whole. The `ObjectManager` serves as the central instance that governs CRUD operations, lifecycle management, and enforcement of business rules and permissions. The UI concepts and the REST API provide flexible and intuitive interfaces for users and external systems. How many objects and users an installation carries is measured in the [capacity report](../../KleeneStar/docs/kleenestar.capacity.md).
