![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Form Management Concept

Form management in **KleeneStar** enables the modeling of the input and display masks of a class. A form defines the layout, its tabs and groups, and the fields that stand in them. The goal is to ensure consistent creation, display, and editing of objects.

Forms are stored on the server and belong to one class. They have a close relationship with classes, fields, and workflows, for example as the form of a transition. A form carries a version number that each publication raises; it tells two editors that they worked on different states. Earlier versions are not kept. Forms contributed by plugins, visibility rules within a form and validations of their own are planned, not implemented.

Authorization for forms follows the permission model of the associated class: whoever administers the class administers its forms.

Forms are used in different variants depending on the usage context. In the object context, they serve to capture, display, and edit individual objects of a class (Create, Edit, View). In the transition context, they are used as screens within workflow transitions. There are also compact partial views that can be embedded as subforms in pages, widgets, or compositions (e.g., for composite objects or subclasses).

## Lifecycle and States

Forms are active or archived. An active form is in productive use and can be changed at any time. Archiving marks a form as no longer in use; it can be made active again. A deleted form is removed immediately and permanently, there is no retention period. Every change is recorded in the audit log.

When fields are removed from a form, previously assigned values on affected objects remain intact. These fields still exist technically but may no longer be editable through the UI because they are not part of the active UI configuration. This ensures that existing data is not lost even if it is no longer directly accessible.

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                          KleeneStar Form State Diagram                               ║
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

The **KleeneStar** data model forms the structural foundation for form management and its embedding into the application’s overall architecture. Forms are always locally bound to a class and define the visual and functional capture logic for objects of that class. They reference the associated fields and can optionally be assigned to specific workflow transitions to provide transition forms for particular process steps.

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

The class diagram of this chapter shows the design. The managers have the interfaces it names; the data types it draws as interfaces are plain entity classes of `KleeneStar.Model` in the code (`IClass` = `Class`, `IField` = `Field`, `IForm` = `Form`, `IFormGroup` = `FormGroup`, `IFormTab` = `FormTab`).

Form management in **KleeneStar** is designed as a modular and decoupled component of the overall architecture. At its center is the `FormManager`, responsible for the full lifecycle, consistency, and access to forms within a class. It manages all form definitions on the server and provides a controlled interface for creating, editing, and deleting them. Tight integration with the `ClassManager` ensures forms always operate within the structural context of their associated class.

The `FormManager` stores the forms in the database, in one transaction per change. Nothing is loaded ahead at start: a form is read when it is asked for, and reads are shared for the rest of a request (`RequestReadCache`).

For a reactive and loosely coupled architecture, the `FormManager` exposes an event system through which other components can react to form-related changes without being directly dependent on the manager. This promotes modularity and facilitates extensibility.

Access to forms is governed by the grants on the class and its workspace.

Every change of a form is recorded in the audit log ([audit](kleenestar.audit.md)) with time, account and the changed values. Reads and permission checks are not recorded.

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
║    ┌----------------┤ IFormManager                          │                        ║
║    ¦                ├───────────────────────────────────────┤                        ║
║    ¦                │ FormAdded:Event                       │                        ║
║    ¦                │ FormUpdated:Event                     │                        ║
║    ¦                │ FormRemoved:Event                     │                        ║
║    ¦                ├───────────────────────────────────────┤                        ║
║    ¦                │ Forms:IEnumerable<IForm>              ├───────┐                ║
║    ¦                ├───────────────────────────────────────┤ 1     │                ║
║    ¦                │ AddField(IClass,IField):              │       │                ║
║    ¦                │   IFormManager                        │       │                ║
║    ¦                │ GetForms(IClass,predicate):           │       │                ║
║    ¦                │   IEnumerable<IForm>                  │       │                ║
║    ¦                │ CopyForm(IClass,IForm):               │       │                ║
║    ¦                │   IFormManager                        │       │                ║
║    ¦                │ RemoveForm(IClass,IForm):             │       │                ║
║    ¦                │   IFormManager                        │       │                ║
║    ¦                └───────────────────────────────────────┘       │                ║
║    ¦                                                                │                ║
║    ¦                            ┌───────────────┐                   │                ║
║    ¦                            │ <<Interface>> │                   │                ║
║    ¦                            │ IModel        │                   │                ║
║    ¦                            ├───────────────┤                   │                ║
║    ¦                            └──────Δ────────┘                   │                ║
║    ¦                                   ¦                            │                ║
║    ¦                                   ¦                            │                ║
║    ¦                     ┌─────────────┴──────────────┐ *           │                ║
║    ¦                     │ <<Interface>>              ◄─────────────┘                ║
║    ¦                     │ IForm                      │             ┌───────────┐    ║
║    ¦                     ├────────────────────────────┤             │ <<Enum>>  │    ║
║    ¦                     │ Id:Guid                    │             │ FormState │    ║
║    ¦                     │ Name:String                │             ├───────────┤    ║
║    ¦                     │ Description:String         │             │ Active    │    ║
║    ¦                     │ HelpText:String            │             │ Archived  │    ║
║    ¦                     │ State:FormState            │             └───────────┘    ║
║    ¦                     │ Class:IClass               │                              ║
║    ¦                     │ Created:DateTime           │                              ║
║    ¦                   1 │ Updated:DateTime           │                              ║
║    ¦          ┌──────────┤ Tabs:IEnumerable<IFormTab> │                              ║
║    ¦          │          └───────────────────────Δ────┘                              ║
║    ¦          │                                  ¦                                   ║
║    ¦          │ *                                ¦                                   ║
║    ¦  ┌───────▼──────────┐     ┌───────────────┐ ¦                                   ║
║    ¦  │ <<Interface>>    │     │ <<Interface>> │ ¦                                   ║
║    ¦  │ IFormTab         │     │ IField        │ ¦                                   ║
║    ¦  ├──────────────────┤     ├───────────────┤ ¦                                   ║
║    ¦  │ Id:Guid          │     └──────Δ────────┘ ¦                                   ║
║    ¦  │ Name:String      │ 1          ¦          ¦                                   ║
║    ¦  │ Group:IFormGroup ├─────┐      ¦          ¦                                   ║
║    ¦  └──────────────────┘     │      ¦          ¦                                   ║
║    ¦                           │      ¦          ¦                                   ║
║    ¦                           │      ¦          ¦                                   ║
║    ¦                           │ *    ¦          ¦                                   ║
║    ¦                ┌──────────▼──────┴─────┐    ¦                                   ║
║    ¦                │ <<Interface>>         │    ¦                                   ║
║    ¦                │ IFormGroup            │    ¦                                   ║
║    ¦                ├───────────────────────┤    ¦                                   ║
║    ¦                │ Id:Guid               │    ¦                                   ║
║    ¦                │ Fields:               │    ¦                                   ║
║    ¦                │   IEnumerable<IField> │    ¦                                   ║
║    ¦                └───────────────────────┘    ¦                                   ║
║    ¦                                             ¦                                   ║
║    ¦ create                  ┌───────────────────┴────────┐                          ║
║    └-------------------------► Form                       │                          ║
║                              ├────────────────────────────┤                          ║
║                              │ Id:Guid                    │                          ║
║                              │ Name:String                │                          ║
║                              │ Description:String         │                          ║
║                              │ HelpText:String            │                          ║
║                              │ State:FormState            │                          ║
║                              │ Class:IClass               │                          ║
║                              │ Created:DateTime           │                          ║
║                              │ Updated:DateTime           │                          ║
║                              │ Tabs:IEnumerable<IFormTab> │                          ║
║                              └────────────────────────────┘                          ║
║                                                                                      ║
║                Special groups (implementations of IFormGroup):                       ║
║           ┌──────────────────────────────────────────────────────────────┐           ║
║           │ FormGroupVertical         - vertical stacking                │           ║
║           │ FormGroupHorizontal       - horizontal stacking              │           ║
║           │ FormGroupMix              - vertical item, help below        │           ║
║           │ FormGroupColumnVertical   - two columns, each vertical       │           ║
║           │ FormGroupColumnHorizontal - two columns, each row horizontal │           ║
║           │ FormGroupColumnMix        - two columns, help below          │           ║
║           └──────────────────────────────────────────────────────────────┘           ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

The architecture model extends **KleeneStar** form management with a hierarchical structure that enables flexible, modular, and visually differentiated form design. At its core is the entity `Form` of `KleeneStar.Model`, a standalone unit. Each form consists of a set of tabs (`FormTab`), each containing one group (`FormGroup`). These groups form the structural basis for arranging form elements and can contain both concrete fields as leaves and further groups as inner nodes. This creates a nested tree that can represent complex layouts and logical groupings within a form.

The group elements themselves are polymorphic and realized through specialized implementations of `FormGroup`. These include `FormGroupVertical`, `FormGroupHorizontal`, `FormGroupMix`, `FormGroupColumnVertical`, `FormGroupColumnHorizontal`, and `FormGroupColumnMix`. Each variant defines a specific layout behavior: `FormGroupVertical` enables vertical stacking of fields with labels and help texts. `FormGroupHorizontal` provides a horizontal arrangement. The mix variants combine these approaches, for example via vertical fields with help text below or column-based layouts with flexible alignment. This variety allows precise control over the visual presentation and supports both simple and complex UIs.

The `IFormManager` acts as the central control unit for form management. It provides methods for creating, copying, querying, and removing forms and ensures that all changes are communicated system-wide via events such as `FormAdded`, `FormUpdated`, and `FormRemoved`. This enables other components to react to form changes without being directly coupled to the manager, supporting loose coupling and architectural extensibility.

All forms also have a state (`FormState`): active or archived.

## UI Concepts and Pages

The UI for form management in **KleeneStar** is designed to translate complex structures and rules into an intuitive and comprehensible interaction model. The goal is efficient, safe, and user-friendly work with forms within a class.

The design is based on the established UI patterns of the **KleeneStar** web application. Users benefit from a consistent experience that includes clear navigation paths, familiar controls, and recurring interaction principles. This consistency helps reduce onboarding time and supports the efficient execution of typical tasks within the form context. The provided mockups serve as visual references for the final UI design. They demonstrate how forms are managed within the class context, including navigation, form selection, and the display of relevant metadata and states.

Using concrete use cases, the UI demonstrates how forms are created, edited, or removed. The interface supports these workflows with targeted action areas, context-dependent controls, and clear feedback.

### Class Management (Page)

The class management page forms the central administration UI for all class types within a workspace and is closely linked to **KleeneStar**’s form management. In addition to structured maintenance of classes, it serves as the entry point for assigning and managing form-based UIs.

The tabular overview shows key attributes per class such as name, description, and status. The options menu provides various administration functions, including Manage Forms for creating, structuring, or archiving forms. This enables targeted design of input and display UIs for class objects and ensures forms always fit the semantic and process context of the respective class.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Classes                                                           │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Classes───────────────┐ ┌Classes Content────────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│  - All               │░│ My Classes                         [Search] [+ Add Class] │║
║│  - Issues            │░│                                                           │║
║│  - Sub-Issues        │░│ Class Name       | Description                 | Status   │║
║│  - Hidden            │░│------------------|-----------------------------|----------│║
║│  - Archived          │░│ Incident         | Report of a disruption      | ...  […] │║
║│                      │░│ Problem          | Analysis of recurring errors| ...   ¦  │║
║│                      │░│ ChangeRequest    | Request for chang┌──────────────────┴┐ │║
║│                      │░│ ServiceRequest   | Standard service │ Edit              │ │║
║│                      │░│ KnowledgeArticle | Documented knowle│ Copy              │ │║
║│                      │<│ Approval         | Approval step    │ Manage Fields     │ │║
║│                      │<│ Request          | Inquiry or sub-pr│ Manage Statuses   │ │║
║│                      │<│ Task             | Executable activi│ Manage Workflows  │ │║
║│                      │░│ SLA              | Service Level Agr│ Manage Priorities │ │║
║│                      │░│ Comment          | Free-text note   │ Manage Forms      │ │║
║│                      │░│ UserFeedback     | User feedback    │ Permissions       │ │║
║│                      │░│ Escalation       | Escalation to hig│ <section>         │ │║
║│                      │░│                                     ├───────────────────┤ │║
║│                      │░│                                   ‹ │ Delete            │ │║
║├──────────────────────┤░│                                     └───────────────────┘ │║
║│ [Setting]         << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Form Management (Page)

The form management page is the central administration view for all forms of a selected class. It provides a comprehensive overview of existing form definitions and offers functions for creation, editing, organization, and control at the form level.

The main area contains a tabular list of all forms assigned to a class. Each row shows key properties such as name, description, and lifecycle state (e.g., active, archived). Search and filtering are integrated for large form inventories. The page supports actions such as Edit, Copy, Restructure, Archive, and Delete. New forms can be created via the "Add Form" button.

Access to the form management page is via Manage Forms in class administration or directly from the class detail view. Changes to forms have an immediate impact on the UI and interaction logic of associated objects.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Incident / Forms                                                  │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Forms─────────────────┐ ┌Form Content───────────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│  - All               │░│ My Forms                            [Search] [+ Add Form] │║
║│  - Active            │░│                                                           │║
║│  - Archived          │░│ Form Name      | Description            | Status          │║
║│                      │░│----------------|------------------------|-----------------│║
║│                      │░│ IncidentForm   | Incident entry form    | Active      […] │║
║│                      │░│ ApprovalForm   | Approval workflow form | Active       ¦  │║
║│                      │░│ FeedbackForm   | User feedback form     | Ar┌──────────┴┐ │║
║│                      │░│ SLAForm        | SLA configuration form | Ac│ Edit      │ │║
║│                      │░│ ChangeForm     | Change request form    | Ac│ Copy      │ │║
║│                      │<│ TaskForm       | Task execution form    | Ac│ <section> │ │║
║│                      │<│ EscalationForm | Escalation input form  | Ac├───────────┤ │║
║│                      │<│ CommentForm    | Comment entry form     | Ac│ Delete    │ │║
║│                      │░│                                             └───────────┘ │║
║│                      │░│                                                           │║
║│                      │░│                                   ‹ Prev  1  2  3  Next › │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
║├──────────────────────┤░│                                                           │║
║│                   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Form Management - Designer (Page)

The Form Designer is the central tool for designing and maintaining forms within a class in **KleeneStar**. It provides a structured tree view in which all form elements are displayed hierarchically per tab. Each form is divided into tabs that serve as logical sections. Within a tab, fields and grouping elements are arranged in a tree structure. Leaves in the tree are concrete fields. Inner nodes are special layout groups such as vertical or horizontal arrangements and column-based combinations.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Incident / IncidentForm                                           │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Forms─────────────────┐ ┌Form Designer──────────────────────────────────────────────┐║
║│IncidentForm          │░│ ┌───────────┬─────────┬─────┬─────────┬─────────────────┐ │║
║│                      │░│ │ ⠿ Tab 1 x │ ⠿ Tab 2 │ ... | ⠿ Tab n |      [+ AddTab] │ │║
║│                      │░│ │           └─────────┴─────┴─────────┴─────────────────┤ │║
║│                      │░│ │                                              [Search] │ │║
║│                      │░│ │                                                       │ │║
║│                      │░│ │ Field Name      | Type                                │ │║
║│                      │░│ │-----------------|-------------------------------------│ │║
║│                      │░│ │ ⠿ Title         | String                              │ │║
║│                      │░│ │ ⠿ Status        | Enum                                │ │║
║│                      │░│ │ ⠿ Priority      | Enum                                │ │║
║│                      │<│ │ ⠿ Assignee      | Link                                │ │║
║│                      │<│ │ ⠿ Tags          | Tags                                │ │║
║│                      │<│ │ ⠿ Description   | Text                                │ │║
║│                      │░│ │ ▼ ⠿ Horizontal  | FormGroupHorizonl                   │ │║
║│                      │░│ │   ⠿ ReportedAt  | DateTime                            │ │║
║│                      │░│ │   ⠿ Affected CI | Link                                │ │║
║│                      │░│ │                                                       │ │║
║│                      │░│ │                                                       │ │║
║│                      │░│ │ Field Name*: [                        ▼] [+ AddField] │ │║
║│                      │░│ │                                                       │ │║
║├──────────────────────┤░│ └───────────────────────────────────────────────────────┘ │║
║│                   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Draft and publish

The designer uses the draft mode WebExpress's form editor brings (`ControlDataFormEditor.DraftServiceFactory`,
`RestApiFormEditorDraft`). For the administrators of the form's class every change goes to the form's
draft (`FormDraft`, one per form, shared by everyone editing it), which the masks in use never see; the
footer shows **Publish** and **Discard draft**. Anyone else is offered no draft (`Draft` resolves to
false) and their saves are refused.

