![KleeneStar](https://raw.githubusercontent.com/kleene-star/.github/main/docs/assets/img/banner.png)

# KleeneStar Managed Workflow Concept

The workflow concept in **KleeneStar** describes the modeled, server-side controlled management of object life cycles within a class. A workflow defines which states, transitions, conditions, validations, and follow-up actions are permitted for objects. The goal is to ensure consistent, safe, and traceable process execution, from capture through processing to closure. Workflows are closely tied to fields: a field of type `Workflow` names the workflow whose states it holds. The rules are enforced server-side, wherever the transition is started: on the object page, on a board, by an automation or over the REST API. Plugins add guards, validators and post functions of their own (`IWorkflowGuardManager`, `IWorkflowValidatorManager`, `IWorkflowPostFunctionManager`).

A workflow’s authorization is directly coupled to the authorization structure of the associated class. This eliminates a separate authorization management on the workflow level. Access and execution rights automatically follow from the existing class permissions and remain consistent across all states and transitions.

Transitions connect two states and contain metadata (e.g., keys). They can be supplemented by additional elements such as guards, validators, and post functions. A guard is a condition that must be met for a transition to be executed (for example, that the object has an assignee or that no open object blocks it). A validator checks before execution whether all required rules are met, for instance whether the description is filled or an attachment is present. After a successful transition, post functions can be executed to trigger side effects such as assigning the object, adding a comment, or watching it.

A workflow is active or archived. Changes to its graph are drafted beside it and take effect when they are published. Only the published graph is stored: earlier graphs are not kept, objects carry no workflow version, and an object always follows the published workflow of its class. Versions that can be compared and restored are planned, not implemented.

## Lifecycle of the Workflow

A new workflow is active at once. Its graph - states, transitions, guards, validators and post functions - is changed in the editor, which keeps the changes as one shared draft per workflow (see *Workflow Designer*). The draft has no effect on running objects.

Publishing replaces the graph of the workflow and removes the draft in the same transaction. The draft is validated like the publication, so an inconsistent graph is refused with a message. From then on every transition is judged by the new graph. Name, description and state of a workflow are no part of the draft; the edit dialog changes them directly.

An archived workflow offers no transitions: its objects keep the state they have until the workflow is made active again.

A deleted workflow is removed immediately and irrevocably together with its transitions and its draft; there is no retention period. The audit log keeps the record of the removal.

```
╔══════════════════════════════════════════════════════════════════════════════════════╗
║                                Workflow Lifecycle                                    ║
╠══════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                      ║
║                                 ┌──────────────────┐                                 ║
║                                 │     archive      │                                 ║
║                      new  ╔═════╧══╗         ┌─────▼────┐                            ║
║                        ───► active ║         │ archived │                            ║
║                           ╚═╤════▲═╝         └─┬──────┬─┘                            ║
║                             │    │   restore   │      │                              ║
║                             │    └─────────────┘      │                              ║
║                             │      ╔═════════╗        │                              ║
║                             └──────► deleted ◄────────┘                              ║
║                                    ╚═════════╝                                       ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

## Data Model

The data model of Managed Workflows in **KleeneStar** is anchored locally at the class level and forms the basis for structured control of object life cycles. Each workflow is assigned to a specific class and references relevant fields.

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

The class diagram of this chapter shows the design. The managers have the interfaces it names; the data types it draws as interfaces are plain entity classes of `KleeneStar.Model` in the code (`IClass` = `Class`, `IScreen` = `Form`, `IStatus` = `Status`, `ITransition` = `Transition`, `IWorkflow` = `Workflow`).

The application follows a modular, decoupled architectural principle. At its center is the `WorkflowManager`, exclusively responsible for the life cycle and management of all workflows. It provides a controlled interface for all interactions.

Each workflow instance contains central characteristics such as name, description, associated class and state. New workflows are created exclusively through the `WorkflowManager` to ensure data integrity and consistent access rules.

The `WorkflowManager` stores the workflows in the database, in one transaction per change. Nothing is loaded ahead at start: a workflow is read when it is asked for, and reads are shared for the rest of a request (`RequestReadCache`). Access is governed by the grants on the class and its workspace.

Every change of a workflow is recorded in the audit log ([audit](kleenestar.audit.md)) with time, account and the changed values. Reads and permission checks are not recorded.

```
╔KleeneStar.Core═══════════════════════════════════════════════════════════════════════╗
║                                                                                      ║
║                                ┌────────────────────┐                                ║
║                                │ <<Interface>>      │                                ║
║                                │ IComponentManager  │                                ║
║                                ├────────────────────┤                                ║
║                                └────────Δ───────────┘                                ║
║                                         ¦                                            ║
║                    ┌--------------------┴------------------┐                         ║
║                    ¦                                       ¦                         ║
║     ┌──────────────┴──────────────┐      ┌─────────────────┴────────────────┐        ║
║     │ <<Interface>>               │      │ <<Interface>>                    │        ║
║     │ IStatusManager              │      │ IWorkflowManager                 ├-----┐  ║
║     ├─────────────────────────────┤      ├──────────────────────────────────┤     ¦  ║
║     │ StatusAdded:Event           │      │ WorkflowAdded:Event              │     ¦  ║
║     │ StatusUpdated:Event         │      │ WorkflowUpdated:Event            │     ¦  ║
║     │ StatusRemove:Event          │      │ WorkflowRemoved:Event            │     ¦  ║
║   1 ├─────────────────────────────┤    1 ├──────────────────────────────────┤     ¦  ║
║   ┌─┤ Status:IEnumerable<IStatus> │   ┌──┤ Workflows:IEnumerable<IWorkflow> │     ¦  ║
║   │ ├─────────────────────────────┤   │  ├──────────────────────────────────┤     ¦  ║
║   │ │ Add(IClass, IWorkflow):     │   │  │ Add(IClass, IWorkflow):          │     ¦  ║
║   │ │   IWorkflowSateManager      │   │  │   IWorkflowManager               │     ¦  ║
║   │ │ Get(IClass,filter):         │   │  │ Get(IClass,filter):              │     ¦  ║
║   │ │   IEnumerable<IClass>       │   │  │   IEnumerable<IClass>            │     ¦  ║
║   │ │ Copy(IClass,IWorkflow):     │   │  │ Copy(IClass,IWorkflow):          │     ¦  ║
║   │ │   IWorkflowSateManager      │   │  │   IWorkflowManager               │     ¦  ║
║   │ │ Remove(IClass,IWorkflow):   │   │  │ Remove(IClass,IWorkflow):        │     ¦  ║
║   │ │   IWorkflowSateManager      │   │  │   IWorkflowManager               │     ¦  ║
║   │ └─────────────────────────────┘   │  └──────────────────────────────────┘     ¦  ║
║   │                                   │                                           ¦  ║
║   └─────────────────────┐             └─────────────────────────────┐             ¦  ║
║                       * │                                           │             ¦  ║
║           ┌─────────────▼───────────────┐     ┌────────────────┐    │             ¦  ║
║           │ <<Interface>>               │     │ <<Enum>>       │    │             ¦  ║
║           │ IStatus                     │     | StatusCategory |    │             ¦  ║
║           ├─────────────────────────────┤     ├────────────────┤    │             ¦  ║
║           │ Id:Guid                     │     │ ToDo           │    │             ¦  ║
║           │ Name:string                 │     │ InProgress     │    │             ¦  ║
║           | Category:TypeStatusCategory |     │ Wating         │    │             ¦  ║
║           └──────▲──────────────────────┘     │ Done           │    │             ¦  ║
║                  │ *                          └────────────────┘    │             ¦  ║
║                  │                                                  │             ¦  ║
║                  │              ┌───────────────┐                   │             ¦  ║
║                  │              │ <<Interface>> │                   │             ¦  ║
║                  │              │ IModel        │                   │             ¦  ║
║                  │              ├───────────────┤                   │             ¦  ║
║                  │              └──────Δ────────┘                   │             ¦  ║
║                  │                     ¦                            │             ¦  ║
║                  │                     ¦                            │             ¦  ║
║                  │    ┌────────────────┴──────────────┐ *           │             ¦  ║
║                  │    │ <<Interface>>                 ◄─────────────┘             ¦  ║
║                  │    │ IWorkflow                     │     ┌────────────────┐    ¦  ║
║                  │    ├───────────────────────────────┤     │ <<Enum>>       │    ¦  ║
║                  │    │ Id:Guid                       │     │ WorkflowStatus │    ¦  ║
║                  │    │ Name:String                   │     ├────────────────┤    ¦  ║
║                  │    │ Status:WorkflowStatus         │     │ Draft          │    ¦  ║
║                  │    │ Class:IClass                  │     │ Active         │    ¦  ║
║                  │    │ Created:DateTime              │     │ Archived       │    ¦  ║
║                  │  1 │ Updated:DateTime              │     └────────────────┘    ¦  ║
║                  └────┤ Statuses:IEnumerable<IStatus> │                           ¦  ║
║                  ┌────┤ Transitions:                  │                           ¦  ║
║                  │  1 │   IEnumerable<ITransition>    │                           ¦  ║
║                  │    └──────────────────────────Δ────┘                           ¦  ║
║                  │                               ¦                                ¦  ║
║                  │                               ¦                                ¦  ║
║                  │ *                             ¦                                ¦  ║
║            ┌─────▼────────────────────────┐      ¦                                ¦  ║
║            │ <<Interface>>                │      ¦                                ¦  ║
║            │ ITransition                  │      ¦                                ¦  ║
║            ├──────────────────────────────┤      ¦                                ¦  ║
║            │ Id:Guid                      │      ¦                                ¦  ║
║            │ Source:IStatus               │      ¦                                ¦  ║
║            │ Target:IStatus               │      ¦                                ¦  ║
║            │ Guards:                      │      ¦                                ¦  ║
║            │   IEnumerable<IGuard>        │      ¦                                ¦  ║
║            │ Validators:                  │      ¦                                ¦  ║
║            │   IEnumerable<IValidator>    │      ¦                                ¦  ║
║            │ PostFunctions:               │      ¦                                ¦  ║
║            │   IEnumerable<IPostFunction> │      ¦                                ¦  ║
║            │ Screen:IScreen               │      ¦                                ¦  ║
║            └──────────────────────────────┘      ¦                                ¦  ║
║                                                  ¦                                ¦  ║
║                                  ┌───────────────┴───────────────┐   create       ¦  ║
║                                  │ Workflow                      ◄----------------┘  ║
║                                  ├───────────────────────────────┤                   ║
║                                  │ Id:Guid                       │                   ║
║                                  │ Name:String                   │                   ║
║                                  │ State:WorkflowStatus          │                   ║
║                                  │ Class:IClass                  │                   ║
║                                  │ Created:DateTime              │                   ║
║                                  │ Updated:DateTime              │                   ║
║                                  │ Statuses:IEnumerable<IStatus> │                   ║
║                                  │ Transitions:                  │                   ║
║                                  │   IEnumerable<ITransition>    │                   ║
║                                  └───────────────────────────────┘                   ║
║                                                                                      ║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

The workflow management architecture in **KleeneStar.Core** is based on a component-oriented model that enables a clear separation of responsibilities and high extensibility. At its center is the `IWorkflowManager`, which as part of the `IComponentManager` forms the central interface for managing workflows. It controls the creation, update, removal, and querying of workflows and announces changes through the events `WorkflowAdded`, `WorkflowUpdated`, `WorkflowRemoved` and `TransitionExecuted`. The states of a class have a manager of their own, `IStatusManager`, with `StatusAdded`, `StatusUpdated` and `StatusRemoved`.

A workflow is the entity `Workflow` of `KleeneStar.Model` with a unique ID, name, description, state (`WorkflowState`: `Active`, `Archived`), associated class, and timestamps for creation and update. It has no access modifier of its own; who sees and uses it follows from its class.

Each workflow consists of a set of states (`Status`) and transitions (`Transition`). States are defined by an ID, a name, and a category (`StatusCategory`) such as "ToDo", "InProgress", "Waiting", or "Done". Transitions connect two states and include, besides source and target, a collection of conditions (Guards), validation rules (Validators), follow-up actions (PostFunctions), and optional UI elements (Form). This structure enables precise control of the object life cycle within a workflow.

## UI Concepts and Pages

The following UI mockups show how the complex structures and rules of workflow management in **KleeneStar** are translated into a comprehensible and user-friendly interface. The goal is to make working with workflows as intuitive, efficient, and safe as possible.

The user interface consistently follows the established design principles of the **KleeneStar** web application. This creates a familiar user experience with clear procedures and recognizable elements. Onboarding remains short, and typical tasks such as creating, editing, or activating workflows can be performed quickly and reliably.

The mockups are design sketches: they show the arrangement, not every detail of the pages as they are. Where a mockup shows more than the text around it describes, the text holds. In particular, versions of a workflow, their comparison and the simulation of a transition appear in mockups and are planned, not implemented.

### Class Management (Page)

The Class Management page forms the central administrative interface for all class types within a workspace and is closely integrated with **KleeneStar**'s Workflow Manager. In addition to structured class maintenance, including functions such as create, edit, copy, archive and delete, it serves as the starting point for assigning and controlling versioned workflows.

The tabular overview displays important attributes per class such as name, description and status. Additionally, there is direct access to each class’s associated workflows: via the options menu, the Manage Workflows function is available to create, edit, copy, archive or delete workflows.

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
║│  - All               │░│                                    [Search] [+ Add Class] │║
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

### Status Management (Page)

Status Management forms the central interface for maintaining all states used within workflows of a class. Each status describes a phase in an object’s life cycle and serves as the target or starting point for transitions. The page allows the creation of new status values, the editing of existing entries, and the safe deletion of no longer needed states.

For each status, properties such as name, description, and category can be defined. Changes directly affect workflow modeling. The page provides a tabular overview of all status values in a class.

Status maintenance is accessed directly from Class Management via the "Manage Status" menu item. New statuses can be added using the "Add Status" button. Existing entries can be edited or deleted via action menus, provided they are no longer referenced. This achieves a consistent, traceable, and flexibly expandable state logic for all object-related processes.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Incident / Status                                                 │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Status────────────────┐ ┌Status Content─────────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│  - All               │░│ My Statuses                        [Search] [+ Add Status]│║
║│  - ToDo              │░│                                                           │║
║│  - InProgress        │░│ Status Name  | Category   | Description                   │║
║│  - Waiting           │░│--------------|------------|-------------------------------│║
║│  - Done              │░│ ToDo         | ToDo       | Newly created             […] │║
║│                      │░│ InProgress   | InProgress | In progress                ¦  │║
║│                      │░│ Review       | InProgress | Under review  ┌────────────┴┐ │║
║│                      │░│ Done         | Done       | Completed     │ Edit        │ │║
║│                      │░│                                           │ Copy        │ │║
║│                      │░│                                   ‹ Prev  │ <section>   │ │║
║│                      │<│                                           ├─────────────┤ │║
║│                      │<│                                           │ Delete      │ │║
║│                      │<│                                           └─────────────┘ │║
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

### Workflow Management - New/Edit Status (Modal)

The modal for creating and editing status values in Status Management is used to maintain the basic properties of a status used within a workflow. It opens when a new status is to be added or an existing one edited. Central details such as name, description, and category can be captured or adjusted.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔StatusAddEditModal══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Status / Edit Status                                             │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Statu║│                                                                      │║─────┐║
║│     ║│                                                                      │║     │║
║│  - A║│           Name*: [                                                 ] │║─────┤║
║│  - T║│        Category: [ ToDo                                           ▼] │║     │║
║│  - I║│     Description: [                                                 ] │║atus]│║
║│  - W║│                                                                      │║     │║
║│  - D║│                                                                      │║     │║
║│     ║│                                                                      │║-----│║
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

