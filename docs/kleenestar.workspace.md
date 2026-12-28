![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Workspace Management Concept

This document specifies the management of workspaces as a central organizational and encapsulation instance within the **KleeneStar** system. Workspace management creates the multi-tenant framework required for the structured collection and logical separation of all modeled content.

A workspace acts as a self-contained container that bundles all associated data, such as type definitions, concrete instances of these types, their attributes, and relationships (links). It also isolates this data from other workspaces. This segmentation forms the foundation of the system's multi-tenancy and enables different organizational units, projects, or security domains to be cleanly separated from one another.

To promote standardization and consistency across multiple workspaces, the concept of blueprints is introduced. Any workspace can serve as a blueprint for other workspaces. A workspace derived from a blueprint inherits its structural configuration, particularly the definitions of Classes and Fields.

This inheritance is dynamic: changes to the type definitions in the blueprint are automatically propagated to all derived workspaces. This mechanism ensures that an entire group of workspaces is based on a uniform, centrally managed data model. At the same time, each derived workspace maintains its independence, as metadata such as name, description, or color-coding, as well as assigned permissions, can be configured individually. They are not inherited from the blueprint.

## Lifecycle of the Workflow

The functional scope of workspace management covers the entire lifecycle of a workspace. This includes the following core operations:

- **Create**: Creating new, isolated workspaces.
- **View and Navigate**: Clear presentation and quick switching between available workspaces.
- **Edit**: Adjusting the metadata and configurations of an existing workspace.
- **Copy**: Creating a copy of a workspace as a template.
- **Archive and Restore**: Temporarily decommissioning and reactivating workspaces to preserve data without cluttering the active work environment.
- **Delete**: Secure and traceable removal of no-longer-needed workspaces, taking into account retention periods.

The following state diagram visualizes these transitions:

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                       KleeneStar Workspace State Diagram                             ║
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

The **KleeneStar** Core Data Model forms the structural foundation for managing identities, roles, and permissions. It is based on a clearly modular architecture that distinguishes between type definitions, concrete instances, and semantic extensions. The components of the permission model (e.g., Position, Role, Resource, Policy) can be defined as Classes. Their specific manifestations (e.g., "Head of Marketing", "Admin") are Objects with corresponding Values (e.g., description, assigned group). Relationships such as "Position → Role" or "Role → Resource" are modeled via Links. Comments, versioning, and file references enable additional documentation and traceability.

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

## Software Architecture

The application's architecture follows a modular, decoupled design. At its core is the `WorkspaceManager`, which is exclusively responsible for the lifecycle and access to all workspaces. Through the `IWorkspaceManager` interface, it manages a collection of `IWorkspace` instances.

The data structure of a workspace is defined by the `IWorkspace` interface and its concrete implementation in the `Workspace` class. These objects contain central attributes such as `Key`, `Name`, `Description`, and lifecycle information. New workspace instances are created exclusively by the `WorkspaceManager`. The system does not allow direct access to internal data structures. Instead, all interactions are routed through a controlled interface that serves as an intermediary, ensuring consistent enforcement of data integrity.

For reactive, loosely coupled communication, the `WorkspaceManager` provides the `WorkspaceAdded`, `WorkspaceUpdated` and `WorkspaceRemoved` events. Other components can subscribe to these events and react to changes without creating a direct dependency on the manager. This event-driven mechanism promotes high cohesion while maintaining modularity. Additionally, the events are made available system-wide via the `WebExpress-EventManager`.

The `WorkspaceManager` also handles several server-side tasks that are essential for scalability, security, and traceability. This includes the persistent storage of all workspaces in a transaction-safe, versioned repository. At system startup, all stored workspaces are loaded, and all indexes and event subscriptions are initialized.

To support high-performance full-text and metadata searches, a server-side reverse index is created for each workspace. This index includes keywords from the `Name`, `Description`, user-defined tags, and structured metadata such as creation date and status. The index is continuously updated and enables fast, context-aware searches across the entire workspace inventory.

Another central aspect is access control. The `WorkspaceManager` checks the permissions of the calling module or user with every request. Access restrictions can be defined via policies. The context itself can contain temporary rights, audit trails, or context-dependent filters. This allows for the implementation of time-limited write permissions or differentiated read permissions.

To ensure transparency and traceability, every relevant action related to workspaces is logged by an integrated audit system. It documents accesses, changes, context switches, and permission checks in a structured format. The logs contain timestamps, user identities, affected workspace keys, and the type of action (e.g., creation, modification). This data is used for analysis, error diagnosis, compliance auditing, and state restoration.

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
║         ┌-----------┤ IWorkspaceManager                     │                        ║
║         ¦           ├───────────────────────────────────────┤                        ║
║         ¦           │ WorkspaceAdded:Event                  │                        ║
║         ¦           │ WorkspaceUpdated:Event                │                        ║
║         ¦           │ WorkspaceRemoved:Event                │                        ║
║         ¦           ├───────────────────────────────────────┤ 1                      ║
║         ¦           │ Workspaces:IEnumerable<IWorkspace>    ├───────┐                ║
║         ¦           ├───────────────────────────────────────┤       │                ║
║         ¦           │ AddWorkspace(Workspace):              │       │                ║
║         ¦           │   IWorkspaceManager                   │       │                ║
║         ¦           │ GetWorkspaces(predicate):             │       │                ║
║         ¦           │   IEnumerable<IWorkspace>             │       │                ║
║         ¦           │ CopyWorkspace(IWorkspace):            │       │                ║
║         ¦           │   IWorkspaceManager                   │       │                ║
║         ¦           │ RemoveWorkspace(IWorkspace)           │       │                ║
║         ¦           │   IWorkspaceManager                   │       │                ║
║         ¦           └───────────────────────────────────────┘       │                ║
║         ¦                                                           │                ║
║         ¦             ┌───────────────┐   ┌────────────────┐        │                ║
║         ¦             │ <<Interface>> │   │ <<Interface>>  │        │                ║
║         ¦             │ IModel        │   │ IIndexItem     │        │                ║
║         ¦             ├───────────────┤   ├────────────────┤        │                ║
║         ¦             └──────Δ────────┘   │ Id: Guid       │        │                ║
║         ¦                    ¦            └──────Δ─────────┘        │                ║
║         ¦                    ¦                   ¦                  │                ║
║         ¦                    └--------┬----------┘                  │                ║
║         ¦                             ¦                             │                ║
║         ¦       ┌─────────────────────┴──────────────┐ *            │                ║
║         ¦       │ <<Interface>>                      ◄──────────────┘                ║
║         ¦       │ IWorkspace                         │     ┌────────────────────┐    ║
║         ¦       ├────────────────────────────────────┤     │ <<Enum>>           │    ║
║         ¦       │ Key:String                         │     │ WorkspaceState     │    ║
║         ¦       │ Name:String                        │     ├────────────────────┤    ║
║         ¦       │ State:WorkspaceState               │     │ Active             │    ║
║         ¦       │ Icon:IIcon                         │     │ Archived           │    ║
║         ¦       │ Description:String                 │     └────────────────────┘    ║
║         ¦       │ Created:DateTime                   │  ┌─────────────────────────┐  ║
║         ¦       │ Updated:DateTime                   │  │ <<Enum>>                │  ║
║         ¦       │ Inherited:IWorkspace               │  │ WorkspaceAccessModifier │  ║
║         ¦       │ Sealed:Bool                        │  ├─────────────────────────┤  ║
║         ¦       │ Abstract:Bool                      │  │                         │  ║
║         ¦       │ Tenant:IEnumerable<ITenant>        │  │ Private                 │  ║
║         ¦       │ Classes:                           │  │ Protected               │  ║
║         ¦       │   IEnumerable<IClass>              │  │ Public                  │  ║
║         ¦       │ Objects:                           │  │ Internal                │  ║
║         ¦       │   IEnumerable<IObject>             │  └─────────────────────────┘  ║
║         ¦       │ Categories:IEnumerable<String>     │                               ║
║         ¦       │ AccessModifier:                    │                               ║
║         ¦       │   WorkspaceAccessModifier          │                               ║
║         ¦       │ PermissionsProfiles:               │                               ║
║         ¦       │   IEnumerable<IPermissionsProfile> │                               ║
║         ¦       └─────────────────Δ──────────────────┘                               ║
║         ¦                         ¦                                                  ║
║         ¦                         ¦                                                  ║
║         ¦ create ┌────────────────┴───────────────────┐                              ║
║         └--------► Workspace                          │                              ║
║                  ├────────────────────────────────────┤                              ║
║                  │ Key:String                         │                              ║
║                  │ Name:String                        │                              ║
║                  │ State:WorkspaceState               │                              ║
║                  │ Icon:IIcon                         │                              ║
║                  │ Description:String                 │                              ║
║                  │ Created:DateTime                   │                              ║
║                  │ Updated:DateTime                   │                              ║
║                  │ Inherited:IWorkspace               │                              ║
║                  │ Sealed:Bool                        │                              ║
║                  │ Abstract:Bool                      │                              ║
║                  │ Tenant:IEnumerable<ITenant>        │                              ║
║                  │ Classes:                           │                              ║
║                  │   IEnumerable<IClass>              │                              ║
║                  │ Objects:                           │                              ║
║                  │   IEnumerable<IObject>             │                              ║
║                  │ Categories:IEnumerable<String>     │                              ║
║                  │ AccessModifier:                    │                              ║
║                  │   WorkspaceAccessModifier          │                              ║
║                  │ PermissionsProfiles:               │                              ║
║                  │   IEnumerable<IPermissionsProfile> │                              ║
║                  └────────────────────────────────────┘                              ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

A workspace can inherit exactly one other workspace as its base. Inheritance is referential, meaning classes and fields from the parent workspace become visible in the child without being copied. Resolution follows a clear precedence: overrides in the child take priority over definitions in the parent. If no override exists, the parent’s values apply. Child-specific overloads can selectively hide inherited elements without modifying the parent. In cases of naming conflicts, the system deterministically favors the child. Each workspace maintains its own operational state; archiving the parent does not automatically affect its children but is displayed as a source status.

Access modifiers follow a monotonic visibility rule across the inheritance hierarchy. A child may only adopt the same or more restrictive visibility than its parent, never a broader one. The modifier private enforces complete encapsulation, disallowing any tenant-wide or hierarchical exposure. Protected grants visibility to derived workspaces. Internal allows visibility across the entire tenant. Public enables cross-tenant visibility. Inheritance across tenants is permitted only in public scenarios.

A workspace can also be assigned to multiple tenants simultaneously. This allows shared visibility and reuse across organizational boundaries, provided that access modifiers and inheritance rules are respected.

The modifier sealed introduces an inheritance boundary. A sealed workspace cannot be inherited: it is a terminal node in the inheritance chain. This is useful for stabilizing reference implementations or preventing unintended specialization.

### Abstract Workspaces

A workspace can be marked as **abstract** (`Workspace.Abstract`, the *Abstract* switch in the settings step of the create, edit and copy wizards). An abstract workspace serves as the base of workspaces of the same kind: they inherit its classes, which are offered as bases of their own classes. Like an abstract class it is not instantiated: it holds no objects of its own. The object create wizard does not offer it, `/api/1/objects` refuses a create or copy in it with a translated message, a move into it is refused, the portal lists neither it nor its classes, and `ObjectManager.Add` refuses every other writer. The only exemption are the documents the workspace sets itself up with, its home page and the opening post of its template, which are written inside `WorkspaceSetup.Begin()`. A workspace that holds objects besides its home page cannot be marked abstract (`/api/1/workspaces` refuses the switch with the count, changed 2026-12-11; formerly the objects were kept and stranded): they have to be moved or deleted first. The opening post counts like any blog post. A workspace that already is abstract is left as it is, whatever it holds. An abstract workspace cannot be sealed. Its sidebar shows the workspace name with the badge *abstract* (`ControlSidebarItemHeader.Badge`) and leaves out the kind links (`ObjectKindConfiguredCondition` answers false) and the lists beneath them (page tree, timeline, recent objects, class tree and the lists of add-on kinds, gated by `WebFragment/Object/WorkspaceConcreteCondition`); the overview still shows the home page. The inheritance selections list abstract workspaces first and mark them. Being no place to work in, an abstract workspace is left out of the workspace dropdown (search, visits and favorites alike) and of the overview table and tiles (`WebRestApi/WorkspaceListFilter`). The quickfilter *Abstract* (`qf_abstract`) shows the abstract workspaces alone, and in the inheritance tree an abstract base appears as a context row above the workspaces derived from it. Wherever the table shows an abstract workspace, its key carries the badge *abstract*.

### Personal Workspaces

Every account can have one **personal workspace** (German *Benutzerbereich*), a workspace whose `Workspace.OwnerId` names the account (column `Owner`, unique, `SET NULL` when the account is removed, which leaves an ordinary workspace). The first entry of the avatar menu (`PersonalWorkspaceLinkFragment`, section `SectionAppAvatarPreferences`) links to it. An account without one is offered *Create personal workspace* instead. This opens the dialog `/workspaces/personal`, which only signed-in accounts may open (`RouteAuthorization`). The dialog loads the proposal from `GET /api/1/workspaces/personal`, creates the workspace with `POST` and follows its address.

- **Key and name** (`WebManager/PersonalWorkspaces`). The key is the user name when it fits the pattern of a workspace key. Otherwise every other character becomes a hyphen, runs of hyphens are folded and the key is cut to 10 characters, so `alice.engineer` becomes `alice-engi`. A number is appended while the key is reserved or taken (`admin` becomes `admin2`). The name is the display name of the account, followed by the user name in parentheses when another workspace carries it already. Both can be changed later like those of any workspace.
- **Content.** No template is applied: the workspace starts with a prose document class and its home page (`EnsureHome`), and the creation counts as the first visit.
- **Access.** The workspace carries two profiles: *Administrators* → `workspace_admin_policy` and *Signed-in users* → `workspace_view_policy`, so everyone signed in can read it and nobody else changes it. The owner administers the workspace without a profile: `PermissionManager` judges every chain whose workspace the caller owns as granted for whatever `workspace_admin_policy` carries. A profile edit therefore cannot lock the owner out. Only an active account owns anything (`OwnedWorkspacesOf`).
- **Protection.** The workspace endpoint detaches `OwnerId` from every create, copy and update payload, so nobody claims a workspace or hands one to another account. A copy of a personal workspace is an ordinary workspace. The creation is idempotent (a lock in the process, the unique index across replicas).
- **Lists.** The quickfilter *Hide personal workspaces* (`qf_hidepersonal`, `WorkspaceListFilter`) leaves the personal workspaces out of the overview table and tiles. Its key carries the badge *Personal* in the overview table (beside *abstract*, `Table.KeyCell`), which also offers the hidden check column *Personal*, and in the workspace step of the object create wizard the card carries the chip *Personal* (`ControlTileCard.Chip`).

**Owner of a workspace.** Every workspace records the account that created it (`Workspace.CreatorId`, column `Creator`, `SET NULL` when the account is removed), set by the workspace endpoint on create and copy from the caller, never from a payload; a personal workspace records its owner there as well, and the demo workspaces the administrator. The owner of a workspace - the account of a personal workspace (`OwnerId`), else its creator - administers it and everything in it (its classes) without a grant, whatever the grants say (`PermissionManager.OwnedWorkspacesOf`). The permission dialogs of the workspace and of its classes show the owner as their first row, the name with the badge *Owner*, locked: neither changed nor revoked (`409`). Unlike `OwnerId`, the creator does not make a workspace personal.

### Inheritance Rules

The rules are implemented once in `WebManager/WorkspaceInheritance` and applied by the inheritance selections (`/api/1/workspaces/inherited`, `/api/1/workspaces/{key}/inherited`), by the class selections across workspaces (`ClassWorkspaceSelection`) and by the validation of `/api/1/workspaces`:

|Modifier of the base |Reaches
|---------------------|--------------------------------------------------------------
|Private              |nobody; a private workspace is no base
|Protected            |the workspaces derived from it within a shared tenant
|Internal             |every workspace of a shared tenant
|Public               |every workspace, across tenants

Two workspaces share a tenant when their tenant lists overlap, or when neither names a tenant (both then belong to the installation itself). Saving a workspace is refused when its base does not exist, closes a circle, is sealed, is private, does not reach it through modifier and tenants, or is less visible than the workspace (monotonic visibility: Private < Protected < Internal < Public). Saving a base is refused when a workspace derived from it could no longer inherit from it, for example because the base is sealed, narrowed below the derived workspace or moved to another tenant. While the create dialog is filled in the tenants of the new workspace are not known yet, so its selection offers every base that is neither sealed nor private and saving judges the tenant; the edit dialog offers only the bases that reach the stored tenants. Saving is also refused when a change of tenants, modifier, seal or base would cut a class in another workspace off from its base class or from inherited fields (`workspace.classes.validation.conflict`).

Workspace copying preserves the source modifier, base workspace, tenant assignments, abstract flag and sealed flag when the request omits those properties. Explicit selections replace the corresponding values before validation and storage. An explicitly empty modifier selects Public.

## UI Concepts and Pages

The following UI mockups translate the abstract data models and lifecycle rules of workspace management into a concrete and tangible user experience. The goal is to ensure intuitive, efficient, and secure interaction with workspaces. All UI concepts presented here are based on the established and consistent UI patterns of the **KleeneStar** WebApp to ensure high recognizability and a short learning curve.

These mockups serve as a blueprint for the final design and specify navigation, the arrangement of controls, and the display of various system states. They illustrate how users are guided through the application to perform operations such as creating, managing, or archiving workspaces.

### Global Workspace Dropdown (Header)

The global workspace dropdown is a central and permanently available component in the application header. It allows for quick and context-aware switching between different workspaces without leaving the current view. The control displays the name of the active workspace and, upon interaction, opens a dropdown menu that provides a searchable list of all available workspaces. To increase efficiency, recently used workspaces are prominently placed.

The dropdown is personalized for each user. Without a search term, it displays recently opened workspaces first, ordered by the latest visit. Every entry carries a favorite mark like the quickbar's arrange menus: the favorites are listed first, under *Favorites*, and the favorite mark toggles a favorite in the menu itself (`POST /api/1/workspaces/favorite` `{ id, favorite }`; nobody signed in sees no favorites). Favorites not visited recently are appended so they are never hidden. *Add workspace* and *Workspaces* stay fixed below the scrolling list.
The system registers a visit whenever a user opens a workspace or its subpages. These subpages include the content view, object detail pages, and class management. This mechanism ensures active workspaces remain at the very top.
Entering a search term instantly switches the dropdown to a full-text search across all workspaces. If a user has no bookmarks yet, the dropdown displays the full workspace list so the control is never empty.
Both features rely on a per-identity `WorkspaceBookmark`. This is an (`Owner`, `Workspace`) pair containing a Favorite flag and a LastVisited timestamp. Accessing a workspace or its subpages updates the `LastVisited` time. Users can toggle the favorite flag via the overflow menu in the workspace management table. This bookmark model mirrors the `favorite` and `LastUsed` logic used for saved searches.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└───────────────────¦────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb───────┌─┴────────────────┐───────────────────────────────────────────────┐║
║│ / Service Desk  │┌────────────────┐│                                               │║
║└─────────────────││ Search         ││───────────────────────────────────────────────┘║
║┌Workspace ───────│└────────────────┘│───────────────────────────────────────────────┐║
║│[Name]           │ Workspace 0      │                                               │║
║│                 │ Workspace 1      │                                           […] │║
║│      [Icon]     │ ...              │                                      [Search] │║
║│                 │ Workspace n      │                      | Status  | Impact     + │║
║│                 ├──────────────────┤----------------------|---------|--------------│║
║│ Issue           │ Manage Workspace │ion disrupted         | Open    | High     […] │║
║│ ├─ Incident     │ + Add Workspace  │'t start              | Open    | Medium   […] │║
║│ ├─ Problem      │ <section>        │floor 3 offline       | Assigne | Medium   […] │║
║│ └─ ServiceReques└──────────────────┘ fails                | In Prog.| Low      […] │║
║│                      │░│ Remote desktop not reachable     | Open    | Medium   […] │║
║│                      │<│                                                           │║
║│                      │<│                                   ‹ Prev  1  2  3  Next › │║
║│                      │<│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║├──────────────────────┤░│                                                           │║
║│ [+] | [Setting]   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workspace Management (Page)

A dedicated management page exists for the comprehensive control of all workspaces in the system. This page serves as a central hub, offering a complete overview and powerful tools for managing the entire workspace inventory. In contrast to context-specific components like the global dropdown, this view provides a global perspective and offers advanced search and filtering capabilities.

The main component of this page is a tabular list of all workspaces. Each row represents a workspace and displays its most important attributes, such as name, key, current status, and type (e.g., standard or blueprint). To facilitate navigation even in extensive inventories, powerful search and filter functions are integrated directly into the interface. Furthermore, the page supports bulk operations, allowing administrators to select multiple workspaces to efficiently perform actions like archiving or deleting for the entire selection at once. A clearly visible button for creating a new workspace completes the feature set and serves as the primary entry point for expanding the system.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Workspaces                                                                       │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workspace Category────┐ ┌Workspaces─────────────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│ - All                │░│ My Workspaces                  [Search] [+ Add Workspace] │║
║│ - Category 0         │░│                                                           │║
║│ - Category 1         │░│ Name             | Key         | Status   | ...           │║
║│ - ...                │░│------------------|-------------|----------|---------------│║
║│ - Category n         │░│ Sales Operations | sales-ops   | active   | ...       […] │║
║│ - Archived           │░│ Engineering      | engineering | archived | ...       […] │║
║│                      │░│ Marketing        | marketing   | active   | ...       […] │║
║│                      │░│                                                        ¦  │║
║│                      │░│                                   ‹ Pre┌───────────────┴┐ │║
║│                      │<│                                        │ Edit           │ │║
║│                      │<│                                        │ Copy           │ │║
║│                      │<│                                        │ Manage Classes │ │║
║│                      │░│                                        │ Permissions    │ │║
║│                      │░│                                        │ <section>      │ │║
║│                      │░│                                        ├────────────────┤ │║
║│                      │░│                                        │ Delete         │ │║
║│                      │░│                                        └────────────────┘ │║
║│                      │░│                                                           │║
║├──────────────────────┤░│                                                           │║
║│                   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workspace Management (Sidebar)

Complementing the global dropdown, the sidebar offers a detailed view and direct interaction options for the currently selected workspace. This context-sensitive component is prominently placed in the main navigation or a dedicated management view and serves as the central dashboard for the respective workspace.

The sidebar visualizes essential metadata at a glance, such as the name, an icon, and the current status (e.g., active, archived, or whether it is a blueprint). Additionally, it provides direct access to central management functions. Actions like editing settings, copying, archiving, or deleting the workspace are immediately accessible via clearly labeled buttons.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk                                                                     │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workspace─────────────┐ ┌Workspace Content──────────────────────────────────────────┐║
║│[Name]                │░│                                                           │║
║│                      │░│ Incident                                              […] │║
║│      [Icon]          │░│                                                  [Search] │║
║│                      │░│ Title                            | Status  | Impact       │║
║│           [ Search ] │░│----------------------------------|---------|--------------│║
║│ Issue                │░│ VPN connection disrupted         | Open    | High     […] │║
║│ ├─ Incident          │░│ Outlook won't start              | Open    | Medium   […] │║
║│ ├─ Problem           │░│ Printer on floor 3 offline       | Assigned| Low      […] │║
║│ └─ ServiceRequest    │░│ File upload fails                | In Prog.| Medium   […] │║
║│                      │░│ Remote desktop not reachable     | Open    | High     […] │║
║│    ┌Workspace───────┐│<│ Password reset not possible      | Closed  | Low      […] │║
║│    │ Edit           ││<│ Wi-Fi outage in conference room  | Open    | High     […] │║
║│    │ Copy           ││<│ Teams notifications delayed      | Assigned| Medium   […] │║
║│    │ Manage Classes ││░│ Scanner not sending PDFs         | Assigned| Low      […] │║
║│    │ Permissions    ││░│ SharePoint access denied         | Open    | High     […] │║
║│    │ <section>      ││░│ Software update blocks startup   | In Prog.| High     […] │║
║│    ├────────────────┤│░│ Screen flickers intermittently   | Closed  | Medium   […] │║
║│    │ Delete         ││░│                                                           │║
║│    └───┬────────────┘│░│                                   ‹ Prev  1  2  3  Next › │║
║├────────¦─────────────┤░│                                                           │║
║│ [+] | [Setting]   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workspace Management - New/Edit (Modal)

A modal dialog window is used for creating a new or editing an existing workspace. This approach ensures a focused and distraction-free interaction by concentrating the editing process on a single, well-defined task without leaving the context of the parent management page. The modal is opened through dedicated actions such as the "+ New Workspace" button on the management page, an "Edit" command within the workspace table, or via the "Settings" button in the workspace sidebar.

The content of the modal dynamically adapts to the respective use case. In edit mode, the form fields are pre-filled with the data of the selected workspace. Critical, immutable fields such as the unique key ("Key") are read-only in this mode to maintain system integrity and referential consistency. When creating a new workspace, users have the option to derive it from an existing blueprint, which helps standardize configurations and promote system consistency.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspaceAddEditModal═══════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Workspace / Edit Workspace                                       │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│           Name*: [ Service Desk                                    ] │║     │║
║│     ║│            Key*: [ sd                                              ] │║ […] │║
║│     ║│        Category: [                                                 ] │║rch] │║
║│     ║│          Tenant: [ Tenant A, Tenant B                             ▼] │║     │║
║│     ║│          Active: [✓]                                                 │║---- │║
║│ Issu║│Access Modifier*: [ Private                                        ▼] │║ […] │║
║│ ├─ I║│          Sealed: [✓]                                                 │║ […] │║
║│     ║│        Abstract: [ ]                                                 │║ […] │║
║│ ├─ P║│       Inherited: [ None                                           ▼] │║ […] │║
║│ └─ S║│     Description: [                                                 ] │║ […] │║
║│     ║│       Blueprint: [ None                                           ▼] │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║├─────║                                                                        ║     │║
║│ [+] ║                                                       [Save] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workspace Management - Icon Edit (Modal)