- `/api/1/forms/formeditordraft?id={formId}` (`FormEditorDraft`): GET answers `{ draft, updated, revision }`,
  PUT stores the structure, DELETE discards it. A save carries the `draftRevision` it was edited on top of;
  a stale one is answered `409` (checked again inside the store through the row's concurrency token). A
  draft is held to the rules of its publication: field labels are locked, every field node has to name a
  field of the class once (refusals as `RestApiRefusal`).
- `/api/1/forms/formeditor` (`FormEditor`): GET answers the draft where one exists and the caller may draft
  (field types and stale field labels refreshed from the class); PUT **is** the publication. It is checked
  against the published version (`RetrieveVersion`), applies the structure and deletes the draft in the
  same transaction (`IFormManager.SaveFormStructure(..., discardDraft: true)`). The client never deletes a
  draft as part of publishing.

### Form Management - New/Edit (Modal)

The "Add Form" and "Edit Form" modals in the **KleeneStar** web application provide the central interface for creating and maintaining forms within a selected class. They offer a structured and user-friendly UI focused on managing form-specific properties.

When creating a new form, basic metadata is defined first, including the form name and a description. Placeholders and help texts can be added to support consistent, context-sensitive interaction. The form’s content structure (i.e., the arrangement of fields and layout groups) is maintained separately via the `FormManager`.

When editing an existing form, all properties are prefilled and can be adjusted. Changes are saved via the "Save" button, "Cancel" discards modifications.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔FormAddEditModal════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Form / Edit Form                                                 │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Forms║│                                                                      │║─────┐║
║│     ║│            Name*: [ IncidentForm                                   ] │║     │║
║│  - A║│      Description: [ Form for reporting incidents                   ] │║orm] │║
║│  - A║│                                                                      │║     │║
║│  - A║│           Active: [✓]                                                │║     │║
║│     ║│                                                                      │║-----│║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║├─────║                                                                        ║     │║
║│     ║                                                       [Save] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Form Management - Copy (Modal)