### Workflow Management - Copy Status (Modal)

The copy modal exclusively serves to duplicate an existing status value within Status Management. It opens when an existing status is to be used as a template for a new entry. The aim is to quickly adopt the properties of an existing status and adjust them, without changing the original.

In the modal, the fields name, category, and description are automatically prefilled with the source status values. The user can adjust these to uniquely name and describe the new status in context. Copying facilitates reuse of proven status configurations and accelerates model maintenance, especially for similar process phases or parallel workflows.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔StatusCopyModal═════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Copy Status                                                          │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Statu║│                                                                      │║─────┐║
║│     ║│ You are about to copy the status 'Review'.                           │║     │║
║│  - A║│ Please adjust the details for the new status below.                  │║─────┤║
║│  - T║│                                                                      │║     │║
║│  - I║│     Neuer Name*: [ Review Copy                                     ] │║atus]│║
║│  - W║│        Category: [ ToDo                                           ▼] │║     │║
║│  - D║│     Description: [ Copy of Status 'Review'                         ] │║     │║
║│     ║│                                                                      │║-----│║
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

### Workflow Management - Delete Status (Modal)

The delete modal serves the final removal of an existing status value from Status Management. It opens when a status is no longer needed or should be removed for reasons of consistency and clarity.

However, a status can only be deleted if it is not used in any workflow. This applies to active, archived, and draft workflows alike. This check happens automatically before the deletion is permitted. If the status is still in use, the user is informed accordingly and the deletion is blocked.