In addition to editing textual and structural properties of a workspace, there is also the option to customize the associated icon. This makes it easier to visually distinguish workspaces within the management interface and the sidebar. In the selected workspace, the current icon is displayed in the sidebar and can be modified via an edit button. A modal window opens, allowing the icon to be replaced and, if necessary, resized or cropped. The system supports standardized icon sets to ensure consistent representation across different tenants, but also permits individual uploads when required. Once saved, the changes are immediately visible in the workspace sidebar without the need to reload the page.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspaceIconModal══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Edit Workspace Icon                                                  │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│             Select image by drag or double-click.                    │║     │║
║│     ║│                ┌────────────────────────────────────┐                │║ […] │║
║│     ║│                │              * * *                 │                │║rch] │║
║│     ║│                │               ***                  │                │║     │║
║│     ║│                │             *** ***                │                │║---- │║
║│ Issu║│                │               ***                  │                │║ […] │║
║│ ├─ I║│                │              * * *                 │                │║ […] │║
║│ ├─ P║│                └────────────────────────────────────┘                │║ […] │║
║│ └─ S║│                Zoom                                                  │║ […] │║
║│     ║│                  ──■───────────────────────────────                  │║ […] │║
║│     ║│                           [Select Image]                             │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│ ┌──────────────────────────────────────────────────────────────────┐ │║ […] │║
║│     ║│ │ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐ ┌───┐│ │║ […] │║
║│     ║│ │ │ □ │ │ ◇ │ │ ○ │ │ ◎ │ │ ◍ │ │ ◉ │ │ ◔ │ │ ◕ │ │ ▣ │ │ ◪ │ │ ◫ ││ │║ […] │║
║│     ║│ │ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘ └───┘│ │║ […] │║
║│     ║│ │ Icon  Icon  Icon  Icon  Icon  Icon  Icon  Icon  Icon  Icon  Icon │ │║     │║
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

