![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Search and Saved Searches

Search in **KleeneStar** is a single, cross-cutting surface that queries objects across *every* workspace at once — independent of the per-workspace object views. Where the workspace content pages scope their tables to one workspace, the global search page runs an unscoped query over all objects and returns matches from all workspaces side by side. The goal is one fast, consistent "find anything" entry point that is always reachable from the application header.

Search is driven by **WQL** (the WebExpress query language). A query such as `Summary ~ "incident"` or `Key ~ "SD-9000"` is parsed, translated into a query of the database and answers a paginated result set. There is no search index beside the database; one for the objects is planned for large installations. The search bar offers WQL autocomplete and a short history of recent expressions.

On top of the ad-hoc search sits the **saved search** concept: a named, reusable WQL query that its owner can mark as favorite, run, edit, delete — and **share**. A saved search is private until its owner shares it with accounts, groups and organizations — through *Share* in the "…" menu beside the search, or on the *Sharing* tab when saving a new one — in the field *View* (they see and run it) or *Edit* (they also change it; editing includes viewing). There is no permission dialog: sharing replaces it, and deleting it stays the owner's. Recipients find it under *Shared with me*. Saved searches back two surfaces: the search-page sidebar (the owner's saved searches, favorites first, then those shared with the caller) and the "recently used" navigation list. A saved search records the moment its owner last ran it so the recency ordering stays current.

The `SavedSearchManager` is responsible for the lifecycle of saved searches. It ensures that:
- Saved searches are valid and attributable (every saved search has an owner and a WQL query the search page can run), and private until shared (`IsGranted`, `GetSharedWith`).
- Running a saved search quietly bumps its `LastUsed` timestamp so the "recently used" ordering reflects real usage.
- A favorite is a quiet, per-owner pin that floats a saved search to the top of the sidebar.
- A reactive event surface (`SavedSearchAdded`, `SavedSearchUpdated`, `SavedSearchRemoved`) is published so subscribers can react without depending on the manager.

The `SavedSearchManager` is complementary to the `ObjectManager`: objects (across workspaces) provide the search corpus, while saved searches add a personal, reusable layer of named queries on top.

## Lifecycle and States

The ad-hoc search itself is stateless — it is just a query. A **saved search** follows a minimal lifecycle with the states active and deleted.

- **active:** The saved search is visible in the sidebar and the recently-used list, and can be run, edited, and marked as favorite.
- **deleted:** The saved search has been removed by its owner and is no longer listed or runnable. Deletion is performed through the manager's `Remove` path.

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                      KleeneStar Saved Search State Diagram                           ║
╠══════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                      ║
║                       new   ╔════════╗      delete      ╔═════════╗                  ║
║                        ───► ║ active ├──────────────────► deleted ║                  ║
║                             ╚════╤═══╝                  ╚═════════╝                  ║
║                              ▲   │                                                   ║
║                   favorite / │   │ run (bumps LastUsed)                              ║
║                       edit   └───┘                                                   ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

`RecordUse` (run) and `SetFavorite` (pin) are *quiet* mutations: they update `LastUsed` / `Favorite` without raising a user-facing notification, because they fire on every run / toggle. `Add`, `Update`, and `Remove` are the loud mutations that own the create / update / delete toasts.

## Data Model and Relationships

A saved search is bound to exactly one identity (its owner) and carries a WQL query string that is evaluated against all objects when the saved search is run. The search has no foreign key to a workspace — its query deliberately spans every workspace.