Copying allows quick reuse of proven form definitions within the same class. It is provided as a dedicated modal and can be opened from the class detail view (Manage Forms) or directly from the class’s form overview.

Copying creates a new form with key properties inherited from the original, including tab structure and field arrangement. System-critical aspects such as the unique form key or permission-related settings are newly generated. In the modal, only the new form’s name is adjusted. All other properties are copied and can be edited later in the `FormManager` if needed.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔FormCopyModal═══════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Copy Form                                                            │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Forms║│ The form 'IncidentForm' from class 'Incident' will be copied.        │║─────┐║
║│     ║│ Please adjust the details for the new form.                          │║     │║
║│  - A║│                                                                      │║orm] │║
║│  - A║│        New Name*: [ IncidentForm (Copy)                            ] │║     │║
║│  - A║│                                                                      │║     │║
║│     ║│                                                                      │║-----│║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║├─────║                                                                        ║     │║
║│     ║                                                      [Copy] [Cancel]   ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Form Management - Delete (Modal)

Deleting a form is a critical operation handled via a dedicated modal to avoid accidental removals. The dialog names the affected form. As an additional safeguard the dialog shows a text - the id of the form; its name, as the mockup shows it, is planned - that must be typed before the *Delete* button is enabled. *Cancel* leaves the dialog without changes. The fields of the class and the values of its objects stay.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔FormDeleteModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Delete Form                                                          │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Forms║│ Are you sure you want to delete the form 'IncidentForm' in           │║─────┐║
║│     ║│ class 'Incident'?                                                    │║     │║
║│  - A║│ This action cannot be undone.                                        │║orm] │║
║│  - A║│                                                                      │║     │║
║│  - A║│ To confirm, please type the form name 'IncidentForm' in the          │║     │║
║│     ║│ box below:                                                           │║-----│║
║│     ║│ [                                                                  ] │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║├─────║                                                                        ║     │║
║│     ║                                                     [Delete] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

