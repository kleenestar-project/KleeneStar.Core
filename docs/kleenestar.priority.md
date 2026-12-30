![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Priority Management Concept

Priority management in **KleeneStar** enables model-based and controlled administration of priorities, for example in terms of urgency or impact, within the context of a class. A priority describes attributes such as name, description, and weighting. The objective is a consistent and safe classification that is used for object processing, sorting, SLA control, and decision-making in workflows.

Priorities are anchored server-side, multi-tenant capable, and tightly bound to classes. They are managed via their state (active or archived). Deleted priorities are permanently removed and cannot be restored. Permissions are governed exclusively by the permission model of the associated class. There are no separate permissions at the priority level.

Each priority is assigned to one or more priority fields. Such a field can contain a subset or the entirety of all available priorities, thus enabling context-specific selection within objects.

In the object context, priorities serve to display and rate individual objects. In the SLA context, they are linked to response and resolution times. Deriving a priority by rules is the matter of the automations (`KleeneStar.Automation`); a priority carries no rules of its own.

## Lifecycle and States

Priorities are active or archived. An active priority is in productive use and can be changed at any time. Archiving marks it as no longer in use; it can be made active again. A deleted priority is removed immediately and irrevocably. Every change is recorded in the audit log.

If a priority is removed, references stored on objects or historical evaluations remain (historization). The priority continues to exist technically for historical reference but is no longer assignable if it was deleted.

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                          KleeneStar Priority State Diagram                           ║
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

The **KleeneStar** data model forms the structural foundation for priority management and firmly anchors priorities within the context of a class. Priorities define the classification logic for objects and are closely linked to fields. They are locally bound to classes and can be used within them.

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

The class diagram of this chapter shows the design. The managers have the interfaces it names; the data types it draws as interfaces are plain entity classes of `KleeneStar.Model` in the code (`IClass` = `Class`, `IPriority` = `Priority`).

Priority management in **KleeneStar** is modular and deliberately decoupled from other components. The central element is the `PriorityManager`, which controls the entire lifecycle of priorities, ensures their consistency, and regulates access within a class. It manages all priority definitions server-side and provides a controlled interface for creation, modification, archiving, and deletion. Tight integration with the `ClassManager` ensures that priorities are always used in a context-appropriate manner.

The `PriorityManager` stores the priorities in the database, in one transaction per change. Nothing is loaded ahead at start: a priority is read when it is asked for, and reads are shared for the rest of a request (`RequestReadCache`).

Other components react to the events `PriorityAdded`, `PriorityUpdated` and `PriorityRemoved` of the manager.

Every change of a priority is recorded in the audit log ([audit](kleenestar.audit.md)) with time, account and the changed values. Reads and permission checks are not recorded.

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
║                      ┌────────────────┴──────────────────┐                           ║
║                      │ <<Interface>>                     │                           ║
║   ┌------------------┤ IPriorityManager                  │                           ║
║   ¦                  ├───────────────────────────────────┤                           ║
║   ¦                  │ PriorityAdded:Event               │                           ║
║   ¦                  │ PriorityUpdated:Event             │                           ║
║   ¦                  │ PriorityRemoved:Event             │                           ║
║   ¦                  ├───────────────────────────────────┤                           ║
║   ¦                  │ Priorities:IEnumerable<IPriority> ├────────┐                  ║
║   ¦                  ├───────────────────────────────────┤ 1      │                  ║
║   ¦                  │ AddPriority(IClass,IPriority):    │        │                  ║
║   ¦                  │   IPriorityManager                │        │                  ║
║   ¦                  │ GetPriorities(IClass,predicate):  │        │                  ║
║   ¦                  │   IEnumerable<IPriority>          │        │                  ║
║   ¦                  │ CopyPriority(IClass,IPriority):   │        │                  ║
║   ¦                  │   IPriorityManager                │        │                  ║
║   ¦                  │ UpdatePriority(IPriority):        │        │                  ║
║   ¦                  │   IPriorityManager                │        │                  ║
║   ¦                  │ DeletePriority(IPriority):        │        │                  ║
║   ¦                  │   IPriorityManager                │        │                  ║
║   ¦                  └───────────────────────────────────┘        │                  ║
║   ¦                                                               │                  ║
║   ¦                           ┌───────────────┐                   │                  ║
║   ¦                           │ <<Interface>> │                   │                  ║
║   ¦                           │ IModel        │                   │                  ║
║   ¦                           ├───────────────┤                   │                  ║
║   ¦                           └───────Δ───────┘                   │                  ║
║   ¦                                   ¦                           │                  ║
║   ¦                                   ¦                           │                  ║
║   ¦                        ┌──────────┴──────────┐ *              │                  ║
║   ¦                        │ <<Interface>>       ◄────────────────┘                  ║
║   ¦                        │ IPriority           │                                   ║
║   ¦                        ├─────────────────────┤               ┌───────────────┐   ║
║   ¦                        │ Id:Guid             │               │ <<Enum>>      │   ║
║   ¦                        │ Name:String         │               │ PriorityState │   ║
║   ¦                        │ Description:String  │               ├───────────────┤   ║
║   ¦                        │ Score:int           │               │ Active        │   ║
║   ¦                        │ Category:String     │               │ Archived      │   ║
║   ¦                        │ State:PriorityState │               └───────────────┘   ║
║   ¦                        │ Class:IClass        │                                   ║
║   ¦                        │ Created:DateTime    │                                   ║
║   ¦                        │ Updated:DateTime    │                                   ║
║   ¦                        └──────────Δ──────────┘                                   ║
║   ¦                                   ¦                                              ║
║   ¦                                   ¦                                              ║
║   ¦ create                 ┌──────────┴──────────┐                                   ║
║   └------------------------► Priority            │                                   ║
║                            ├─────────────────────┤                                   ║
║                            │ Id:Guid             │                                   ║
║                            │ Name:String         │                                   ║
║                            │ Description:String  │                                   ║
║                            │ Score:int           │                                   ║
║                            │ Category:String     │                                   ║
║                            │ State:PriorityState │                                   ║
║                            │ Class:IClass        │                                   ║
║                            │ Created:DateTime    │                                   ║
║                            │ Updated:DateTime    │                                   ║
║                            └─────────────────────┘                                   ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

The model shown represents the core functions of priority management in **KleeneStar**. The starting point is the generic `IComponentManager` interface, which serves as a base for manager components. Building on this, `IPriorityManager` specifies the administration of priorities and provides methods for their lifecycle. These include adding, updating, copying, and deleting priorities, as well as the ability to query priorities of a class in a targeted manner. This is complemented by events such as `PriorityAdded`, `PriorityUpdated`, or `PriorityRemoved`, which enable reactive coupling with other system parts and can, for example, trigger SLA recalculations or escalation logic.

The actual priority is the entity `Priority` of `KleeneStar.Model`, which contains central attributes such as Id, name, and description. The state is formalized by the `PriorityState` enumeration and distinguishes between active and archived priorities. Other properties such as the reference to the associated class and timestamps for creation and update ensure context binding and traceability.

## UI Concepts and Pages

The user interface for priority management in **KleeneStar** is designed to translate complex classification logic and rules into an intuitive and comprehensible interaction model. The aim is to make working with priorities within a class efficient, safe, and user-friendly.

The design is based on the established UI patterns of the **KleeneStar** web application. Users benefit from a consistent user experience with clear navigation paths, familiar controls, and recurring interaction principles. This reduces onboarding time and enables rapid execution of typical tasks in the context of priorities. Mockups serve as a visual reference for the final UI design and illustrate how priorities are managed within the class context, from navigation and selection to the display of relevant metadata and states such as active or archived.

Using concrete use cases, the interface shows how priorities are created, adjusted, archived, or deleted. Interaction is supported by targeted action areas, context-dependent controls, and clear feedback. This ensures that users always keep an overview and that changes to priorities are comprehensible and consistent.

### Class Management (Page)

The class management page forms the central administration interface for all class types within a workspace and also serves as an entry point for priority management in **KleeneStar**. In addition to the structured maintenance of classes, it enables the targeted assignment and management of priority-related configurations in the respective class context.

The tabular overview shows central attributes per class such as name, description, and status. Various management functions are available via the options menu, including Manage Priorities. This menu item leads to the priority-related configuration interface where priorities can be created, adjusted, archived, or deleted. Priority management is closely linked to the respective class and takes into account its semantic and procedural context.

The user interface for priority management follows the established UI patterns of the **KleeneStar** web application. Users benefit from a consistent operating logic with clear navigation paths, familiar controls, and context-sensitive actions. By embedding it in class management, priorities are ensured to be defined and used in a context-related and domain-consistent manner, for example to control object behavior, process control in workflows, or the implementation of SLA requirements.

The Manage Priorities function thus complements the existing management options such as Manage Fields, Manage Status, Manage Workflows, or Manage Forms and extends a class’s configuration options with a central element for classification and escalation logic. This ensures that priorities are not managed in isolation, but always in conjunction with the other class elements.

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

### Priority Management (Page)

The priority management page is the central administration view for all priority definitions of a selected class. It provides a comprehensive overview of existing priorities and offers functions for creating, editing, organizing, and controlling at the priority level.

The main area contains a tabular list of all priorities assigned to a class. Each row displays key properties such as name and description. Search and filter functions are integrated for extensive priority inventories. The page supports actions such as edit, copy, archive, and delete. New priorities can be created via the "Add Priority" button.

Access to the priority management page is via Manage Priorities in class administration or directly from a class’s detail view. Changes to priorities have an immediate impact on the processing, evaluation, and control of objects, particularly in the context of workflows, escalation logic, and SLA rules.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Incident / Forms                                                  │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Priorities────────────┐ ┌Priority Content───────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│  - All               │░│ My Priorities                   [Search] [+ Add Priority] │║
║│  - Active            │░│                                                           │║
║│  - Archived          │░│ Priority Name | Category      | Score | Status            │║
║│                      │░│---------------|---------------|-------|-------------------│║
║│                      │░│ ⠿ Critical    | Impact        | 100   | Active        […] │║
║│                      │░│ ⠿ High        | Impact        | 80    | Active         ¦  │║
║│                      │░│ ⠿ Medium      | Impact        | 50    | Acti┌──────────┴┐ │║
║│                      │░│ ⠿ Low         | Impact        | 20    | Arch│ Edit      │ │║
║│                      │░│ ⠿ Info        | Informational | 5     | Acti│ Copy      │ │║
║│                      │<│                                             │ <section> │ │║
║│                      │<│                                   ‹ Prev  1 ├───────────┤ │║
║│                      │<│                                             │ Delete    │ │║
║│                      │░│                                             └───────────┘ │║
║│                      │░│                                                           │║
║│                      │░│                                                           │║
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

### Priority Management - New/Edit (Modal)

The "Add Priority" and "Edit Priority" modals in the **KleeneStar** web application provide the central user interface for creating and maintaining priorities within a selected class. They offer a structured and user-friendly surface focused on managing priority-specific properties.

When creating a new priority, basic metadata is defined first, including the name, a description, the numeric weighting (score), and an optional category such as urgency or impact. In addition, the state (active or archived) can be set. The priority is directly linked to the associated class, ensuring its context-related use. Rule definitions or escalation paths can be added via separate configuration areas.

When editing an existing priority, all properties are prefilled and can be adjusted. Changes are saved via the "Save" button, while "Cancel" discards all modifications. The interface provides clear feedback and supports consistent, auditable administration of priorities.

The modals for creating and editing priorities are directly accessible from the priority management page. Changes immediately influence the classification logic and object processing, particularly in relation to workflows, SLA rules, and escalation mechanisms.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔PriorityAddEditModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Priority / Edit Priority                                         │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Prior║│                                                                      │║─────┐║
║│     ║│            Name*: [ Critical                                       ] │║     │║
║│  - A║│      Description: [ Priority for particularly critical processes.  ] │║ity] │║
║│  - A║│                                                                      │║     │║
║│  - A║│           Active: [✓]                                                │║     │║
║│     ║│                                                                      │║-----│║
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
║│     ║│                                                                      │║     │║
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