When the modal opens, the name of the status to be deleted is displayed clearly to avoid accidental deletions. The user receives a safety prompt stating that this operation cannot be undone. Only after explicit confirmation and successful availability check is the status permanently removed from the system.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔StatusDeleteModal═══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Delete Status                                                        │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Statu║│                                                                      │║─────┐║
║│     ║│ Delete "Review"?                                                     │║     │║
║│  - A║│                                                                      │║─────┤║
║│  - T║│                                                                      │║     │║
║│  - I║│ This cannot be undone. Hold the button down to delete.               │║atus]│║
║│  - W║│                                                                      │║     │║
║│  - D║│                                                                      │║     │║
║│     ║│                                                                      │║-----│║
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

### Workflow Management (Page)

This page provides the central administration view for all workflows assigned to a class with name, description and state. From here workflows are created, opened in the graphical designer, edited, copied, archived and deleted.

Search and filters facilitate navigation. New workflows (e.g., for alternative process paths or special cases) are created via the "Add Workflow" button. The page is reached from Class Management via the "Manage Workflows" menu.

Published workflows directly affect the process control of the associated objects. Drafts, on the other hand, remain without consequence for ongoing operations until explicitly published and enable risk-free evolution. The page thus supports both operational control and the controlled evolution of workflows within the class context.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│ / Service Desk / Incident / Workflows                                              │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workflows─────────────┐ ┌Workflows Content──────────────────────────────────────────┐║
║│                      │░│                                                           │║
║│  - All               │░│                                  [Search] [+ Add Workflow]│║
║│  - Drafts            │░│                                                           │║
║│  - Active            │░│ Workflow Name     | Version | Status                      │║
║│  - Archived          │░│-------------------|---------|-----------------------------│║
║│                      │░│ Incident Default  | v2      | Active                  […] │║
║│                      │░│ Incident Draft    | v3      | Draft                    ¦  │║
║│                      │░│ Escalation Flow   | v1      | Archived    ┌────────────┴┐ │║
║│                      │░│                                           │ Edit        │ │║
║│                      │░│                                   ‹ Prev  │ Copy        │ │║
║│                      │░│                                           │ Publish     │ │║
║│                      │<│                                           │ Versions    │ │║
║│                      │<│                                           │ Permissions │ │║
║│                      │<│                                           │ <section>   │ │║
║│                      │░│                                           ├─────────────┤ │║
║│                      │░│                                           │ Delete      │ │║
║│                      │░│                                           └─────────────┘ │║
║├──────────────────────┤░│                                                           │║
║│                   << │░│                                                           │║
║└──────────────────────┘ └───────────────────────────────────────────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workflow Designer