## Sitemap Form Management

This sitemap provides the technical and functional foundation for managing forms within a class in the context of a workspace. It defines clearly structured routes that map the entire lifecycle of a form—from creation and editing to archiving or final deletion.

Each route is designed to precisely support a specific phase in the form lifecycle. Separation of paths ensures clear responsibilities, consistent UX, and traceable implementation.

|Path                   |Page/View|Description
|-----------------------|---------|---------------------------------------------
|`/forms/{classId}`     |Overview |All forms of a class with search and filters.
|`/forms/{classId}/add` |Create   |Dialog that creates a form in the class.
|`/form/{formId}`       |Detail   |Detail page of a form.
|`/form/{formId}/edit`  |Edit     |Dialog that changes a form.
|`/form/{formId}/copy`  |Copy     |Dialog that copies a form.
|`/form/{formId}/delete`|Delete   |Dialog that confirms the removal.

## API Interfaces (REST) - Form Management

The interfaces are REST-oriented, use JSON, enforce server-side validation, and apply changes immediately after successful checks. Status codes indicate results.

|Endpoint                              |HTTP Method     |Description
|--------------------------------------|----------------|--------------------------------------------------------------
|`/api/1/forms`                        |GET             |Lists, filters (`q`, `wql`) and pages.
|`/api/1/forms?id={id}`                |GET             |Returns a form.
|`/api/1/forms`                        |POST            |Creates a form.
|`/api/1/forms?id={id}`                |PUT, PATCH      |Changes a form; a field the payload leaves out stays as it is.
|`/api/1/forms?id={id}`                |DELETE          |Removes a form.
|`/api/1/forms/state`                  |GET             |Selection list of the states.
|`/api/1/forms/uniquename`             |GET             |Whether a name is still free in the class.
|`/api/1/forms/wql`                    |GET             |Suggestions for a WQL expression.
|`/api/1/forms/{classId}/table`        |GET             |Rows of the overview of a class.
|`/api/1/forms/{classId}/quickfilter`  |GET             |Quickfilters of that overview.
|`/api/1/forms/formeditor?id={id}`     |GET, PUT        |The structure of a form for the editor; the PUT publishes it.
|`/api/1/forms/formeditordraft?id={id}`|GET, PUT, DELETE|The shared draft of a form.