### Priority Management - Copy (Modal)

Copying priorities enables the quick reuse of proven priority definitions within the same class. This function is available as a dedicated modal and can be invoked directly from a class’s priorities overview.

When copying, a new priority is created that adopts central properties of the original priority, including name and description, score, and category. System-critical features such as the unique ID or internal references are regenerated. In the modal, the primary adjustment is the name of the new priority. All other properties are adopted and can be subsequently edited via priority management if required.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔PriorityCopyModal═══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Copy Priority                                                        │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Prior║│ The priority 'Critical' from class 'Incident' will be copied.        │║─────┐║
║│     ║│ Please adjust the details for the new priority.                      │║     │║
║│  - A║│                                                                      │║ity] │║
║│  - A║│        New Name*: [ Critical (Copy)                                ] │║     │║
║│  - A║│                                                                      │║     │║
║│     ║│                                                                      │║-----│║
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
║│     ║│                                                                      │║     │║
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

### Priority Management - Delete (Modal)

Deleting a priority in **KleeneStar**’s priority management is a security-critical process carried out via a dedicated modal. The aim is to prevent accidental deletions and clearly inform the user about the consequences.

The dialog identifies the affected priority unambiguously, including its name and associated class. To confirm deletion, the exact name of the priority must be manually entered into an input field. Only when this input is correct does the "Delete" button become enabled.