### Workspace Management - Copy (Modal)

Copying a workspace allows for the rapid replication of existing structures and is particularly useful for reusing proven configurations. The function is provided via a separate modal dialog window, which can be called from the detail view or the management page.

When copying, a new workspace is created whose attributes (such as name, description, tags, and metadata) are copied from the original. System-critical properties like the key, creation time, and permissions are newly generated or explicitly requested. The modal allows the user to customize the name and description of the new workspace. Optionally, tags and context-dependent settings can be adopted or modified.

After confirmation, the new workspace is created and automatically integrated into the existing workspace list.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspaceCopyModal══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Copy Workspace                                                       │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│ You are about to copy the workspace 'Sales Operations'.              │║     │║
║│     ║│ Please adjust the details for the new workspace below.               │║ […] │║
║│     ║│                                                                      │║rch] │║
║│     ║│ Workspace Name*: [ Sales Operations (Copy)                         ] │║     │║
║│     ║│            Key*: [ newkey                                          ] │║---- │║
║│ Issu║│     Description: [ Copy of sales-related workflows and assets.     ] │║ […] │║
║│ ├─ I║│                                                                      │║ […] │║
║│ ├─ P║│   Include structure: [✓]                                             │║ […] │║
║│ └─ S║│ Include permissions: [✓]                                             │║ […] │║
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
║│ [+] ║                                                      [Copy] [Cancel]   ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workspace Management - Delete (Modal)