The endpoints answer `200 OK` for a read or a change, `201 Created` for a new entry, `400 Bad Request` with the messages of the validation, `401 Unauthorized` without an account, `403 Forbidden` without the permission and `404 Not Found` for an unknown id.

## Form Events

The `FormManager` announces changes as ordinary .NET events of its interface `IFormManager` (`EventHandler<Form>`): they are raised in the process that made the change, after it was stored, and carry the entity itself. The core connects its audit log and its notifications to them, plugins subscribe the same way. They reach neither another process nor an external system; for those there are the webhooks of `KleeneStar.Integration`.

|Event Name   |Description
|-------------|--------------------------------------------------------------------------------------
|`FormAdded`  |A form was created, also by copying one.
|`FormUpdated`|A form was changed, a publication of its structure and a change of its state included.
|`FormRemoved`|A form was deleted.

Planned, not implemented: events of their own for archiving, restoring and copying a form and for its use as the form of a transition.

## Permission Model - Form Management

The permission model for form management in **KleeneStar** is context-sensitive and enables fine-grained access control at the class level. Rights are not assigned directly at the form level but via class profiles that link global groups with specific policies within a class. This yields a flexible and consistent rights concept aligned with organizational and business requirements.

A user receives the permissions defined by a given policy for all forms of a class if they are a member of a global group associated with that policy in the class profile. These permissions apply uniformly to all forms within the class, whether the forms are active, archived, or newly created.