The dialog clearly points out that this action cannot be undone. Deleting the priority removes all associated references, which may impact dependent structures such as workflows, SLA rules, or object fields.

The process can be canceled at any time via the "Cancel" button without applying changes. This modal thus provides a controlled, traceable, and safe way to permanently remove priority definitions from the system.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔PriorityDeleteModal═════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Delete Priority                                                      │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Prior║│ Are you sure you want to delete the priority 'Critical' in           │║─────┐║
║│     ║│ class 'Incident'?                                                    │║     │║
║│  - A║│ This action cannot be undone.                                        │║ity] │║
║│  - A║│                                                                      │║     │║
║│  - A║│ To confirm, please type the priority name 'Critical' in the          │║     │║
║│     ║│ box below:                                                           │║-----│║
║│     ║│ [                                                                  ] │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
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

## Sitemap Priority Management

This sitemap provides the technical and functional foundation for managing priorities within a class in the context of a workspace. It defines clearly structured routes that map the entire lifecycle of a priority—from creation and editing to copying and archiving through to permanent deletion.

Each route is designed to specifically support a given phase in a priority’s lifecycle. The separation of paths ensures clear responsibilities, a consistent user experience, and a traceable technical implementation. The result is a robust, modular system for controlling classification logic in the class context.

|Path                           |Page/View|Description
|-------------------------------|---------|--------------------------------------------------
|`/priorities/{classId}`        |Overview |All priorities of a class with search and filters.
|`/priorities/{classId}/add`    |Create   |Dialog that creates a priority in the class.
|`/priority/{priorityId}`       |Detail   |Detail page of a priority.
|`/priority/{priorityId}/edit`  |Edit     |Dialog that changes a priority.
|`/priority/{priorityId}/copy`  |Copy     |Dialog that copies a priority.
|`/priority/{priorityId}/delete`|Delete   |Dialog that confirms the removal.