Deleting a workspace is a critical and irreversible operation that requires explicit confirmation from the user. To prevent accidental deletions, a modal dialog window is used. This modal is activated when the user initiates the delete action from the workspace detail view or the management page.

The dialog window clearly indicates which workspace is intended for deletion by explicitly stating its name and key. As an additional security measure, the user must type the key of the workspace to be deleted into a designated input field. Only when the input matches the workspace's key does the final delete button become active. This mechanism ensures that the action is performed consciously and deliberately. In addition to the confirmation button, the modal offers a clear option to cancel the process, allowing the window to be closed without making any changes.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspaceDeleteModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Delete Workspace                                                     │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│ Are you sure you want to delete the workspace 'Sales Operations'?    │║     │║
║│     ║│ This action cannot be undone.                                        │║ […] │║
║│     ║│                                                                      │║rch] │║
║│     ║│ To confirm, please type 'sales-ops' in the box below*:               │║     │║
║│     ║│ [                                                                 ]  │║---- │║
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

### Workspace Management - Permissions Management (Modal)

To manage the access rights of a workspace, a modal dialog window is used, which serves as the central interface for assigning groups, organizations and single accounts to context-specific policies. This modal allows for granular control over who may act with which roles and permissions within a workspace.

Access to the modal is granted via the "Permissions" button in the workspace management view. Displaying and using the dialog requires the `workspace_manage_profiles` permission. Within the modal, administrators can select groups, organizations and people and assign them suitable policies, for instance, for read access, editing, or administrative control.