The Workflow Designer is a central tool for modeling and maintaining state logic. It supports both visual and tabular editing modes, providing maximum flexibility for different user needs.

In the visual view, workflows can be designed intuitively via drag-and-drop, while the tabular view enables structured maintenance of complex models in list form. Both variants offer comprehensive functions for configuring states, transitions, validation rules, and follow-up actions.

#### Workflow Designer - Visual View (Page)

The Workflow Designer enables visual modeling of a class’s state machine with drag-and-drop support, direct editing of state and transition properties, and embedded validation and publication control. States are arranged as nodes on a canvas, and transitions are represented as directed edges. A properties panel provides context-sensitive settings, including labels, guards, validators, and post functions. Changes to the draft are revision-safe. Before publication, the designer consistently checks the reachability of all end states and reference integrity to forms.

The designer **is** the page rather than a block on it, and takes the height the content region offers (`ControlDataWorkflow.Fill`, set by `WorkflowDetailViewFragment`): the canvas and the properties pane end where the pane does and scroll on their own, instead of a fixed frame leaving the rest of the page empty below it. The viewport arithmetic this used to be (`100vh` minus a guessed chrome height) is gone — it was never applied anyway, because the rule it fed was keyed on the controller class the framework strips at mount, and the designer sat at the graph editor's 400px floor.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│  / Service Desk / Incident / Incident Draft / Designer                             │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workflow─┬──────┬───────────────────────────────────────────────────────────────────┐║
║│ Visual  │ Text │                                                                   │║
║│         └──────┴──────────────────────────────────────────────┬────────────────────┤║
║│                                                               │ Transition         │║
║│  new ┌──────┐                                                 │                    │║
║│  ---►│ Open ├─────┐                                           │  Edit              │║
║│      └──────┘     │                                           │  Guards (0         │║
║│                   ▼                                           │  Validators (0)    │║
║│            ┌─────────────┐                                    │  PostFunctions (5) │║
║│            │ In Progress ├─────┐                              │  <section>         │║
║│            └─────────────┘     │                              │  Delete            │║
║│                   ▲            ▼                              │                    │║
║│                   │       ┌────────┐                          │                    │║
║│                   └───────┤ Review ├─────┐                    │                    │║
║│                           └────────┘     │                    │                    │║
║│                                          ▼                    │                    │║
║│                                      ┌──────┐                 │                    │║
║│                                      │ Done │                 │                    │║
║│                                      └──────┘                 │                    │║
║│                                                               │                    │║
║└───────────────────────────────────────────────────────────────┴────────────────────┘║
║┌Footer──────────────────────────────────────────────────────────────────────────────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

##### Draft and publish

The designer uses the draft mode WebExpress's workflow editor brings (`ControlDataWorkflow.DraftServiceFactory`,
`RestApiWorkflowDraft`). For the administrators of the workflow's class every change goes to the
workflow's draft (`WorkflowDraft`, one per workflow, shared by everyone editing it), which the objects
moving through the workflow never see; the footer shows **Publish** and **Discard draft**. A workflow
managed by its blueprint is not drafted (`WorkflowEditor.MayDraft`), and anyone else is offered no draft.

- `/api/1/workflows/workfloweditordraft?id={workflowId}` (`WorkflowEditorDraft`): GET answers
  `{ draft, updated, revision }`, PUT stores the states and transitions (catalogs are not stored), DELETE
  discards it. A save carries the `draftRevision` it was edited on top of; a stale one is answered `409`
  (checked again inside the store through the row's concurrency token). The draft is held to the statuses
  the class offers (`RetrieveStateCatalog`), as its publication is.
- `/api/1/workflows/workfloweditor` (`WorkflowEditor`): GET answers the drafted states (name, colour and
  symbol refreshed from their statuses) and transitions where a draft exists and the caller may draft;
  PUT **is** the publication. The version stays the published workflow's, so a publication is refused when
  someone else published since; it applies the workflow and deletes the draft in the same `SaveChanges`.

#### Workflow Designer - Tabular View (Page)

The tabular workflow management allows faithful maintenance of states and transitions without a graphical canvas. States and transitions are displayed in separate tables with clear columns for keys, labels, typings, as well as rules and actions. Inline actions allow quick editing, configuration of guards, validators, and post functions. Drafts are stored revision-safely. Before publication, the system checks the reachability of all end states and reference integrity to forms.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Breadcrumb──────────────────────────────────────────────────────────────────────────┐║
║│  / Service Desk / Incident / Incident Draft / Designer                             │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
║┌Workflow─┬──────┬───────────────────────────────────────────────────────────────────┐║
║│ Visual  │ Text │                                                                   │║
║├─────────┘      └───────────────────────────────────────────────────────────────────┤║
║│  Source*: [ Open      ▼]                                                           │║
║│  Target*: [ Done      ▼]                                                           │║
║│                                                                                    │║
║│  [+ AddTransition]                                                                 │║
║│                                                                                    │║
║│ Label           | Source      | Target                                             │║
║│-----------------|-------------|----------------------------------------------------│║
║│ Submit          | Open        | In Progress                                    […] │║
║│ Request review  | In Progress | Review                                         […] │║
║│ Approve         | Review      | Done                                            ¦  │║
║│ Reject          | Review      | In Progress                      ┌──────────────┴┐ │║
║│                                                                  │ Edit          │ │║
║│                                                                  │ Guards        │ │║
║│                                                                  │ Validators    │ │║
║│                                                                  │ PostFunctions │ │║
║│                                                                  │ <section>     │ │║
║│                                                                  ├───────────────┤ │║
║└──────────────────────────────────────────────────────────────────│ Delete        │─┘║
║┌Footer────────────────────────────────────────────────────────────└───────────────┘─┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Workflow Management - New/Edit Transition (Modal)

The modal for creating and editing transitions in workflow management is used to maintain the basic information of a transition. It opens when a new transition is to be added or an existing one edited. Central properties such as label and description can be configured. More complex settings such as guards, validators, post functions, or UI options are not part of the modal and, if necessary, must be performed via advanced editing functions or the tabular view. The modal aims at a quick, focused capture of the core information required for the workflow’s structure and functionality.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkflowAddEditModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Workflow / Edit Workflow                                         │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│ Visu║│                                                                      │║     │║
║│     ║│          Label*: [                                                 ] │║─────┤║
║│     ║│            Form: [                                                ▼] │║     │║
║│  new║│     Description: [                                                 ] │║     │║
║│  ---║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║)    │║
║│     ║│                                                                      │║ (5) │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║│     ║                                                                        ║     │║
║│     ║                                                       [Save] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Workflow Management - Guard Management (Modal)