## API Interfaces (REST) - Priority Management

For programmatic interaction, external integrations, and automation, **KleeneStar** provides a standardized REST API for managing priority definitions within a class. The interface follows REST principles and uses JSON as the data format. Authentication and authorization are ensured by **KleeneStar**. Standardized HTTP status codes indicate the outcome of each request, such as success, validation errors, permission issues, or missing resources.

Priority management is performed via the following endpoints:

|Endpoint                                 |HTTP Method|Description
|-----------------------------------------|-----------|------------------------------------------------------------------
|`/api/1/priorities`                      |GET        |Lists, filters (`q`, `wql`) and pages.
|`/api/1/priorities?id={id}`              |GET        |Returns a priority.
|`/api/1/priorities`                      |POST       |Creates a priority.
|`/api/1/priorities?id={id}`              |PUT, PATCH |Changes a priority; a field the payload leaves out stays as it is.
|`/api/1/priorities?id={id}`              |DELETE     |Removes a priority.
|`/api/1/priorities/state`                |GET        |Selection list of the states.
|`/api/1/priorities/uniquename`           |GET        |Whether a name is still free in the class.
|`/api/1/priorities/wql`                  |GET        |Suggestions for a WQL expression.
|`/api/1/priorities/{classId}/table`      |GET        |Rows of the overview of a class.
|`/api/1/priorities/{classId}/quickfilter`|GET        |Quickfilters of that overview.
|`/api/1/priorities/move`                 |PUT        |Changes the order of the priorities of a class.