Assignments are displayed in a tabular overview and can be adjusted or removed at any time.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkspacePermissionsModal═══════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│  Manage Permissions for 'Sales Operations'                           │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Works║│                                                                      │║─────┐║
║│[Name║│  Assign Group*: [ Admin ▼]                                           │║     │║
║│     ║│        Policy*: [ workspace_admin_policy ▼]                          │║ […] │║
║│     ║│                                                                      │║rch] │║
║│     ║│  [+ Assign]                                                          │║     │║
║│     ║│                                                             [Search] │║---- │║
║│ Issu║│                                                                      │║ […] │║
║│ ├─ I║│ Assigned Group       | Effective Policy                              │║ […] │║
║│ ├─ P║│----------------------|-----------------------------------------------│║ […] │║
║│ └─ S║│ Admin                | workspace_admin_policy                      X │║ […] │║
║│     ║│ User                 | workspace_view_policy                       X │║ […] │║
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

The sitemap defines the hierarchical structure and navigation paths of the user interface for workspace management. It ensures a clear organization of the pages, serves as the basis for routing within the web application, and is structured as follows:

|Path                                     |Page                  |Description
|-----------------------------------------|----------------------|-------------------------------------------------------------
|`/`                                      |Dashboard             |Central entry point of the application.
|`/workspaces`                            |Workspace Management  |Overview of all workspaces with search, filter, and management functions.
|`/workspaces/add`                        |Workspace Creation    |Form for creating a new workspace.
|`/workspaces/personal`                   |Personal Workspace    |Modal for creating the caller's personal workspace (signed-in accounts only).
|`/workspaces/{workspaceKey}`             |Workspace Detail View |Detailed view and actions for a single workspace.
|`/workspaces/{workspaceKey}/edit`        |Workspace Editing     |Form for editing the metadata of an existing workspace.
|`/workspaces/{workspaceKey}/copy`        |Workspace Copying     |Dialog for replicating an existing workspace with customizable fields.
|`/workspaces/{workspaceKey}/delete`      |Workspace Deletion    |Modal for confirming and executing the irreversible deletion of a workspace.
|`/workspaces/{workspaceKey}/permissions` |Workspace Permissions |Modal for managing profiles (group-policy assignments) for a specific workspace.
|`/workspaces/{workspaceKey}/import`      |Workspace Import      |Import of external workspace schemas.
|`/workspaces/{workspaceKey}/export`      |Workspace Export      |Export of the current workspace schema for reuse or transfer.