In the Workflow Designer, the Guard Management modal provides a targeted way to add conditions to transitions that control their executability. Guards define under which prerequisites a transition may be triggered within a workflow, as an expression over the guards the core ships: the object has an assignee (`assignee.set`), the caller is its assignee or creator (`actor.is.assignee`, `actor.is.creator`), nothing open blocks it (`relations.unblocked`), its sub-objects are done (`children.completed`). The modal opens when an existing transition is to be supplemented with a guard condition or an existing one adjusted.

Configuration is carried out via a structured interface that supports both simple conditions and complex logical combinations. AND and OR branches can be used to combine multiple criteria. Integrated validation checks the syntax and consistency of inputs, while a description documents the condition’s logic. The modal aims at precise, traceable, and safe control of transition logic that meets the requirements of complex workflows.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkflowGuardModal══════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Guard / Edit Guard                                               │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│ Visu║│  Guard*: [                                                        ▼] │║     │║
║│     ║│                                                                      │║─────┤║
║│     ║│  [+ AddGuard]                                                        │║     │║
║│  new║│                                                                      │║     │║
║│  ---║│ Guard condition:                                                     │║     │║
║│     ║│    AND                                                             x │║     │║
║│     ║│    ├─ user role == "Reviewer"                                      x │║)    │║
║│     ║│    ├─ field "Priority" == "High"                                   x │║ (5) │║
║│     ║│    └─ OR                                                           x │║     │║
║│     ║│        ├─ group == "IncidentManager"                               x │║     │║
║│     ║│        └─ user attribute "Region" == "EMEA"                        x │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║│     ║                                                                        ║     │║
║│     ║                                                                [Done]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Workflow Management - Validator Management (Modal)

In the Workflow Designer, the Validator Management modal enables targeted configuration of validation rules evaluated before a transition is executed. Validators ensure that specific prerequisites are met before a state change may occur, for example completeness of required fields, compliance with specified formats, or fulfillment of business conditions. The modal is invoked when an existing transition is to be supplemented with a new validation rule or an existing rule adjusted.

Within the modal, simple validation rules can be defined, such as whether a particular field is filled or a date is set correctly. For more complex requirements, multiple conditions can be logically combined, either requiring that all are fulfilled (AND) or at least one of several suffices (OR).

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkflowValidatorModal══════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Validator / Edit Validator                                       │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│ Visu║│  Validator*: [                                                    ▼] │║     │║
║│     ║│                                                                      │║─────┤║
║│     ║│  [+ AddValidator]                                                    │║     │║
║│  new║│                                                                      │║     │║
║│  ---║│ Validator rules:                                                     │║     │║
║│     ║│    AND                                                             x │║     │║
║│     ║│    ├─ field "Summary" != empty                                     x │║)    │║
║│     ║│    ├─ field "DueDate" >= today                                     x │║ (5) │║
║│     ║│    └─ OR                                                           x │║     │║
║│     ║│        ├─ field "Category" == "Urgent"                             x │║     │║
║│     ║│        └─ user attribute "ClearanceLevel" >= 3                     x │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║│     ║                                                                        ║     │║
║│     ║                                                                [Done]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

#### Workflow Management - Postfunction Management (Modal)

In the Workflow Designer, the Postfunction Management modal enables targeted configuration of actions that run automatically after a successful transition. The core ships six: assigning the object to the caller (`assign.to.actor`), clearing the assignee (`assignee.clear`), storing the note of the transition's form as a comment (`screen.note.comment`), watching the object (`actor.watch`), and two marks for the customer portal. `portal.accept` and `portal.reject` do nothing themselves: they name the transitions whoever filed a request takes to confirm the result or to say what is still open (see `kleenestar.portal.md`, *The answer of the requester*). Anything beyond that, such as setting a field, notifying somebody or creating an object, is done by an automation that listens to the transition (`KleeneStar.Automation`), or by the rules a plugin adds: guards, validators and post functions are open catalogs (`IWorkflowGuard`, `IWorkflowValidator`, `IWorkflowPostFunction`), and those of a plugin stand in the designer beside the core's. The modal opens when an existing transition is to be supplemented with a new post function or an existing one adjusted.

A post function runs in the commit of the transition, after the state was written; one that fails is reported and does not undo the move. A **binding** one (`IWorkflowPostFunction.Binding`) does what the new state claims, such as the reservation behind the state *Reserved*: it runs after the validators and before the state is written, and when it throws - a `WorkflowRefusedException` carries the reason for the user - the object does not move, and what the binding functions changed about it is dropped: its values as well as its own properties (summary, assignee, parent), which are held back until all of them did their work and announced only with the commit. A caller that holds the commit already keeps its own changes. Within the move each function sees what the ones before it changed (`WorkflowRuleContext.Object`, `ObjectManager.GetObject`). Changes made to other objects stay, so a binding function checks everything before it writes.

A guard or validator whose plugin is missing counts as not met: a rule nobody can judge must not let an object pass.

Within the modal, simple actions can be selected and configured directly, for example automatically setting a status or adding a comment. For more complex sequences, multiple post functions can be combined and ordered. The interface supports both standard functions and custom extensions, with a description to facilitate traceability of the configuration.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkflowPostfunctionModal═══════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Add Postfunction / Edit Postfunction                                 │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│ Visu║│  Postfunction*: [                                                 ▼] │║     │║
║│     ║│                                                                      │║─────┤║
║│     ║│  [+ AddValidator]                                                    │║     │║
║│  new║│                                                                      │║     │║
║│  ---║│ Postfunction actions:                                                │║     │║
║│     ║│    1. Set field "Status" = "In Progress"                           x │║     │║
║│     ║│    2. Add comment: "Processing has started."                       x │║)    │║
║│     ║│    3. Send notification to group "SupportTeam"                     x │║ (5) │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║│     ║                                                                        ║     │║
║│     ║                                                                [Done]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workflow Management - Copying (Modal)