The endpoints answer `200 OK` for a read or a change, `201 Created` for a new entry, `400 Bad Request` with the messages of the validation, `401 Unauthorized` without an account, `403 Forbidden` without the permission and `404 Not Found` for an unknown id.

## Priority Events

The `PriorityManager` announces changes as ordinary .NET events of its interface `IPriorityManager` (`EventHandler<Priority>`): they are raised in the process that made the change, after it was stored, and carry the entity itself. The core connects its audit log and its notifications to them, plugins subscribe the same way. They reach neither another process nor an external system; for those there are the webhooks of `KleeneStar.Integration`.

|Event Name       |Description
|-----------------|---------------------------------------------------------
|`PriorityAdded`  |A priority was created, also by copying one.
|`PriorityUpdated`|A priority was changed, its order and its state included.
|`PriorityRemoved`|A priority was deleted.

Planned, not implemented: events of their own for archiving, restoring and copying a priority.

## Permission Model

The permission model for priority management in **KleeneStar** is context-sensitive and enables fine-grained access control at the class level. Permissions are not assigned directly to individual priorities but are managed via so-called class profiles. These profiles link global user groups with specific policies within a class, creating a flexible, consistent rights concept aligned with organizational and domain requirements.

A user receives the rights defined in a policy for all priorities of a class if they belong to a global group linked to this policy in the class profile. The permissions thus apply to all priorities of the class, regardless of whether they are active, archived, or newly created.

Administrators with the `priority_admin_policy` can manage class profiles and thereby control the assignment of policies to groups. They determine which actions are permitted for a class within the scope of priority management.

Every permission below is declared and can be granted through its policies. What the pages and endpoints ask today is coarser: reading priorities comes with reading the content of the class, and every change of priorities asks for `class_update` on the class, which `workspace_update` on its workspace implies. Asking the finer permissions one by one is planned.

|Permission         |Description
|-------------------|-----------------------------------------------
|`priority_create`  |Create new priorities.
|`priority_read`    |Read metadata and states.
|`priority_update`  |Modify (name, description, order, state).
|`priority_delete`  |Permanent deletion (archived only).
|`priority_archive` |Archive active priorities.
|`priority_restore` |Restore archived versions.
|`priority_copy`    |Copy existing priorities.
|`priority_import`  |Import external priority definitions.
|`priority_export`  |Export priority definitions.

These permissions are grouped into policies that reflect typical roles and responsibilities. Policies can be assigned to global groups via the class profile.

|Policy                      |Description                        |Included Permissions
|----------------------------|-----------------------------------|------------------------------------------------------------
|`priority_admin_policy`     |Full access                        |all `priority_*`
|`priority_publisher_policy` |Lifecycle control without deletion |`priority_read`, `priority_archive`, `priority_restore`, `priority_export`
|`priority_edit_policy`      |Model maintenance                  |`priority_read`, `priority_update`, `priority_copy`
|`priority_view_policy`      |View only                          |`priority_read`
|`priority_importer_policy`  |Import                             |`priority_import`
|`priority_exporter_policy`  |Export                             |`priority_export`

There is no import or export of single priorities; `priority_import` and `priority_export` are declared for it. Priorities travel with the export of a workspace ([transfer](kleenestar.transfer.md)).

## Conclusion

Server-side priority management in **KleeneStar** provides a structured and powerful foundation for creating and maintaining priorities in the class context. By directly linking to class attributes and hierarchical organization, a flexible and extensible model emerges that can be efficiently integrated into existing processes.

The central `PriorityManager` takes on storage and announces changes. The user interface and the REST API serve the same operations.

Planned beyond that are the import and export of single priorities and the evaluation of the finer priority permissions.