## API Interfaces (REST Endpoints)

For programmatic interaction, third-party integration, and automation purposes, **KleeneStar** provides a standardized REST API for managing class definitions within a workspace. The interface adheres to REST principles and uses JSON as the data exchange format. Authentication and authorization are handled by **KleeneStar**. Standard HTTP status codes indicate the outcome of each request, including success, validation errors, permission issues, or missing resources.

The management of workspaces is handled via the following endpoints:

|Endpoint                                                |HTTP Method |Description
|--------------------------------------------------------|------------|------------------------------------------------------------
|`/api/1/workspaces`                                     |GET         |Lists all available workspaces. The results are paginated and can be filtered by status and sorted.
|`/api/1/workspaces`                                     |POST        |Creates a new workspace. Requires at least a `name` and a system-wide unique `key` in the request body.
|`/api/1/workspaces/personal`                            |GET         |Answers the caller's personal workspace (`key`, `name`, `exists`, `uri`) or the key and name it would be created with; `403` for a visitor.
|`/api/1/workspaces/personal`                            |POST        |Creates the caller's personal workspace, or finds the existing one, and answers `{ id, key, uri }`; `403` for a visitor.
|`/api/1/workspaces/{workspaceKey}`                      |GET         |Retrieves the detailed information of a specific workspace by its key.
|`/api/1/workspaces/{workspaceKey}`                      |PUT         |Updates the metadata (e.g., `name`, `description`) of an existing workspace. The key is immutable.
|`/api/1/workspaces/{workspaceKey}`                      |DELETE      |Deletes a workspace.
|`/api/1/workspaces/{workspaceKey}/archive`              |POST        |Archives a workspace, placing it in a read-only state.
|`/api/1/workspaces/{workspaceKey}/restore`              |POST        |Restores an archived or temporarily deleted workspace, setting its status to `active`.
|`/api/1/workspaces/{workspaceKey}/profiles`             |GET         |Lists all profiles (group-policy assignments) for the specified workspace. Requires the workspace:manage_profiles permission.
|`/api/1/workspaces/{workspaceKey}/profiles`             |POST        |Creates a new profile, assigning a group to a policy within the workspace. The request body must contain groupId and policyId.
|`/api/1/workspaces/{workspaceKey}/profiles/{profileId}` |DELETE      |Deletes a profile for a specific group from the workspace, thereby revoking the group's permissions.
|`/api/1/workspaces/{workspaceKey}/import`               |POST        |Imports one or more workspace definitions from an external schema (e.g., JSON or YAML).
|`/api/1/workspaces/{workspaceKey}/export`               |GET         |Exports the current workspace schema for backup or reuse.