Copying a workflow enables quick reuse of proven process models within the same class. States and transitions, including guards, validators, and post functions, are taken over; the copy receives an identity and a name of its own and is independent of its original.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔WorkflowCopyModa════════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Se║│ Copy Workflow                                                        │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│     ║│ You are about to copy the workflow 'Incident Default (v2)'.          │║     │║
║│  - A║│ Please adjust the details for the new workflow below.                │║flow]│║
║│  - D║│                                                                      │║     │║
║│  - A║│ Workflow Name*: [ Incident Default (Copy)                          ] │║     │║
║│  - A║│    Description: [ Draft copied from v2.                            ] │║-----│║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│   Note: Copied workflows start as Draft and must be published to     │║     │║
║│     ║│         become effective.                                            │║     │║
║│     ║│                                                                      │║     │║
║│     ║└──────────────────────────────────────────────────────────────────────┘║     │║
║├─────║                                                                        ║     │║
║│     ║                                                       [Copy] [Cancel]  ║     │║
║└─────║                                                                        ║─────┘║
║┌Foote╚════════════════════════════════════════════════════════════════════════╝─────┐║
║│ [Documentation]        |        KleeneStar v1.2.3        |      [Report a problem] │║
║└────────────────────────────────────────────────────────────────────────────────────┘║
╚══════════════════════════════════════════════════════════════════════════════════════╝
```

### Workflow Management - Deletion (Modal)

Deleting a workflow is irreversible and requires confirmation. The dialog is opened from the workflow's page or from the list, names the workflow, and can be left via "Cancel" without making changes.

An active workflow can be deleted as well as an archived one. The dialog is confirmed by holding the *Delete* button down. The audit log keeps the record of the removal.

```
╔WebAppPage════════════════════════════════════════════════════════════════════════════╗
║┌Header──────────────────────────────────────────────────────────────────────────────┐║
║│ * KleeneStar     Workspace ▼   Insight ▼         [+ AddObject]         [Search]    │║
║└─────╔═WorkflowDeleteModal════════════════════════════════════════════════════╗─────┘║
║┌Bread║┌Form──────────────────────────────────────────────────────────────────┐║─────┐║
║│ / Wo║│ Delete Workflow                                                      │║     │║
║└─────║├──────────────────────────────────────────────────────────────────────┤║─────┘║
║┌Workf║│                                                                      │║─────┐║
║│     ║│ Delete "Incident Default"?                                           │║     │║
║│  - A║│                                                                      │║flow]│║
║│  - D║│                                                                      │║     │║
║│  - A║│                                                                      │║     │║
║│  - A║│ This cannot be undone. Hold the button down to delete.               │║-----│║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║ […] │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║xt › │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│                                                                      │║     │║
║│     ║│ Note: Published (active) versions must be archived before deletion.  │║     │║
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

## Sitemap

The sitemap defines navigation paths and visibility logic for workflow management within the application. It forms the basis for routing in the context of workspace and class and allows deep-linkable addresses for list views, detail/edit views (designer or table view), publication, versioning, as well as archiving and deletion. Additionally, status maintenance, transition detail routes, permission and trigger management, and validation/simulation are addressable.

|Path                       |Page/View|Description
|---------------------------|---------|------------------------------------------------
|`/statuses/{classId}`      |Overview |All statuses of a class with search and filters.
|`/statuses/{classId}/add`  |Create   |Dialog that creates a status in the class.
|`/status/{statusId}`       |Detail   |Detail page of a status.
|`/status/{statusId}/edit`  |Edit     |Dialog that changes a status.
|`/status/{statusId}/copy`  |Copy     |Dialog that copies a status.
|`/status/{statusId}/delete`|Delete   |Dialog that confirms the removal.

|Path                           |Page/View|Description
|-------------------------------|---------|----------------------------------------------------------------------------------------------
|`/workflows/{classId}`         |Overview |All workflows of a class with search and filters.
|`/workflows/{classId}/add`     |Create   |Dialog that creates a workflow in the class.
|`/workflow/{workflowId}`       |Detail   |Detail page of a workflow.
|`/workflow/{workflowId}/edit`  |Edit     |Dialog that changes a workflow.
|`/workflow/{workflowId}/copy`  |Copy     |Dialog that copies a workflow.
|`/workflow/{workflowId}/delete`|Delete   |Dialog that confirms the removal.
|`/workflow/{workflowId}/flow`  |Designer |The graphical editor of the graph with its transitions, guards, validators and post functions.

Planned, not implemented: pages for the versions of a workflow, for simulating a transition, and for importing and exporting single workflows.

## API Interfaces (REST Endpoints)

For programmatic access, integration of external systems, and process automation, **KleeneStar** provides a standardized REST API. This interface enables workflow management at the class level and adheres to REST principles. JSON is used as the data exchange format. Authentication and authorization are handled by **KleeneStar**. The status of each request is communicated using standardized HTTP status codes, including successful execution, validation errors, access issues, or missing resources.

Workflow management is performed via the following endpoints:

|Endpoint                                          |HTTP Method     |Description
|--------------------------------------------------|----------------|------------------------------------------------------------------
|`/api/1/statuses`                                 |GET             |Lists, filters (`q`, `wql`) and pages.
|`/api/1/statuses?id={id}`                         |GET             |Returns a status.
|`/api/1/statuses`                                 |POST            |Creates a status.
|`/api/1/statuses?id={id}`                         |PUT, PATCH      |Changes a status; a field the payload leaves out stays as it is.
|`/api/1/statuses?id={id}`                         |DELETE          |Removes a status.
|`/api/1/statuses/state`                           |GET             |Selection list of the states.
|`/api/1/statuses/uniquename`                      |GET             |Whether a name is still free in the class.
|`/api/1/statuses/wql`                             |GET             |Suggestions for a WQL expression.
|`/api/1/statuses/{classId}/table`                 |GET             |Rows of the overview of a class.
|`/api/1/statuses/{classId}/quickfilter`           |GET             |Quickfilters of that overview.
|`/api/1/statuses/category`                        |GET             |Selection list of the status categories.
|`/api/1/workflows`                                |GET             |Lists, filters (`q`, `wql`) and pages.
|`/api/1/workflows?id={id}`                        |GET             |Returns a workflow.
|`/api/1/workflows`                                |POST            |Creates a workflow.
|`/api/1/workflows?id={id}`                        |PUT, PATCH      |Changes a workflow; a field the payload leaves out stays as it is.
|`/api/1/workflows?id={id}`                        |DELETE          |Removes a workflow.
|`/api/1/workflows/state`                          |GET             |Selection list of the states.
|`/api/1/workflows/uniquename`                     |GET             |Whether a name is still free in the class.
|`/api/1/workflows/wql`                            |GET             |Suggestions for a WQL expression.
|`/api/1/workflows/{classId}/table`                |GET             |Rows of the overview of a class.
|`/api/1/workflows/{classId}/quickfilter`          |GET             |Quickfilters of that overview.
|`/api/1/workflows/graph`                          |GET             |The graph of a workflow for a reading view.
|`/api/1/workflows/workfloweditor?id={id}`         |GET, PUT        |The graph for the editor; the PUT publishes it.
|`/api/1/workflows/workfloweditordraft?id={id}`    |GET, PUT, DELETE|The shared draft of a workflow.
|`/api/1/transitions/{objectKey}?fieldid=&stateid=`|GET             |Moves an object into another state, see the next section.

The endpoints answer `200 OK` for a read or a change, `201 Created` for a new entry, `400 Bad Request` with the messages of the validation, `401 Unauthorized` without an account, `403 Forbidden` without the permission and `404 Not Found` for an unknown id.

Planned, not implemented: endpoints for the versions of a workflow, for validating without saving, and for the import and export of single workflows. Workflows travel with the export of a workspace ([transfer](kleenestar.transfer.md)).

## Transitions on the Object Page

The status card of a detail page (`ObjectPropertyWorkflowCardFragment`) lists the states the person may move the object to. An entry links to `/api/1/transitions/{key}?fieldid=&stateid=`, which runs `IWorkflowManager.ExecuteTransition` and redirects back to the page it was asked from (`ReturnAddress`); a transition with a form opens its dialog instead (`WWW/Issue/{key}/Transition`).

- **The page is not reloaded.** `kleenestar.core.object.refresh.js` takes over the click on a link whose path is the one the page names in the meta tag `kleenestar.object.transition` (`ObjectRefreshFragment`), requests it in the background and follows the redirect, so the answer is the page rendered with the new state. The submit of a transition dialog (recognised by its hidden `TransitionStateId`) ends the same way, with the page fetched again.
- **Only what changed is replaced.** The script keeps the server markup of the page (taken before the controller builds the controls) and compares it with the new one, region by region (`#wx-breadcrumb`, `#wx-content`). It descends into plain markup and the framing controls (split, section) while only children with an id differ, and replaces an element as a whole where anything else differs or a control owns it; the controller builds the new controls and tears down the old ones. Status badge, status card, updated date and SLA meters change; the selected tab, a comment being written and the scroll position stay. The bell in the header is no region of the object: it updates itself (next entry).
- **The bell updates independently.** After a notification is saved, marked as read or removed, the WebExpress message queue delivers a `UserNotification` change to the owner's connections. The bell requests the localized dropdown from `/api/1/notifications/bell` and the notification table refreshes through its data service. The client also refreshes both controls on the first connection, after a reconnect and when the browser restores a cached page. This covers changes made while the client could not receive messages. Both requests resolve the caller independently. The queue message contains no notification text.
- **Notification details open in place.** The bell and the notification table open the same WebExpress dialog (`NotificationDetailModalFragment`). Its content comes from `/api/1/notifications/detail?id=`, which loads the entry for its owner and marks it as read on first access: reading the address is opening the entry, so any GET of it (a retry included) marks it. An entry that is gone or belongs to somebody else is answered with status 200 and the same notice, so the dialog shows it without a transport failure. The dialog offers a separate link to the stored local target when one is available; the removal of a record with a page of its own is recorded without target (`CoreHub.AddRemovalNotification`), since that page no longer exists. `/notifications/read?id=&target=` remains for the explicit mark as read command and for older links: it marks the entry and redirects to the target, or to the center without one.
- **What cannot be laid over is followed.** An answer that is no page of this object (a sign-in, an object that moved, a failed request) is navigated to or the page is reloaded; the transition endpoint itself is never requested twice. The toast arrives over the message queue as before.
- **The preview pane works the same way.** A master-detail pane is a frame embedding the preview (`WWW/Issue/{key}/Preview`, which carries the same meta tags through `ObjectRefreshFragment`). The script keeps the markup of every preview its frame loads (`DATA_ARRIVED_EVENT`), runs the status entries of the preview's menu in the background (asked on behalf of the preview, so the redirect returns the preview) and lays the new preview over the pane; the hosting overview is not reloaded. The script is therefore included on every page (`IncludeObjectRefreshScript` is unscoped) and stays inert where no object is named.
- **Changes by others arrive live.** `CommitManager` announces every commit with the object's id on WebExpress's data change channel (`ObjectChangeNotices`, domain named in the meta tag `kleenestar.object.domain`; a batch that touched one object names it). A detail page or preview of that object fetches itself again after the announcements have settled, replaces what changed and flashes the replaced elements (`ks-change-flash`, the warning tint of a changed table row). A change from outside never replaces the element holding the focus (it waits until the focus leaves), the reader's own actions are not flashed, a value just saved in place is not rebuilt by its own announcement, and a replaced tab control keeps the tab it showed.

## Moving Objects on the Kanban Board

The Kanban board of the issue and asset overviews is a second place to execute a transition, beside the state dropdown on the object page, and it asks the workflow the same questions: a drop is a state change, not a repositioning.