Administrators with the `form_admin_policy` may manage class profiles and thus control the assignment of policies to groups, defining which actions are allowed in form management for a class.

Every permission below is declared and can be granted through its policies. What the pages and endpoints ask today is coarser: reading forms comes with reading the content of the class, and every change of forms asks for `class_update` on the class, which `workspace_update` on its workspace implies. Asking the finer permissions one by one is planned.

|Permission               |Description
|-------------------------|------------------------------------------------------
|`form_create`            |Create forms (immediately active after validation).
|`form_read`              |Read metadata, structure (layout/tree), and assignments.
|`form_update`            |Edit forms (layout, rules, bindings, metadata).
|`form_delete`            |Permanently delete forms.
|`form_archive`           |Archive active forms.
|`form_restore`           |Restore archived forms (as new active versions).
|`form_copy`              |Copy forms (new active version).
|`form_assign_transition` |Maintain assignment of a form as a transition screen.
|`form_import`            |Import external form definitions.
|`form_export`            |Export forms (including structure).

These permissions are bundled into logical policies representing common use cases and responsibilities. Policies can be assigned to global groups in the class profile.

|Policy                  |Description                         |Included permissions
|------------------------|------------------------------------|------------------------------------------------------------------------
|`form_admin_policy`     |Full access to form management      |includes all `form_*` permissions
|`form_publisher_policy` |Lifecycle control without deletion  |`form_read`, `form_archive`, `form_restore`, `form_export`
|`form_edit_policy`      |Model maintenance                   |`form_read`, `form_update`, `form_copy`
|`form_view_policy`      |Read-only access                    |`form_read`
|`form_importer_policy`  |Import                              |`form_import`
|`form_exporter_policy`  |Export                              |`form_export`