Standard error responses include `400 Bad Request` for validation errors (e.g., a key that is already taken), `401 Unauthorized` for missing authentication, `403 Forbidden` for insufficient permissions, and `404 Not Found` if the requested resource does not exist. A successful creation (POST) is acknowledged with `201 Created`, while a successful deletion (DELETE) results in a `204 No Content` response.

## Workspace Events

Workspace management utilizes an event-driven architecture model to communicate state changes transparently and reactively throughout the system. Events are published via the `WebExpress-EventManager`, which acts as the central event backbone. This allows other modules, plugins, or external systems to subscribe to relevant changes without being directly coupled to the `WorkspaceManager`.

The following events are published by the `WorkspaceManager` via the `WebExpress-EventManager`:

|Event Name          |Description
|--------------------|-----------------------------------------------------------------------------
|`WorkspaceAdded`    |Triggered when a new workspace has been successfully created.
|`WorkspaceUpdated`  |Signals changes to the metadata of an existing workspace.
|`WorkspaceRemoved`  |Indicates the permanent deletion of a workspace.
|`WorkspaceArchived` |Marks a workspace as archived, placing it in a passive state.
|`WorkspaceRestored` |Reports the restoration of a previously archived or deleted workspace.
|`WorkspaceCopied`   |Triggered when a workspace has been successfully duplicated.

The events contain a structured payload, including:
- The unique workspace key
- Timestamp of the action
- User or module context
- Type and source of the action

Through integration with the `WebExpress-EventManager`, these events are available both within the application and to connected subsystems.

## Permissions Model

The permissions model of **KleeneStar** is applied context-specifically to individual workspaces. The connection between the globally defined groups and policies is established through a Profile, which is valid exclusively within a specific workspace.

A profile defines which policy a holder - a global group, an organization or a single account - receives within a specific workspace. It functions as a context-aware role assignment and enables granular and flexible rights management.

- **Principle:** A user receives the rights defined by a policy for a workspace if a corresponding profile (Holder → Policy) names their account, a group they are a member of or an organization they belong to in that workspace.
- **Flexibility:** The same global group (e.g., "Marketing") can be assigned the `workspace_view_policy` (read-only access) in Workspace A and the `workspace_edit_policy` (write access) in Workspace B.
- **Management:** Users with administrative rights for a workspace (e.g., through the `workspace_admin_policy`) can create, edit, and delete profiles. This means they can manage the assignment of policies to groups, organizations and accounts for their workspace.

The following table lists the granular permissions required for comprehensive control of workspace management.