- **The board offers the statuses of its classes.** A board spans every class of its kind in the workspace, and statuses are defined per class, so the board addresses a status by its **name** across classes (`KanbanStatusCatalog`): the `Open` of the incident class and the `Open` of the problem class are one entry, and a drop resolves it back to the status of the dropped card's own class. Only statuses a class's workflow takes part in are listed. A board whose classes have no workflow offers none and moves cards on screen only.
- **A column holds statuses.** By default a column holds every status of its status category. An administrator can assign a column its own statuses through the column menu (*Column statuses*, stored in `KanbanBoardColumn.Statuses`); a status assigned to a column is placed there ahead of its category, and is no longer offered by the column of its category. A column that follows its category keeps following it through renames and reorders - only a changed assignment is stored.
- **A card says where it may go.** Its allowed statuses are the ones the state dropdown would offer the same person: reachable by an active transition and let through by the guards (`IWorkflowManager.GetOfferedStatuses`), none for a caller who may not execute transitions on the object. A drop into a column with exactly one fitting status moves the card at once; with several the board asks which; with none the card stays where it was.
- **The drop runs the transition.** `IWorkflowManager.ExecuteTransition` checks reachability, guards and validators again and runs the post functions, inside one commit. A refusal returns the card, and the board shows the reason there (a `RestApiRefusal`, translated into the language of the request). A validator that stops the move refuses it like any other.
- **A transition with a form opens its dialog** When the workflow gives the transition a form (`Transition.ScreenFormId`, an active additional form of the class), a drop does not move the card: the card names the address of the transition's dialog per status key in WebExpress's `RestApiKanbanCard.MoveDialogs` (filled by `RestApiObjectKindKanban.MoveDialogs`), and the board stores no such drop but opens the dialog in `#modal-form` - the same `WWW/Issue/{key}/Transition` the status card opens. Its submit runs the transition with the entered values in one commit. The dialog's form only closes (`TypeRestFormSuccess.None`): on the object page the refresh script brings the page up to date in place (see *Transitions on the Object Page*); a board overrides the success action in the modal (`successAction = "none"`) and loads its cards again, so tab, selection and search survive. The framework itself refuses a move into a status with a dialog (`webexpress.webapp:kanban.refused.dialog`). `MoveCard` refuses such a move outright (`object.kanban.refused.screen`), which only a board loaded before the form was given to the transition still sends.

## Workflow Events

The `WorkflowManager` announces changes as ordinary .NET events of its interface `IWorkflowManager` (`EventHandler<Workflow>`): they are raised in the process that made the change, after it was stored, and carry the entity itself. The core connects its audit log and its notifications to them, plugins subscribe the same way. They reach neither another process nor an external system; for those there are the webhooks of `KleeneStar.Integration`.

|Event Name                                     |Description
|-----------------------------------------------|---------------------------------------------------------------------------------------------------------------
|`WorkflowAdded`                                |A workflow was created, also by copying one.
|`WorkflowUpdated`                              |A workflow was changed, a publication of its graph and a change of its state included.
|`WorkflowRemoved`                              |A workflow was deleted.
|`TransitionExecuted`                           |An object changed its state (`WorkflowTransitionResult`: the object, the transition, both states, the account).
|`StatusAdded`, `StatusUpdated`, `StatusRemoved`|A status was created, changed or deleted (`IStatusManager`).

Planned, not implemented: events of their own for validating, publishing, archiving, restoring and copying a workflow, for changed grants and for failed post functions. Triggers are the matter of the automations (`KleeneStar.Automation`), not of a workflow.

## Permissions Model

**KleeneStar** grants workflow-related permissions on the class and its workspace: they hold for every workflow of the class. Grants on a single workflow or a single transition are planned, not implemented; who may take a transition is narrowed by its guards. The rules are enforced server-side. Every change is recorded in the audit log.

- **Assignment logic:** A user inherits the rights of a policy if they belong to a group for which a profile exists in the context (Workspace → Class).
- **Granularity:** `transition_execute` decides who may move an object; it also comes with `workspace_write_content`. Every other permission below is declared and can be granted through its policies. What the pages and endpoints ask today is coarser: reading workflows and statuses comes with reading the content of the class, and every change of workflows and statuses asks for `class_update` on the class, which `workspace_update` on its workspace implies. Asking the finer permissions one by one is planned.
- **Delegation:** Workflow administrators (e.g., via `workflow_admin_policy`) manage the profiles of the class.

The following table lists fine-grained permissions for workflow management:

|Permission                    |Description
|------------------------------|----------------------------------------------------------------------------------
|`workflow_read`               |Read workflow metadata, states and transitions.
|`workflow_update`             |Edit drafts (states, transitions, guards, validators, post functions).
|`workflow_validate`           |Run consistency check for a draft; access validation reports.
|`workflow_publish`            |Publish a draft.
|`workflow_archive`            |Archive an active workflow.
|`workflow_restore`            |Restore an archived workflow.
|`workflow_copy`               |Copy an existing workflow.
|`workflow_delete`             |Permanently delete a workflow.
|`workflow_versions_read`      |Read the versions (planned, there are none).
|`workflow_import`             |Import workflow definitions (planned).
|`workflow_export`             |Export workflow definitions (planned).
|`workflow_manage_permissions` |Assign/update/remove permissions (workflow/transition-specific).
|`transition_execute`          |Execute a transition on objects.
|`status_read`                 |Read the status catalog of a class.
|`status_create`               |Create a status.
|`status_update`               |Edit a status (name, category, description).
|`status_copy`                 |Copy a status.
|`status_delete`               |Delete a non-referenced status.
|`status_usage_read`           |Read the usage proof of a status.

These permissions are bundled into typical roles in policies:

|Policy                      |Description                        |Included Permissions
|----------------------------|-----------------------------------|------------------------------
|`workflow_admin_policy`     |Full administration.               |all `workflow_*`, `transition_execute`, `status_*`
|`workflow_publisher_policy` |Release/lifecycle control.         |`workflow_read`, `workflow_validate`, `workflow_publish`, `workflow_archive`, `workflow_restore`, `workflow_versions_read`
|`workflow_edit_policy`      |Model maintenance without release. |`workflow_read`, `workflow_update`, `workflow_validate`, `workflow_copy`, `workflow_versions_read`
|`workflow_view_policy`      |Read-only permissions.             |`workflow_read`, `workflow_versions_read`
|`workflow_importer_policy`  |Import external definitions.       |`workflow_import`
|`workflow_exporter_policy`  |Export definitions/versions.       |`workflow_export`
|`status_admin_policy`       |Maintain status catalog.           |`status_*`

## Conclusion

A workflow in **KleeneStar** is a server-side controlled state model for the objects of a class. States, transitions, guards, validators and post functions form the business logic and are linked to objects through a field of type `Workflow`. A workflow is active or archived; its graph is changed in a shared draft and takes effect when it is published.

At its center is the `WorkflowManager`, which stores the workflows, judges and runs the transitions, and announces changes through its events. The designer and the REST API serve the same operations.

Planned beyond the present state are versions of a workflow that can be compared and restored, grants on single transitions, the simulation of a transition, and the import and export of single workflows.