- Key attributes: id (stable Guid), name, description (optional; the prose editor's document, printed through `ProseText`), query (WQL string), favorite (bool, the owner's pin), lastUsed (DateTime, the owner's), state, created, updated.
- Required reference: owner (the identity the saved search belongs to).
- Sharing is twofold. `SharedWith` and `SharedEditWith` (JSON lists of account, group and organization ids, `GuidListConverter`) are the two fields *View* and *Edit* of the share dialog (and of the add dialog's *Sharing* tab), as on a hierarchy path: the view list carries reading (run, `savedsearch_read`), the edit list changing and reading (`savedsearch_update`), the group *Signed-in users* stands for everyone, an organization reaches its active members and those of its sub-organizations, the anonymous group and the owner are never listed, and an editor is left out of the view list (`WebPermission/ShareRecipients`, `WebControl/ShareSelection`, shared with the hierarchy paths). Deleting it and changing the lists stay the owner's; a saved search knows no grants (the former scope `savedsearch`, its policies and its permission dialog were removed - leftover `PermissionAssignment` rows of that scope are ignored).

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                       KleeneStar Search Data Model                                   ║
╠══════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                      ║
║     ┌──────────┐ 1                                  * ┌─────────────┐                ║
║     │ Identity ├──────────────────────────────────────► SavedSearch │                ║
║     └──────────┘                  owner               └──────┬──────┘                ║
║                                                              │ Query (WQL)           ║
║                                                              │ evaluated over        ║
║                                                              ▼                       ║
║     ┌───────────┐ 1                * ┌────────┐     evaluates      ┌───────────────┐ ║
║     │ Workspace ├─────────────────────► Object ◄───────────────────┤      WQL      │ ║
║     └───────────┘   (every one)      └────────┘                    └───────────────┘ ║
║                                                                                      ║
║   The global search runs one WQL query over the objects of ALL                       ║
║   workspaces; a SavedSearch simply persists that query for one identity.             ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

The `SavedSearch` entity lives in the `SavedSearches` table and references the owning `Identity`. Because every query runs through the same WQL parser (`KleeneStarDbContext` implements WebIndex's `IQueryContext`), the same WQL expression that a saved search stores is exactly what the ad-hoc search bar accepts.

## Software Architecture

The `SavedSearchManager` mirrors the architecture of the other domain managers. It is a WebExpress component registered via reflection from `KleeneStar.Core.WebManager.SavedSearchManager`, exposed via the `ISavedSearchManager` interface, and resolved by callers through `CoreHub.SavedSearchManager`. Persistence is delegated to `ModelHub.SavedSearch` (the partial class that holds the query, insert, update, and delete code), which talks to the `KleeneStarDbContext`.

The ad-hoc search has no manager of its own: the results table is fed by the unscoped object table endpoint (`/api/1/objects`), and the WQL autocomplete is served by the WQL prompt endpoint (`/api/1/objects/wql`). The HTML surface is composed entirely from page-scoped fragments on the search page.

**References as text.** A property of the object that is a record (`Workspace`, `Class`, `Creator`, `Assignee`, `Updater`, `SecurityLevel`, `Parent`) compares as the property the record's type marks with WebIndex's `[WqlText]`, the one its `ToString` returns: the name (of a parent its summary). `Workspace ~ "inventory"` needs no `Workspace.Name`, `order by Workspace` sorts by the name, and a path into the record (`Workspace.Key`) still reaches every property. The condition reads the property, so it translates into SQL.

**Fields in WQL.** Besides the properties of the object, a statement names the fields of the classes (`WebQuickfilter/ObjectFieldAttributes`, registered with the index manager at start, so every parser over objects knows them): `Priority = "High"`, `StoryPoints > 3`, `DueDate is null`. The name is the field's name without blanks and punctuation (`Story Points` → `StoryPoints`); a name an object property or a WQL keyword carries is left out, as are attachments, passwords, avatars and cascading references. Numbers, ratings, sliders and estimates compare as numbers, dates as dates, booleans as truth values, everything else as text (an editor document as its words); a name shared by fields of different kinds compares as text. A reference stores the ids of its targets but compares as their summaries (`StorageLocation = "Shelf 1"`), read through `ObjectManager` and `ContentVisibility`, so a target the reader may not read compares as none; a reference to several objects meets a condition when one of them does, and an ordering joins the summaries. A reference field is also the start of a path into the objects it names (WebIndex's `IWqlPathAttribute`, `WebQuickfilter/ObjectFieldAttributes.Paths.cs`): after a dot follows a property of the object (`Manufacturer.Key`, `Manufacturer.Description` as its words, `Manufacturer.Workspace.Name`) or a field of their classes (`StorageLocation.Room`), and a field that is again a reference continues the path to any length (`StorageLocation.Supplier.Summary`). Every step follows only the targets the reader may read (`ObjectManager.GetObjectIds`), property values are projected in one query per step, and the condition is resolved into a set of object ids like the one on a field; the members offered after the dot are the object's properties and every field of the same set. Each condition on a field is evaluated against the stored `Value` rows when the statement is built and replaced by the set of the matching object ids (WebIndex's `IWqlResolvedAttribute`), so it runs in memory and in the database alike; an object without a value counts as none (`Priority != "High"` includes it). The sets carry ids only; visibility is still decided by the narrowed object reads. An ordering by a field reads the value per object. The object prompts (`KleeneStarRestApiObjectWqlPrompt`) offer only the fields the view forms of their classes show and suggest their values (options, statuses, priorities, accounts, summaries of the referenced objects, else stored values of readable objects); they still accept every field, as the endpoints do. The portal prompt offers no fields. A word search (`~`) on a field matches whole words in every view, also where a property is searched for parts of words in the database (`Status ~ "progress"` finds *In progress*, `Status ~ "prog"` does not).

**References in WQL.** A reference of the object is followed with a dot: `Workspace.Name = "IT Service Desk"`, `Workspace.Key in ("SD", "DEV")`, `Class.Name = "Incident"`, `Assignee.Name = "Anika Singh"`, `Parent.Key = "SD-12"`, `Parent.Workspace.Key = "SD"`. Foreign keys and credentials carry `[WqlIgnore]` and are not reachable on any path. The prompt continues past a reference: the complete name (`Workspace`) is offered with the paths into it, `Workspace.` with the properties of the workspace (collections of objects left out). The object prompts suggest the values of `Key`, `Summary`, `Parent.Key`, `Parent.Summary`, `Class.Name`, `Workspace.Key`, `Workspace.Name`, `SecurityLevel.Name`, `Creator.Name`, `Assignee.Name` and `Updater.Name` from the database, read for the reader (`WebRestApi/ObjectWqlValues`).

**Approvals in WQL.** `approvalPending()`, `approvalAwaitingMe()`, `approvalOverdue()`, `approvalApproved()`, `approvalRejected()` and `approvalCancelled()` find objects by their approvals, `approvalPending("CAB")` those under one policy (`WebQuickfilter/WqlApproval`, see [approvals](kleenestar.approval.md)): `approvalOverdue() and Workspace.Key = "DEV"`. Like `within("KEY")` they are predicates, whole conditions bound to a set of object ids when the statement is parsed.

**Service levels in WQL.** `slaBreached()`, `slaAtRisk()`, `slaPaused()`, `slaMet()` and `hasSla()` find objects by their service levels, `slaBreached("First response")` by one policy or target (`WebQuickfilter/WqlSla`, see [SLA](kleenestar.sla.md#finding-tickets-by-their-service-levels)): `slaAtRisk() and Assignee = currentUser()`. They are predicates bound to a set of object ids like the ones above; the prompt offers the names of the policies and targets.

**Links in WQL.** `linkedTo("KEY")`, `hasLink()`, `linkedWith(…)` and `linkedChain("KEY", "type")` find objects by their relations (`WebQuickfilter/WqlRelation`, see [relations](kleenestar.relation.md#finding-objects-by-their-relations)): `linkedWith(Class.Name = "Server", "blocks") and Assignee = currentUser()`. Like `within("KEY")` they are predicates bound to a set of object ids when the statement is parsed. The prompt offers the keys of the objects, the relation types and the directions as arguments (`KleeneStarRestApiObjectWqlPrompt.GetArgumentSuggestions`).

**Labels in WQL.** `hasLabel("urgent")` finds the objects with a label, `hasLabel("urgent", "vip")` those with any of several, without regard to case (`WebQuickfilter/WqlLabel`). It is a predicate bound to a set of object ids like the ones above; the prompt offers the labels the reader can see. The editor add-on `ks-labels` links to this search.

**Open and done in WQL.** `isDone()` finds the finished objects, `isOpen()` all others (`WebQuickfilter/WqlState`): `Kind = "issue" and isOpen() and Assignee = currentUser()`. An object is finished when a workflow field of it stands in a state of the category *Done*, whatever the state is called in its class; one without a workflow or without a state is open. Both take no argument and are bound to a set of object ids like the ones above. The [editor add-ons](kleenestar.editoraddons.md#the-filter-of-an-add-on) filter with them.

**Equal means contains the words.** In the database `=` on a text searches its words, so `Workspace.Key = "KB"` also finds the workspace `KBX` and `Class.Name = "Page"` the class *Home Page*; `in (…)` compares alike.

**Search in all texts.** `fulltext("server")` finds the objects that contain a text somewhere, `~ "server"` is its short form (`WebQuickfilter/WqlFulltext`, `WebQuickfilter/ObjectFulltext`): `~ "server" and Priority = "High"`. Both are one predicate: WebIndex reads a condition that begins with `~` as a call of the predicate the application names (`IndexManager.RegisterWqlTextPredicate`), and refuses it where none is named. A field name before `~` keeps its meaning.

|Place               |Compared as
|--------------------|--------------------------------------------------------------------------
|key, title          |their text
|description         |the words of the editor document or of the whole workbook
|fields of the class |own and inherited ones that are active: a text as it is, a document and a workbook as their words, a reference and a cascading reference as the titles of their targets, a cascading choice as its path, a state as its name, a person as the name
|not searched        |passwords (a hit would tell them letter by letter), attachments, avatars and truth values

- **Match.** The text is searched as it is, anywhere in a value and without regard to case, also for letters such as *ü*. There are no wildcards. An empty text is refused (`wql.fulltext.empty`).
- **What the reader may read.** Objects and the targets of references are read through `ObjectManager`; a target the reader may not read has no title here and finds nothing. Fields count only where the reader holds `FieldReadValuesPermission` for the class (`ContentVisibility.ClassesWithoutFieldValues`).
- **Cost.** The store cannot tell the words of a document or the title of a target, so the texts of all readable objects are read and compared in memory, once per statement. Narrow a rule of the automation that runs with every change by its trigger, not by this search.

**Order by relevance.** `order by relevance` puts the best matches first. It is also the order of a statement that uses `~` (or `fulltext`) and names none; a statement with an order of its own, and one without a search in a text, are ordered as before. The order is a `WqlTextRanking` of WebIndex, registered with `IndexManager.RegisterWqlRanking`:

1. how many of the searched texts are found in the key or the title,
2. how many of the others are found elsewhere, in the description or in a field,
3. the last change, newest first, and the id, which keeps the pages apart.

A text searched in several places counts once, at its best place; a negated condition (`not`, `!~`) counts for nothing. The weights are the conditions of the statement themselves, bound to what the reader may read and guarded like them, so the order tells nothing of hidden content. They are part of the query and sort before it is paged. `~` on a property compares there as it does in the condition: whole words in memory and in the fields, parts of words in some properties in the database.

Lists that order by themselves keep that order unless they say otherwise: the table of an overview uses the relevance until a column is chosen (`RestApiObjectKindTable.Order`), boards and the editor's flat object list do not use it. A field named *Relevance* can still be compared; after `order by` the name stands for the order.

**A compiled condition is a snapshot.** Predicates and conditions on fields hold the ids read when the expression was compiled. `WqlFilter.Compile(wql, out bound)` tells such a condition from one that may be cached; a caller that keeps compiled conditions (the rules and flows of the automation) compiles a bound one anew each time.

**Former values in WQL.** `was`, `was not`, `was in (…)`, `was not in (…)` and `changed` ask the commit chain instead of the current record (`WebQuickfilter/WqlObjectHistory`, see [versioning](kleenestar.commit.md)), narrowed by `after`, `before`, `during (a, b)` and `by`:

```wql
Assignee was "Max Power" and Assignee != "Max Power"
Priority was in ("High", "Critical") during ("2026-01-01", "2026-03-31")
State changed after "2026-01-01" by currentUser()
```

- **Attributes.** `Summary`, `State`, `Assignee`, `Parent` (also `Parent.Key`), `SecurityLevel` and every class field that can be compared, workflow fields included. Other properties (`Class`, `Workspace`, `Updated`) have no recorded history the search reads and are refused with a message.
- **Time.** A value is held from the commit that set it to the next one that changed the attribute, so a period finds the objects that held it within, not only those it was set in. The current value counts. Times are UTC. `changed` does not count the creation.
- **Gaps.** An object without a commit on the attribute has held its current value since its creation, by nobody; what the first commit replaced counts as held from the creation of the object on. A current value the last commit does not name (deleting a security level clears its objects without a commit) counts as held now. None of them meets a condition with `by`.
- **Names.** References are recorded as ids and compared by the current name: a renamed account is found by its new name, a deleted one no longer (it compares as `null`). `by` compares the current name of the author, for a deleted account the one recorded with the commit.
- **Rights.** Found are readable objects only, and only those of classes whose history the reader may read (`object_read_history`). A reference to an object the reader may not read, or to one that is gone, compares as `null`, and a change among such references is none. The negations (`was not`, `not X changed`) are the readable objects the condition did not find, and so include those whose history is closed to the reader.
- **Not searched:** deleted objects, comments and relations.

The condition is bound to a set of object ids when the statement is parsed; `WqlFilter.Compile` reports it as bound and it is never cached.

**Hidden parents.** `Parent.Key`, `Parent` and every other path through the parent read a parent the caller may not read as absent, in conditions and in `order by` (`WebPermission/ObjectReferenceGuard`). `ObjectManager` guards every query, `WqlFilter.Compile` every condition evaluated in memory; a condition that reaches the parent is reported as bound, since it answers for one reader.

**Functions of the acting account.** `currentUser()` is the display name of the acting account and `currentGroups()` the names of its groups (`WebQuickfilter/WqlIdentityFunctions`, the scalar `WqlCurrentUser<T>` and the set function `WqlCurrentGroups<T>`, registered with the index manager as open generic types at start and added by `WqlWithin.CreateParser`, so every parser knows them): `Assignee = currentUser()`, a user field `Owner = currentUser()` (it stores the name), `Team in currentGroups()`, `Team in ("Ops", currentGroups())`, `Team not in currentGroups()`. The account is the one `ISessionManager.GetCurrentIdentityId` answers when the query runs: the caller, or the identity of a `BeginIdentity` scope, so a saved search, an insight or a dashboard widget written with them shows each reader their own records and an automation rule its rule identity's. The groups are read through the stored account like the permissions (`PermissionManager.GroupsOf`): its active groups plus the built-in *Signed-in users* and *Anonymous*. Nobody acting, `currentUser()` is null, which no person equals (`=` finds nothing, `!=` everything), and `currentGroups()` is *Anonymous* alone. The comparison is the one of a written name: `=` on a person is a phrase search, so `currentUser()` also matches a longer name that contains it. `currentGroups()` is a WebIndex set function (`WqlExpressionNodeFilterFunctionSet`): it stands only after `in` and `not in`, alone or within the list, anywhere else the statement is refused (`wql.function_set_misplaced`); the prompt offers it after `in`. A translatable query computes both values when it is built, so the database receives constants.

```
╔KleeneStar.Core═══════════════════════════════════════════════════════════════════════╗
║                                                                                      ║
║                              ┌────────────────────┐                                  ║
║                              │ <<Interface>>      │                                  ║
║                              │ IComponentManager  │                                  ║
║                              ├────────────────────┤                                  ║
║                              └────────Δ───────────┘                                  ║
║                                       ¦                                              ║
║                     ┌─────────────────┴─────────────────────┐                        ║
║                     │ <<Interface>>                         │                        ║
║    ┌----------------┤ ISavedSearchManager                   │                        ║
║    ¦                ├───────────────────────────────────────┤                        ║
║    ¦                │ SavedSearchAdded:Event                │                        ║
║    ¦                │ SavedSearchUpdated:Event              │                        ║
║    ¦                │ SavedSearchRemoved:Event              │                        ║
║    ¦              1 ├───────────────────────────────────────┤                        ║
║    ¦                │ GetSavedSearch(Guid):SavedSearch      │                        ║
║    ¦                │ GetForOwner(Guid):                    │                        ║
║    ¦                │   IReadOnlyList<SavedSearch>          │                        ║
║    ¦                │ GetRecent(Guid,int):                  │                        ║
║    ¦                │   IReadOnlyList<SavedSearch>          │                        ║
║    ¦                │ Add(SavedSearch):ISavedSearchManager  │                        ║
║    ¦                │ Update(SavedSearch):                  │                        ║
║    ¦                │   ISavedSearchManager                 │                        ║
║    ¦                │ Remove(Guid):ISavedSearchManager      │                        ║
║    ¦                │ RecordUse(Guid):SavedSearch           │                        ║
║    ¦                │ SetFavorite(Guid,bool):SavedSearch    │                        ║
║    ¦                └────────────────Δ──────────────────────┘                        ║
║    ¦                                 ¦                                               ║
║    ¦ create         ┌────────────────┴──────────────────────┐                        ║
║    └----------------► SavedSearch                           │                        ║
║                     ├───────────────────────────────────────┤                        ║
║                     │ Id:Guid                               │                        ║
║                     │ Name:String                           │                        ║
║                     │ Description:String                    │                        ║
║                     │ Query:String (WQL)                    │                        ║
║                     │ OwnerId:Guid                          │  ┌─────────────────┐   ║
║                     │ Owner:Identity                        │  │ <<Enum>>        │   ║
║                     │ Favorite:Bool                         │  │ SavedSearchState│   ║
║                     │ LastUsed:DateTime                     │  ├─────────────────┤   ║
║                     │ State:SavedSearchState                │  │ Active          │   ║
║                     │ Created:DateTime                      │  │ Deleted         │   ║
║                     │ Updated:DateTime                      │  └─────────────────┘   ║
║                     └───────────────────────────────────────┘                        ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Persistence

The `SavedSearch` entity is persisted in the `SavedSearches` table and references the owning `Identity`. The `GetForOwner` retrieval returns the owner's active saved searches ordered favorites-first and then by name (the sidebar order); `GetRecent` returns them ordered by `LastUsed` descending and capped (the "recently used" order). A default set of example saved searches is seeded for the bootstrap admin identity so the surfaces are populated on first run.

## UI Concepts and Pages

Search is reached from the application header. The header object dropdown lists the calling identity's recently opened objects and, below a divider, a titled **Search** section whose entry opens the global search page (this replaced the former standalone header search field and the separate saved-search dropdown). The global search page itself hosts the search bar, the cross-workspace results table, the pagination, and the saved-search sidebar.

### Direct Access by Key

The header search box and the search page match a term against summary and key. A term that is exactly the current or former key of a readable object lists that object first in the header suggestions, and submitting it (`/search?q=DEV-1`) redirects to the object's page instead of searching. A saved search that runs (`use`) is never redirected.

### Global Search Page

The search page renders the WQL search bar in the view header, the cross-workspace results table in the primary section, and the saved searches in the sidebar. Typing in the search bar (or running a saved search) re-queries the unscoped object table and repaginates the results.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Search                                                                           │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Saved searches────────┐ ┌Search across all workspaces───────────────────────────────┐║
║│                      │░│                                                           │║
║│  + New search        │░│ [ Summary ~ "incident"                                  ] │║
║│                      │░│                                                           │║
║│  SAVED SEARCHES      │░│ Key      | Summary                  | Workspace  | …      │║
║│  ★ My open incidents│░│----------|-------------------------|------------|---------│║
║│  ★ High prio · week │░│ SD-1042  | VPN drop                | ServiceDesk| …       │║
║│  Login flow tickets  │░│ INC-204  | Login flow broken       | ServiceDesk| …       │║
║│  Service desk backlog│░│ DEV-88   | Incident postmortem     | Software   | …       │║
║│                      │░│ CMDB-12  | Incident impact mapping | CMDB       | …       │║
║│  + New saved search  │<│                                                           │║
║│                      │<│                                   ‹ Prev  1  2  3  Next › │║
║├──────────────────────┤░│                                                           │║
║│                   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Behaviour

- The search bar is an advanced-search control bound to the WQL prompt endpoint (`/api/1/objects/wql`), which offers WQL autocomplete and a short history of recent expressions. Its content id drives the results table's `BindSearch`, so the table re-queries as the user types.
- **The history is the caller's own, and it is recorded rather than illustrated.** Every prompt derives from `KleeneStarRestApiWqlPrompt<T>`, which answers `GetHistory` from `WqlHistory` — one row per query an identity has run, persisted, capped at 20 and cascaded off the account. It is written where a query is *executed*, by `KleeneStarRestApiTable<T>.Filter(IWqlStatement…)`, which the framework reaches only after the parser accepted the expression; the prompt's own `analyze` endpoint cannot stand in for that, because it fires on every keystroke and again for the pre-submit validation and so cannot tell a finished query from a half-typed one. Both ends name the queried type as the *subject*, which is what lets the prompt read back what the table it feeds has run — so the global object search, an issue list and an asset inventory share one history (same attributes, same expressions) while unrelated entities keep theirs apart.
- The results are a view with two presentations, switched in the view header: **Table** (`SearchViewTableFragment`, `/api/1/objects/table`) and **List** (`SearchViewListFragment`, `/api/1/objects/list`) - a master-detail view whose pane shows the reduced reading view of the selected object (`CoreHub.ObjectKindManager.ResolvePreviewUri`). Both are bound to the same search field, quickfilter bar and pager and seeded with the same query; both return objects from **every** workspace. The table has the columns **Key**, **Summary**, **Workspace** and **Description**, offers its column chooser always (`WebControl/ColumnChoosingDataTable` writes `data-allow-column-remove`, because the chooser otherwise lives in the header of the options column, which exists only while rows carry a menu) and gives each row an *Open* entry. Both endpoints count the whole result (`RetrieveTotal`), so the pager offers every page - the table used to report the size of the page it returned.
- The sidebar lists a `+ New search` entry (clears any applied query), the owner's saved searches (favorite ones first; each carries the star of the search menu in the header - shown on hover, in the warning colour for a favorite - which marks it through `/api/1/savedsearches/favorite` and moves it among the favorites at once, without a reload; the framework's sidebar rebuilds its links and keeps no data of its own, so `SearchSidebarSavedFragment` names the address and the own searches in the meta tags `kleenestar.savedsearch.favorite` and `kleenestar.savedsearch.own`, and `kleenestar.core.search.saved.js` adds the stars to the links `ss-{id}`), and — under *Shared with me* — the saved searches others shared with the caller. There is no *new saved search* entry: a saved search is made from the search on screen, with the save button. Clicking a saved search runs it (the running one is marked active); double-clicking opens its edit modal where the caller may change it. The tooltip is the description as words, else the query. The entries are framework `ControlSidebarItemLink`s, which bind path variables only, so each entry keeps its own `use` query.
- Running a saved search navigates to `/search?use=<id>` (`WebFragment/Search/SavedSearchRun`). The page resolves the query from the **stored** record — only when the caller may see it — titles itself by the saved search, seeds the results table with the query (state key `wql`) and opens the advanced search in WQL mode on it (`ControlAdvancedSearch.Wql`, emitted as `data-wql`). For the owner it stamps the saved search as just used. An ad-hoc expression can be handed over as `/search?wql=<query>`; `use` wins.
- In the search control stand the controls of `WebControl/SavedSearchAdvancedSearch`: **Save search** (a new saved search; while a saved search runs and the caller may change it, that one) and a **"…" menu** (`ControlDropdown`, left out when empty) with **Save as new** (only beside a saved search the caller may change), **Share** (owner only; the share dialog, see below), **Delete** (owner only; after the delete the script opens the plain search page, since the deleted search cannot run any more). The delete dialog binds the saved search through `ItemId` - it used to address no record. The menu's entries keep their `data-ks-savedsearch-carry` mark, because the dropdown script rebuilds its entries with their data attributes. The dialogs they open receive the expression *on screen* — typed but not submitted included — in their `wql` parameter, which the script appends on click; a basic term is saved as `Summary ~ "<term>"`, which is what the basic search matches. The buttons are rendered as children of the search host (`.ks-savedsearch-actions`); `SearchCtrl` moves them into its extended content beside the input.
- **Columns are part of the saved search** (`SavedSearch.Columns`, the JSON of `WebRestApi/TableLayout` - id, visibility, width per column). The results table's address carries `?use=<id>` while a saved search runs (`SearchViewTableFragment`, set through `WebEx.CurrentRequest` in the data-service preset), and `Objects/Table` then shows that layout and stores a change of it into the saved search (`ISavedSearchManager.SetColumns`, quiet) when the caller may change it - otherwise into the caller's own layout **for that saved search** (session key `…Objects.Table@savedsearch:<id>`), so a reader can rearrange without rearranging it for everybody. A saved search that never had columns shows the caller's own layout of the table. A new saved search takes over the layout on screen (`Objects.Table.CurrentLayout`: the running saved search's - the add dialog names it with `use` - or the caller's own); a copy copies the original's. The rows emit their cells in the effective column order, since the client pairs them by position (the table ignored its `columns` argument before, so a reordered layout mislabelled the cells).
- **Quickfilters per saved search.** While a saved search runs, `SearchViewQuickfilterFragment` shows its bar, served by `/api/1/savedsearch/{id}/quickfilter` (view key `savedsearch`, context = the saved search's id; `CustomQuickfilter` rows, the dialogs `Quickfilters/Add|Edit` routed by `QuickfilterService`). A chip is its author's; switched to shared it is offered to everybody who may see the saved search. Only a caller who may read the saved search gets chips or may define one; a chip is changed or removed by its author or by whoever may change the saved search. `Objects/Table` applies the active chips (`CustomQuickfilterSupport.Apply`).
- **Quickfilters per tab.** Every tab of an issue or asset overview and of an insight keeps the quickfilters users define in its bar: they are stored under the view key narrowed to the tab, `{view key}.{tab id}` (`CustomQuickfilterSupport.TabViewKey`; view keys `issues`, `assets`, `insight`), with the workspace key or insight id as context. Table, list and tiles of one tab share its bar and so its filters; the Scrum tab uses the issue key like the other issue tabs. The tab travels as `v`: the tab endpoints pass the tab id as the binding `tab`, and `TabQuickbarScope` adds it with WebExpress's `TypeBindMode.Query` to every `wx-service` of the pane and to the add chip and edit prototype of the bar - the addresses are extended, not replaced, so what the page wrote into them (the class of an asset page) stays. The dialogs `Quickfilters/Add|Edit` pass `v` on to the endpoint (`QuickfilterService`, which also routes `view=insight`). Data endpoints apply the filters of the tab they are asked for (`ObjectKindQuickfilter`, `ObjectKindBoardFilter`, `RestApiObjectKindTable`, `ScrumProjection`); a request without `v` keeps the view key. A private filter is read, changed and removed by its author only; a shared one is offered to everybody and changed or removed also by whoever may arrange the tabs (`ObjectViewTabs.MayArrange`, for insights `InsightScope.MayArrange`); defining one needs a signed-in caller. Memory-backed views (boards, backlog) skip an item the expression cannot be asked of (a text operator on a null field). `WebSeed/QuickfilterTabSeed` copied the filters stored once per overview or insight into each of its tabs on the first start (Scrum and reports tabs excepted) and removed the originals; a filter whose overview has no tab is kept.
- **Export of the object tables.** The footer of the issue and asset overviews and of an insight's objects tab (`InsightTabObjectsPaginationFragment`) carries, beside the pager, the dropdown *Export* (WebExpress's `ControlDropdown`) with the entries *CSV* and *Excel* (`WebControl/ObjectTableExportControl`, in `IssueTabViewPaginationFragment` / `AssetTabViewPaginationFragment`). `kleenestar.core.table.export.js` catches the click on the host (the framework draws the entries) and completes the entry's address from the query of the view shown in the same pane - the list's when the list view is active, else the table's (search, `wql`, chips, `h`, order) - and asks the table's own endpoint (whose address carries the tab's `v`) with `export=csv` or `export=xlsx`, so a list exports with the columns of the table layout; table and list are found by their controller class, since the framework takes the marker classes `wx-webapp-table`/`wx-webapp-list` off adopted elements; `RestApiObjectKindTable` then runs the same query without paging and answers every record (structure, context and link rows left out, at most `TableExport.MaxRows`) with the columns the caller has shown, in their order - an export never holds more than the screen. Values come from `ObjectTableColumn.Export` (`ReadExport` falls back to the cell content): names instead of identity ids, prose as plain text, references and workflow states by name, numbers, dates and booleans typed, passwords and avatars never. `WebReport/TableExport` writes them: CSV through `CsvDocument` (invariant values, separator the list separator of the request culture unless `delimiter` names one), the workbook through WebExpress's `WebXlsx` (header bold, frozen and filtered, columns fitted). The insight's table names the file after the insight; its tab (`v`) chooses the columns, so each tab exports its own layout.
- **Header menu *Search*** (`SearchDropdownFragment`, signed-in callers, after *Insights*): the caller's saved searches, *Shared with me*, and *Recent searches* - the WQL history of the object search (`IWqlHistoryManager`, subject `Object`), opening `/search?wql=…` - each entry naming its group (`group`), which the menu shows as a heading, served by `/api/1/savedsearches/dropdown`; below, fixed under the scrolling list, *Search all workspaces*. The caller's own searches carry a favorite mark like the quickbar's arrange menus (`favorite`; shared and recent ones none): the favorites are listed first under *Favorites*, and the favorite mark toggles in the menu itself (`POST /api/1/savedsearches/favorite` `{ id, favorite }`, the owner only). The workspace and dashboard menus are labelled *Workspaces* / *Dashboards* and carry a glyph like the per-kind menus.
- After a create, the add dialog follows the answer (`WebRestApi/RestApiCreatedResult`, top-level `uri`; `SuccessAction = TypeRestFormSuccess.FollowUri`) to the new saved search; after an edit or delete dialog `kleenestar.core.search.saved.js` reloads the page, since sidebar and headline are rendered once.
- WQL's text operators compile to `string.Contains(value, StringComparison.OrdinalIgnoreCase)`, which EF Core does not translate - every `~` query against a database-backed table used to fail with `400`. `KleeneStar.Model/Interceptors/StringComparisonQueryInterceptor` (registered in `KleeneStarDbContext.OnConfiguring`) rewrites such calls into `a.ToLower().Contains(b.ToLower())` before compilation.

### Saved Search — New / Edit (Modal)

Creating or editing a saved search is done in a focused modal opened from the search field's buttons, from the sidebar (`+ New saved search`) or by double-clicking an existing entry. The form captures the name, the query in the **WQL prompt** of the search page (highlighting, completion and syntax check against the object model; a named `ControlDataWqlPrompt`, built for both dialogs by `SavedSearchFormItems`), a description in the **prose editor** (`TypeEditTextFormat.Wysiwyg`) — in the add dialog on the tab *General*, beside the recipients in the two fields *View* and *Edit* of the tab *Sharing* (`SavedSearchFormItems.BuildTabs`; the selection of accounts and groups is the hierarchy paths' `/api/1/hierarchypaths/principals`). The edit dialog has no tabs and no share fields: it submits name, query and description only, so saving keeps the lists. The dialogs carry no favorite switch: the mark is set by the star of the search menu in the header (`SearchDropdownControl`, `/api/1/savedsearches/favorite`). Only the owner's save changes the share lists; another editor's keeps them. In edit mode the fields are pre-filled with the saved search's current values — the query replaced by the expression on screen when the dialog was opened from the search page running it. The endpoint refuses a query that does not compile against `Object` (`WqlFilter.TryValidate`). It answers an unwritten description as `""`: the prose editor throws on `null`, and the form fills its fields in the order of the answer, so a `null` description stopped the query after it from ever being filled.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔SavedSearchAddEditModal═════════════════════════════════════════════════╗─────┘║
║┌Saved║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│  + N║│ New saved search / Edit saved search                                 │║rch] │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Searc║│                                                                      │║─────┐║
║│  + N║│          Name*: [ My open incidents                                ] │║     │║
║│     ║│         Query*: [ Summary ~ "incident"                             ] │║──── │║
║│  SAV║│   Description: [ All open incidents across every workspace.        ] │║     │║
║│  ★ ║│                                                                      │║     │║
║│  ★ ║│                                                                      │║     │║
║│  Log║│                                                                      │║     │║
║│  Ser║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║xt › │║
║│  + N║                                                       [Save] [Cancel]  ║     │║
║└─────╚════════════════════════════════════════════════════════════════════════╝─────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Saved Search — Share (Modal)

`/savedsearch/{id}/share` (`WWW/SavedSearch/{id}/Share`, `SavedSearchShareFormFragment`) holds the two fields *View* and *Edit* alone (`WebControl/ShareSelection`). It is opened through *Share* in the "…" menu and offered to the owner only (`RouteAuthorization`: owner of an active saved search). It loads and submits through `/api/1/savedsearches` (`mode=edit`, `PUT ?id=`) and sends the two lists alone, which `RestApiCrudFormData.BindTo` binds without touching the other fields; the endpoint stores them only for the owner (`ShareRecipients.Split`). After saving, the script reloads the page like after an edit.

### Saved Search — Delete (Modal)

Deleting a saved search is confirmed in a small modal opened from the "…" menu beside the search. The dialog names the saved search and removes it once the *Delete* button was held down; it is offered to the owner only.

## Sitemap

The search and saved-search surfaces are wired into the following routes. The saved-search create / edit / delete pages are opened as modals over the search page.

|Path                                      |Page                     |Description
|------------------------------------------|-------------------------|------------------------------------------------------------
|`/search`                                 |Global Search            |Cross-workspace object search with WQL bar, results table, and saved-search sidebar.
|`/search?wql={query}&use={savedSearchId}` |Run saved search         |The search page with a saved query applied; `use` stamps the saved search as just used.
|`/savedsearches/add`                      |New Saved Search         |Modal form for creating a saved search owned by the calling identity.
|`/savedsearch/{savedSearchId}`            |Saved Search (canonical) |Declares the `{savedSearchId}` segment; titles the page with the saved search's name.
|`/savedsearch/{savedSearchId}/edit`       |Edit Saved Search        |Modal form for editing an existing saved search.
|`/savedsearch/{savedSearchId}/share`      |Share Saved Search       |Modal form choosing whom a saved search is shared with to view and to edit (owner only).
|`/savedsearch/{savedSearchId}/delete`     |Delete Saved Search      |Modal confirming removal of a saved search.

## API Interfaces (REST Endpoints)

Search and saved searches are exposed via versioned REST endpoints rooted at `/api/1`. They follow REST conventions, use JSON, and are protected by the standard **KleeneStar** authentication and authorization stack.

|Endpoint                              |HTTP Method |Description
|--------------------------------------|------------|------------------------------------------------------------
|`/api/1/objects`                      |GET         |Cross-workspace object search. Backs the results table; accepts the WQL/substring filter and paging and returns matching objects from every workspace.
|`/api/1/objects/wql`                  |GET         |WQL prompt endpoint. Provides WQL autocomplete and a short history of recent expressions for the search bar.
|`/api/1/savedsearches`                |GET         |Lists / retrieves the saved searches the caller may see — own and shared (backs the add / edit / delete modal forms). `mode=new` answers the `wql` parameter as the query to start with; `mode=edit` needs `savedsearch_update` and answers `wql` in place of the stored query.
|`/api/1/savedsearches`                |POST        |Creates a saved search owned by the signed-in caller (`403` anonymously). Requires a `name` and a `query` that compiles; answers `{ created, id, uri }` with the run address.
|`/api/1/savedsearches?id={id}`        |PUT         |Updates a saved search (`savedsearch_update`, else `403`). Owner, state and — for anybody but the owner — the favorite mark are kept.
|`/api/1/savedsearches?id={id}`        |DELETE      |Deletes a saved search (`savedsearch_delete`, else `403`).
|`/api/1/savedsearches/dropdown`       |GET         |The header search menu: own saved searches, shared ones and recent searches, grouped under headings; nothing for an anonymous caller.
|`/api/1/savedsearch/{id}/quickfilter` |GET/POST/PUT/DELETE|The quickfilter bar of a saved search (readers only; change/remove: author or who may change the saved search).
|`/api/1/objects/table?use={id}`       |GET/PUT     |The results of the page with the columns (and their storage) and quickfilters of that saved search.
|`/api/1/savedsearches/table`          |GET         |REST table over the saved searches the caller may see; the row options follow what the caller may do (edit: owner or edit list; delete: owner); supports a `q` substring search by name and a `qf_favorites` quickfilter.

Standard error responses include `400 Bad Request` for validation errors (e.g. a missing name or query), `401 Unauthorized` for missing authentication, `403 Forbidden` for insufficient permissions, and `404 Not Found` for an unknown saved search. A successful creation (POST) is acknowledged with `201 Created`; a successful deletion (DELETE) results in `204 No Content`.

## Search / Saved Search Events

The `SavedSearchManager` announces changes as ordinary .NET events of its interface `ISavedSearchManager` (`EventHandler<SavedSearch>`). They are raised in the process that made the change, after it was stored; other processes and external systems do not receive them:

|Event Name             |Description
|-----------------------|----------------------------------------------------------------
|`SavedSearchAdded`     |Triggered when a new saved search has been persisted.
|`SavedSearchUpdated`   |Signals an edit, a recorded run (`LastUsed`), or a favorite-flag change.
|`SavedSearchRemoved`   |Indicates the removal of a saved search.

Each event payload carries the affected `SavedSearch` entity, allowing subscribers to invalidate caches or refresh the navigation and sidebar surfaces without re-querying.

## Permission Model

Search has no permission table of its own. Two existing layers govern what a search can reach and who owns a saved search:

- **Result visibility.** The cross-workspace results are produced by the object search endpoint and are subject to the existing object / workspace read permissions. A user only ever sees objects in workspaces they may read (`workspace_read` / `workspace_read_content` / `object_read`); the global scope of the search does not widen those grants.
- **Saved-search ownership and sharing.** Every saved search carries an `OwnerId`; the owner may do everything with it. Anybody else needs a **place on its share lists** — and **a saved search nobody shared is private**, not open: `ISavedSearchManager.IsGranted` answers the owner with yes, a recipient of the view or edit list with yes for `SavedSearchReadPermission`, one of the edit list also for `SavedSearchUpdatePermission`, and everybody else with no; `SavedSearchDeletePermission` is the owner's alone. No policy carries these permissions and no grant is read. `ISavedSearchManager.GetSharedIds` answers the lists (`SavedSearches/Index`, `Table`, the sidebar's *Shared with me*). A deleted saved search and nobody (`Guid.Empty`) are refused. `WebRestApi/SavedSearchAuthorization` asks the same question for the endpoints (`403`), `RouteAuthorization` for the dialogs (area `savedsearch(es)`: signed in, plus the permission the dialog needs), and the search page runs a saved search only for a caller who may read it. Lists read "own or shared"; a request naming a saved search the caller may not see resolves to nothing (`404`). The favorite mark and the recently-used stamp stay the owner's.

|Permission                    |Description
|------------------------------|-----------------------------------------------------------------------------------
|`object_read`                 |Required for an object to appear in the search results. Search never bypasses per-object/workspace read grants.
|`savedsearch_read`            |See and run a saved search somebody else owns (view or edit list).
|`savedsearch_update`          |Change its name, query, description and columns (edit list).
|`savedsearch_delete`          |Delete it (owner only).

Creating a saved search needs a signed-in caller, who becomes its owner; the owner holds all three; they are permission tokens the share lists answer, carried by no policy.

## Conclusion

This document describes search in **KleeneStar** as a single cross-workspace surface built on WQL, plus a thin per-identity saved-search layer on top. The reference implementation comprises the global search page (`/search`) composed from page-scoped fragments, the unscoped object table and WQL prompt endpoints that feed it, the `SavedSearch` entity and `SavedSearchManager` component, the saved-search REST endpoints and modal pages, and a seeded set of example saved searches. The model is intentionally narrow — global read-scoped results, private-until-shared saved searches, a two-state lifecycle — so future additions (faceted filters, search analytics) can be layered on without revisiting the storage schema.