There is no import or export of single forms; `form_import` and `form_export` are declared for it. Forms travel with the export of a workspace ([transfer](kleenestar.transfer.md)).

## Conclusion

Server-side form management in **KleeneStar** provides a structured and powerful foundation for creating and managing forms in the class context. The tree-like organization of content and the direct binding to class attributes yield a flexible model. The central `FormManager` handles storage and announces changes. Planned beyond that are visibility rules within a form, the import and export of single forms, and the evaluation of the finer form permissions.


## Inherited Standard Forms

The form overview resolves Standard, Create, Edit and View as logical slots across the inheritance chain. Each slot appears once, represented by the closest class definition. Custom forms remain separate entries. Slot resolution happens before search, quick filters and pagination, so filtering cannot reveal a second inherited copy. The sidebar counts the same effective entries.

The effective standard layout combines active base definitions from the oldest ancestor to the selected class, preserving tab and group order within each contribution. A tab named like a tab of a base class (trimmed, case ignored) extends that tab: its elements follow the inherited ones at the inherited tab's position instead of opening a second tab of the same name; tabs with new names follow the inherited tabs. Tabs of one form never merge with each other. `FormInheritance.GetStructure(formId, out inherited)` reports, per effective tab, how many leading elements base classes contribute; such a tab cannot be removed in the editor. When the editor saves a tab whose inherited part is unchanged, the form stores only the elements after it, under the inherited name, so later base changes keep appearing; a tab it adds nothing to is not stored. A tab whose inherited part was changed or renamed is stored whole, and its field references supersede the inherited placements. Object forms and the form editor resolve inherited field metadata from the same class chain. Definitions remain stored in their owning classes, so later base changes appear on the next load.

A field a derived class defines under the name of an inherited field (trimmed, case ignored) overrides it: `ClassFields.All` lists only the closest definition, the field administration and its sidebar count show it once, and `ClassFields.Overridden` maps the inherited field to the overriding one. Form placements of base classes that reference an overridden field stand for the overriding field (without the presentation set for the inherited one), so a merged tab shows it once; where the derived form places it too, that placement wins. Values are bound by field identifier, so values stored on the overridden field are not shown for the derived class.

The derived form editor marks inherited fields with a badge naming the defining class. Unchanged inherited tabs remain in the base definition. Adding to an inherited tab stores a local extension of the same name; changing its inherited part stores a local contribution whose field references take precedence over their inherited placements. Inherited field labels, required flags and help text are configured in the field administration of the derived class. The editor uses these effective values and ignores presentation changes submitted for inherited fields. Local field references retain their existing presentation behavior. Stable field identifiers and canonical names preserve value binding after a display label override. The existing local version check continues to reject concurrent local edits.

The field picker excludes references already used anywhere in the effective form, including inherited tabs and nested groups. Field identifiers remain stable when a label is overridden. Removing a field makes it available again in the current editor state. Layout groups can be added repeatedly. The save endpoint rejects duplicate field references across the complete submitted layout before separating inherited and local contributions.