|Permission                  |Description
|--------------------------- |-----------------------------------------------------------------------------------
|`workspace_create`          |Allows the creation of new, isolated workspaces.
|`workspace_read`            |Grants read access to the metadata of a workspace (name, description, status, etc.).
|`workspace_update`          |Authorizes the modification of an existing workspace's metadata.
|`workspace_delete`          |Allows the permanent deletion of a workspace.
|`workspace_archive`         |Permits the archiving of an active workspace.
|`workspace_restore`         |Enables the restoration of an archived workspace.
|`workspace_copy`            |Authorizes the duplication of an existing workspace.
|`workspace_manage_profiles` |Allows the management of profiles (assignment of policies to groups) for a workspace.
|`workspace_read_content`    |Grants read access to the contents of a workspace (entities, attributes, etc.).
|`workspace_write_content`   |Allows the creation, editing, and deletion of content within a workspace.

These permissions are bundled into logical policies to represent typical use cases and responsibilities. The policies can be assigned to global groups within a c profile.

|Policy                     |Description                                                 |Included Permissions
|---------------------------|------------------------------------------------------------|-------------------------
|`workspace_admin_policy`   |Complete administrative control over a workspace.           |all `workspace_*`
|`workspace_edit_policy`    |Authorizes the management of a workspace's contents.        |`workspace_read`, `workspace_read_content`, `workspace_write_content`
|`workspace_view_policy`    |Grants read-only access to a workspace and its contents.    |`workspace_read`, `workspace_read_content`
|`workspace_creator_policy` |A global policy that allows the creation of new workspaces. |`workspace_create`

### What the reference implementation enforces

- **Built-in groups.** Besides the groups an administrator creates, two exist in every installation and nobody is a stored member of them: *Signed-in users* (`Group.AuthenticatedId`), which every caller that resolves to an account belongs to, and *Anonymous* (`Group.AnonymousId`), which every caller belongs to, signed in or not. A profile naming *Anonymous* is how a workspace is made public; a profile naming *Signed-in users* is how it is opened to every account. Neither can be deleted.
- **Default profiles.** A workspace created from a template - and every demo workspace of a fresh installation - starts with two profiles: *Admin* → `workspace_admin_policy`, *Signed-in users* → `workspace_edit_policy`. Nothing is granted to *Anonymous*, so an anonymous visitor is excluded.
- **A workspace profile reaches its contents.** `workspace_read_content` reads the objects and the structure they are drawn with, `workspace_write_content` changes the objects (edit, comment, attach, relate, transition, restore), and `workspace_update` - held by `workspace_admin_policy` alone - administers the structure of the classes: the class pages, fields, forms, workflows, priorities, statuses, agreements, calendars, security levels and templates. A profile on the class itself (`class_…`, `object_…`) still counts.
- **Holders.** A grant (`PermissionAssignment`) names one group, organization or account (`GroupId`, `OrganizationId`, `IdentityId`; `HolderId` answers whichever is set). `PermissionManager.PrincipalsOf` answers the ids that reach an account - its groups, itself, its organizations and those above them - for grants and for shares (`ShareRecipients`) alike, and `GrantHolderDirectory` is the list the dialogs offer. An organization stands for its active members: accounts, tenants and active groups, those of its sub-organizations included.
- **A removed holder leaves its grant behind.** Removing a group, an account or an organization empties the holder of its grants instead of deleting them: a resource whose last grant vanished would count as unadministered and be open to everyone. An import does the same with a grant whose holder this installation does not know. The dialog shows such a grant as *Removed group, account or organization*, and it can be revoked there. Where no grant on the chain has a holder any more, the members of the *Admin* group hold every permission on it, as its owner does, so that somebody can grant it anew; everybody else stays refused.
- **Effective access.** An active account receives the combined grants of its active groups, its organizations and the account itself. Revoking a workspace profile leaves independent class grants in effect. Structural inheritance through a base workspace or class does not copy its profiles to the derived resource.
- **Profile administration.** The dialog and its API require `workspace_manage_profiles` for a workspace or `class_manage_permissions` for a class. A workspace administrator inherits permission to manage class profiles. These operations require no additional global role. Individual checks and list filters compare scope names and identifiers without regard to case.
- **Unadministered is open for use, closed for administration.** A workspace without any profile refuses nobody its content, but its administration belongs to the members of the *Admin* group until a profile says otherwise.
- **Enforced everywhere.** Every page guards the route it names (`RouteAuthorization`, applied by `PageGuardFragment`), every object read and every workspace list is narrowed to what the caller may read (`ContentVisibility`, in the object manager), and every endpoint that writes asks before it writes (`ContentAuthorization`, `RestApiCrudClassStructure`) and answers `403`. Creating a workspace needs a signed-in caller.

## Conclusion

The document "KleeneStar Workspace Management" provides the conceptual foundation for a reference implementation. It outlines core functional requirements across data modeling, architecture, and user interfaces, and defines the lifecycle of a workspace including a flexible permissions model based on context-specific profiles. As a high-level blueprint, it intentionally omits technical detail in key areas. Concurrent access handling is left open and must be defined during implementation, and so are long-running operations like copying or archiving large workspaces, asynchronous processing, and the retention logic from the state diagram. The focus lies on core functional flows. The other gaps have since been closed by the reference implementation and are no longer open: **persistent storage** is EF Core through `KleeneStarDbContext`; **validation** is the gate of `/api/1/workspaces`, which demands key and name on a create, refuses the reserved keys and refuses duplicates of either (see *The required fields are actually required* in [kleenestar.workspacetemplate.md](kleenestar.workspacetemplate.md)); **user notifications** are raised by the `WorkspaceManager` on every change through `CoreHub.AddNotification`; and the **audit system** is the installation-wide, hash-chained log of [kleenestar.audit.md](kleenestar.audit.md), which subscribes to the workspace manager's events centrally.
