![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Workspace Template Concept

An empty workspace is one click away and worth almost nothing. What takes an afternoon is the decision underneath it: that a service desk needs a ticket, an incident, a service request, a problem, a change, a knowledge base and an announcement channel — and that three of those are the ones customers file. A workspace is not a name and a key. It is a set of classes, and choosing them one at a time afterwards is exactly the work somebody has already done elsewhere.
**KleeneStar** therefore lets a workspace be created from a **template**: a description of what a workspace is for and which classes it starts with. Templates are not rows in a table. They are **classes in a plugin**, discovered at runtime, and that is the whole point of the design.

Workspace templates bundle:
- A description of one shape of workspace — what it is for, what it is called, the key it proposes, the categories it belongs under.
- The classes a workspace created from it starts with, each with its object kind, its portal visibility and its access - and its structure: fields, forms, priorities, lifecycle, calendars and service-level agreements.
- Discovery from the installed plugins, so the catalogue is exactly as long as the installation says.
- A creation wizard that asks for the shape first and the paperwork second.

## Why Code, not Data

A template could have been an entity: a row an administrator edits, with child rows for its classes. It is not, and the reason is what a template *is*.
A template is knowledge about a domain, written down once and true for every installation that shares that domain. Kept as data it would have to be seeded into every new database, migrated whenever its shape changed, and held in step with each deployment by hand — and the first administrator to edit a seeded row would leave the installation permanently unable to take the improved version. Kept as code it is versioned, installable and removable by the same mechanism as everything else a plugin brings, and an installation that wants its own shapes ships its own plugin instead of editing somebody else's rows.
It follows that templates are **read-only at runtime**. What an administrator changes is the workspace a template produced, never the template. The two part company at the moment of creation and never meet again: nothing links a workspace back to the template it came from, because a workspace that drifted from its template is not wrong, it is finished.

|                   |Template as data                        |Template as code
|-------------------|----------------------------------------|--------------------------------------------
|Lives in           |the installation's database             |a plugin assembly
|Arrives by         |seeding                                 |installing the plugin
|Changes by         |editing a row                           |shipping a version
|Removed by         |deleting rows, everywhere, by hand      |uninstalling the plugin
|Editable in the UI |yes — and then unable to take an update |no
|Own shapes by      |editing the shipped rows                |shipping a plugin beside them

## The Manager

`WorkspaceTemplateManager` holds WebExpress's `PluginTypeCatalog` (`WebExpress.WebCore/docs/plugin-type-catalog.md`) as a field:

- a template is a **`public sealed`** class implementing `IWorkspaceTemplate` with a public parameterless constructor; a type that misses the convention is skipped silently, one whose constructor throws or whose key is blank is logged and skipped;
- the catalog follows the **plugin manager**: it collects the plugins already loaded and those that arrive later, and a plugin that goes away takes only the keys it still provides;
- a factory builds one `IWorkspaceTemplateContext` per type, naming the plugin and the type; the key is `IWorkspaceTemplate.Key`, compared without case, and the latest offer of a key is in use;
- the manager logs every template it takes into use and raises `AddWorkspaceTemplate` / `RemoveWorkspaceTemplate` from the catalog's events;
- `Register(template)` adds a template that is no plugin type (a test's stand-in).

**Discovery is by interface, not by attribute.** A template has nothing to declare beyond being one.
**A template is not bound to an application.** A workspace is the installation's, so the catalog is bound per plugin, not per application.

## Applying a Template

Setting the workspace up is the manager's job (`Apply`) rather than the caller's, because it is the same act wherever it is triggered from — the wizard today, an import or a scripted setup tomorrow.

It is **five** steps, not one. A workspace that arrived with its classes and nothing else still had to be assembled by hand — both overviews an empty tab strip, no page saying what the place is for, an empty timeline — which is the afternoon the templates exist to save in the first place. So applying a template produces:

|Step |What is created                                                             |Skipped when
|-----|----------------------------------------------------------------------------|-------------------------------------
|1    |the **classes** the template names, each with its **structure** (see below) |the workspace already carries the name
|2    |the starting **views** of the issue and asset overviews                     |the kind already carries a tab of that name
|3    |the **home page**, the workspace's dedicated document (`EnsureHome`)        |the workspace already has its home page
|4    |the **opening post**, a blog entry                                          |the workspace already holds a post
|5    |the **default permissions** (`WorkspacePermissionDefaults`)                 |the workspace already carries any grant

The order is the order of dependence. Everything is created **after** the workspace, because it all belongs to it: there is nothing to attach any of it to until it exists. A workspace stored while its setup failed is one an administrator can finish by hand; the other order would leave classes belonging to nothing. For the same reason a step that fails does not stop the ones after it.

The two overviews keep separate tab sets, so the same layout exists once for issues and once for assets:

|Overview |Views created                  |Left to the user
|---------|-------------------------------|--------------------------------
|Issues   |curated list, dashboard, Scrum |table, list, Kanban, Gantt, scheduler
|Assets   |curated list, dashboard        |table, list, Kanban

Each leads with its own curated list, because the tab strip has **no built-in first entry** — everything in it comes from the persisted views, so whichever view is ordered first is what the overview opens on.
It is a *starting* set, not the catalogue. The seeded workspaces carry every layout, and handing a new workspace all of them turned out to be the wrong default: a table and a list of the same rows, beside a board nobody asked for, is six tabs to read before the first item exists. What is created is somewhere to land, the shape of the work, and — for issues — the Scrum view. Everything else is one click away in the tab strip's own template picker, and is left to whoever decides they want it. Assets get no Scrum view at all: the asset overview embeds no Scrum template, so the type is neither offered nor resolvable there.
The opening post needs a blog class. `Apply` uses a blog class the workspace has; otherwise it creates the class `News`. The home page needs a document class rendered as prose; `EnsureHome` uses the first such class of the workspace (the knowledge base, if the template declares one) and otherwise creates the class `Page`.
The home page is a **dedicated document** referenced by `Workspace.HomeId` and created by `IWorkspaceManager.EnsureHome`. It is not part of the page tree, has no detail page (its address redirects to the document overview), takes no comments, and is edited on the document overview by callers with write permission on it (*Edit home page*). `EnsureHome` runs for a workspace created from a template, for a plain or copied create through `/api/1/workspaces`, and at start for every workspace without a home page. A referenced document with a parent, children or comments is not adopted; it stays a page of the tree, and a new home page is created. No object can be created or moved below the home page.

**The template declares the content** (`IWorkspaceTemplate.Home`, type `WorkspaceTemplateHome`): a lead stating the purpose of the workspace, and sections, each with a heading, an optional paragraph and a list of points or numbered steps. `WorkspaceTemplateContent.HomeBody` renders the banner, the workspace description, the lead, the sections, the list of the workspace's classes and a footer; the generic first steps are rendered only when the template declares no sections. The shipped templates declare their home pages in `KleeneStar.Templates` with `WorkspaceTemplateBase.HomePage`, `Section` and `Steps`, in English, shipped as derived keys like every other template text. The seeded demo workspaces receive the same content in English (`DemoSeeder.Homes.cs` (plugin `KleeneStar.Seeder`)).
What the pages say is written by `WorkspaceTemplateContent` as the prose editor's own document (`WebControl/ProseDocument`, no markup), and it is written **once, at creation**, in the language of whoever created the workspace rather than the installation's default: the person filling in the wizard is reading it in one particular language, and an author is going to rewrite the page anyway. A page that silently changed language under an author who had edited it would be worse than one written in the wrong one. Both carry a banner drawn from the product's own mark in the workspace's accent colour. The page stores only its relative address, `/kleenestar/api/1/workspaces/banner?workspace=<id>&caption=<text>` (`WWW/Api/_1_/Workspaces/Banner`, 404 for a workspace the reader may not read), and the drawing follows the workspace's key and colour. It used to be an inline `data:` SVG; since WebExpress 2026-10-29 the reading view cleans stored markup with the editor's url policy (http(s) or relative only), which left those pages with a broken image - pages created before then still carry one.
The class descriptions are written the same way. A template names them as i18n keys - a template is code, and code speaks every language of the installation - but a class is data: its description is read in the class table, edited in the class dialog and shown on every surface that lists classes, and none of those translates a stored string. Stored as a key, the description stayed `kleenestar.templates:template.servicedesk.class.ticket` everywhere but in the opening post, which happened to pass it through the translator. `Apply` therefore resolves each key once, in the creator's language, and the class carries a sentence (`WorkspaceTemplateManager.Describe`). A description that is not a key comes back unchanged, so a template may name free text as well.
The permissions come **last**, so everything above is set up while the workspace is still the creator's alone to shape, and they describe the finished workspace: the installation's administrators (`Group.AdministratorsId`) get `workspace_admin_policy`, every signed-in account (the built-in group `Group.AuthenticatedId`) gets `workspace_edit_policy`, and nothing is granted to the built-in `Group.AnonymousId` - which is what shuts a visitor who is not signed in out once the workspace is administered. Only the administrators see the class pages; the creator does too only if they are one of them. A workspace that already carries a grant keeps what its administrators chose. The demo workspaces the seeder writes start with the same grants; see *Permissions Model* in [kleenestar.workspace.md](kleenestar.workspace.md).
Applying a template twice adds what is missing rather than a second set of everything, per the table above — so a retried create, or a template applied to a workspace somebody had already set up by hand, does the useful thing instead of the destructive one.
An unknown template key creates nothing and raises nothing. That is the ordinary answer for a workspace whose template has since been uninstalled, and for every caller of the REST API that is not the wizard. A workspace created **without** a template gets none of this either: the empty-workspace card means an empty workspace.

## The Structure of a Class

A class name is not a class. An incident needs the lifecycle it moves through, the scale it is ranked on, the fields somebody fills in, the forms it is filed and read through, and - because somebody is waiting for it - the hours its clock runs in and the promises that clock measures. A workspace whose classes arrived as bare names had every one of those built by hand afterwards, which is the afternoon again. So a template declares the **structure** of each class beside it, and `Apply` writes it into the class it creates:

|Part        |Declared as                 |Written as
|------------|----------------------------|--------------------------------------------------------------
|priorities  |`WorkspaceTemplatePriority` |the class's scale, in the declared order
|lifecycle   |`WorkspaceTemplateWorkflow` |the states (with their status category), the workflow placing them - the first state starts it, the marked ones end it - and the transitions between them
|fields      |`WorkspaceTemplateField`    |the fields; the workflow field is bound to that workflow, `Unique` refuses a value another object of the class has
|forms       |derived from the fields     |the create, edit and view forms, a tab per declared tab; a portal-visible class also gets a self-service form of its portal fields, flagged as the portal's request template
|calendars   |`WorkspaceTemplateCalendar` |the working hours (every weekday written, the unworked ones disabled) and holidays
|agreements  |`WorkspaceTemplateSla`      |the SLA policies with their targets, scope rules and escalation levels, each running in the calendar it names or the class's default one

The order is again the order of dependence: states before the workflow that places them, the workflow before the field bound to it, fields before the forms that reference them, calendars before the agreements that run in them. The parts refer to each other **by the name the template declared** - a transition's two states, an agreement's calendar and pause states - because nothing has an id before the workspace exists. A reference that names nothing is dropped rather than stored dangling.
Three rules keep it from doing damage:

- **Only a class this application created gets a structure.** A class the workspace already carried is left as its administrator shaped it; a second priority scale or lifecycle beside theirs would be the destructive kind of help.
- **The standard forms are filled, not added.** Every class is born with an empty create, edit and view form (`ModelHub.Add(Class)`), and every surface resolves a form by its type and takes the first it finds. A second set beside the empty one would render, or not, depending on order.
- **One act, one announcement.** Each manager announces what it adds, and a service desk is well over a hundred records. The structure is written inside `CoreHub.BeginSilentNotifications()`: the classes are still announced, the manager events still fire, and the audit log still records every record - only the per-record toast and notification-center entry are withheld.

**The core decides nothing about what a class should have.** It writes what is declared, and a class that declares nothing gets nothing - which is right for a prose class, whose body is written in the editor and which has no fields. The defaults per object type are the templates' business, see below.

### Everything is written in the creator's language

Names are resolved as well as descriptions: a state, a priority, a field, an option value, a tab, a calendar, a holiday, an agreement, a target and an escalation role. Each is data once written - a workflow field stores the state's name, a priority field the priority's - but it is written **once**, at creation, and never read back as a key, so a German workspace gets German states and keeps them whatever language its readers use later. That is the same choice the two pages and the class descriptions make.
Because the parts refer to each other by the declared name, the references are matched **before** anything is translated, and what an agreement stores as its pause states is the translated name of the state it meant (`SlaClock.IsPaused` compares stored names). A **class name** is taken as declared by the shipped templates; a template that gives the i18n key of one gets it translated the same way (*Device inventory* of the optional plugin `KleeneStar.Inventory` does), and the key of a request type in the portal then follows the translated name. Never translated is a field named after a system attribute of the object (`Description`), because that name is what binds its answer to the object rather than to a value row.

### The shipped templates

The `KleeneStar.Templates` plugin declares, per template, classes that belong to its domain and the structure that goes with them:

|Template                 |Classes, and what their structure follows
|-------------------------|-------------------------------------------------------------------------------------------------
|Service Desk             |**ITIL 4**: ticket (single point of contact, triage), incident (impact × urgency, P1-P5, major incident, resolution code, on-hold pause, P1/P2 on the 24/7 calendar), service request (catalog item, approval, fulfilment), problem (root cause, workaround, known error), change (standard / normal / emergency, assessment, authorization, schedule, implementation, review), knowledge, announcements
|Software Development     |agile task, defect lifecycle with severity and reproduction steps, sprint, repository, pipeline, specification (form-rendered review cycle), documentation, release notes
|Configuration Database   |**ITIL service configuration management**: configuration item (asset lifecycle, business criticality), typed relationship, change request, vulnerability (remediation deadline by severity), compliance control, policy, approval
|Finance                  |budget cycle, invoice processing, cost center, contract, forecast, monetary approval
|Human Resources          |employee lifecycle, organization unit, position (recruiting), onboarding (ready before the first day), absence request, training
|Product Management       |feature (RICE, MoSCoW), requirement, roadmap (now / next / later), release plan, use case, stakeholder map
|Procurement              |purchase-to-pay: supplier qualification, tender, purchase order, goods receipt, invoice with three-way match, contract

**The defaults per object type live in the plugin** (`TemplateStructure.Resolve`), because deciding what a class has is the templates' job, not the core's. Whatever a template leaves open (`null`) is taken from the kind; an empty list means "none" and is kept:

|Kind                        |Fields                                                    |Priorities    |Lifecycle        |Calendars / SLA
|----------------------------|----------------------------------------------------------|--------------|-----------------|------------------------------
|issue                       |description, status, priority, assignee, due date, labels |general scale |standard         |business hours, one standard agreement pausing in every waiting state
|asset                       |description, status, criticality, owner, location, labels |general scale |asset lifecycle  |none - an asset keeps no service clock
|document rendered as a form |status, priority, owner, version, next review, labels     |general scale |review cycle     |none
|prose (document, blog)      |none                                                      |none          |none             |none

A template names only what is particular to a class: its fields are **merged** into the kind's base fields (a declared field of the same name takes the base field's place), the status field exists exactly when there is a lifecycle, and the priority field exactly when there is a scale. An agreement whose target measures an approval names its pause states itself - the default would stop its clock in the very state the approval is awaited in, and a test holds that.
The templates are **written in English and shipped as keys**. Hundreds of names and sentences written as keys would be unreviewable, and written as English they would give a German service desk English states. `TemplateText.Key` derives the key from the text, gettext-style (`kleenestar.templates:text.in_progress`; a long sentence keeps its first words and a hash), as the last step of `TemplateStructure.Resolve`. The plugin's English language file carries the text as its own translation and the German one the translation; the tests hold code and English file in step, require both files to carry every key, and refuse two different texts folding into one key and two names of one class translating to the same word.

The scope rules a template declares decide which agreement an object is held to (`SlaScope`, see [SLA management](kleenestar.sla.md)): an incident of priority P1 shows the P1 agreement only. Priority and tag rules are evaluated; the other rule types restrict nothing until objects carry the attribute they name.

## The Creation Wizard

The "new workspace" dialog is a two-step wizard, in the same shape as the object wizard:

1. **Template** — the templates as cards, each stating what the workspace is for and which classes it starts with, searchable by name and description. The card projects the template's suggested key into the next step, which is the one field nobody has an opinion about until they have had to invent one.
2. **Details** — the name, the key, the categories, the description, who may see it.

The steps are in that order because the first is the decision and the second is paperwork.

The step always carries an **empty workspace** card besides whatever the plugins offer, and that card is visible whatever the search says. A workspace set up by hand has to stay one click away, and on an installation with no template plugin it is the only way through.

### The required fields are actually required

The name and the key are marked required, and for a long time nothing checked either of them: a workspace could be created with no name at all, and it was then a row no list could address. Three things were wrong at once, and all three are fixed:

- **The form did not ask.** `ControlDataFormItemInputUnique` takes a `Required` resolver and the form renderer paints the asterisk from it, but the resolver never reached the DOM — the control rendered a bare host div and its client controller built the real `<input>` afterwards with neither `required` nor the framework's own `data-wx-required`, so the validator passed an empty value. **Fixed in WebExpress**: the control now emits `data-required` on the host and `webexpress.webapp.input.unique.js` carries it onto the input as `data-wx-required`, the way the tile control always did. KleeneStar carried a page-wide script for this between 2026-09-04 and the framework fix; it is gone.
- **The endpoint did not check.** `RestApiCrud` reads the entity's `Validate…` attributes, and it reads them per field the payload carries — a field the payload omits is not checked, which is right for an update and wrong for a create. `Workspace.Name` carried no attribute at all. It has `[ValidateRequired]` now, and `/api/1/workspaces` demands both fields on a create whether the payload mentions them or not, and refuses a key or a name another workspace already holds.
- **The advice contradicted the product.** `/api/1/workspaces/uniquekey` matched lower case only, so it reported the wizard's own suggested key — `SD`, `DEV` — as unavailable. It now matches the shape the create endpoint enforces.

## Where the Pieces Live

|Concern                         |Where
|--------------------------------|--------------------------------------------------
|What a template is              |`IWorkspaceTemplate`, `WorkspaceTemplateClass` (`KleeneStar.Core/WebWorkspaceTemplate`)
|What a class's structure is     |`WorkspaceTemplateField`, `…Priority`, `…Workflow` / `…Status` / `…Transition`, `…Calendar`, `…Sla`
|Writing the structure           |`WorkspaceTemplateStructure` (called by `WorkspaceTemplateManager.ApplyClasses`)
|Silencing the per-record toasts |`CoreHub.BeginSilentNotifications`
|One registration                |`IWorkspaceTemplateContext`
|Discovery and application       |`IWorkspaceTemplateManager` / `WorkspaceTemplateManager`
|Adding classes to a workspace in use |`IWorkspaceTemplateManager.AddClasses`: the same descriptors, without views, pages and permissions; a name that is taken is left alone
|What an application produced    |`WorkspaceTemplateResult`
|What the two pages say          |`WorkspaceTemplateContent`
|The wizard                      |`WorkspaceAddFormFragment`
|Applying on create              |`/api/1/workspaces` — `ApplyTemplate` in its `Create`
|Refusing a nameless workspace   |`/api/1/workspaces` — `Validate`
|The templates shipped           |the `KleeneStar.Templates` plugin
|The defaults per object type    |`TemplateStructure` (plugin)
|Structures shared by templates  |`SharedStructures` (plugin): ITIL change, approval, invoice, contract
|English text → key              |`TemplateText` (plugin), language files `Internationalization/de`, `en`

## Writing a Template

Implement the interface in a public, non-abstract class with a parameterless constructor. Nothing is registered; the manager finds it in the plugin's assembly:

```csharp
public sealed class ResearchTemplate : IWorkspaceTemplate
{
    public string Key => "acme.templates.research";
    public string Name => "acme.templates:template.research.name";
    public string Description => "acme.templates:template.research.description";
    public IIcon Icon => ImageIcon.FromString("/kleenestar/assets/icons/task.svg");
    public string SuggestedKey => "RES";
    public IEnumerable<string> Categories => ["Engineering"];
    public int Order => 100;

    public IEnumerable<WorkspaceTemplateClass> Classes =>
    [
        new() { Name = "Study",   Description = "…", Icon = "…", Kind = ObjectKind.Issue },
        new() { Name = "Dataset", Description = "…", Icon = "…", Kind = ObjectKind.Asset }
    ];
}
```

The key is stable and outlives renames of the class; the name and description are i18n keys, and so are the class descriptions - resolved once when the workspace is created, see above. A class name is usually written out, because it is data an administrator renames rather than a caption of the product; it may be an i18n key as well, resolved at the same moment.
The structure is declared on the same `WorkspaceTemplateClass` (`Fields`, `Priorities`, `Workflow`, `Calendars`, `Slas`), every text in it an i18n key or free text. The core adds nothing to it, so a plugin that wants defaults per kind supplies them itself - or derives from the shipped plugin's `WorkspaceTemplateBase`, whose `Class(...)` takes the parts that differ and fills the rest from `TemplateStructure`.
A plugin has to declare an application — the framework refuses one that belongs to nothing — so a template-only plugin names the application it extends rather than defining one of its own.

## Related Concepts

- [Workspaces](kleenestar.workspace.md) — what a template creates.
- [Classes](kleenestar.class.md) — what a template fills it with.

## Processes

A template also brings the processes its domain runs on (`WorkspaceTemplateProcesses`, step 6 of `Apply`, after the structure they refer to):

- **Approval policies** per class (`WorkspaceTemplateClass.Approvals`, `WorkspaceTemplateApproval`): steps in the policy syntax, request / approved / rejected state named as the class's workflow declares them and matched after translation; `DecisiveFields` names the fields whose change takes the approval back.
- **Automation rules** (`IWorkspaceTemplate.Automations`, `WorkspaceTemplateAutomation`, a default member - a template without rules declares nothing): class by name, trigger, parameter, condition, actions.

Three placeholders bridge the template and the installation: `{creator}` becomes the user name of whoever creates the workspace - the one approver a new workspace is sure to have, to be replaced by the real change authority or group - `{field:name}` the name of a field as WQL calls it, for the condition of a step, and `{namespace:key}` the translated text, so step names and the comments a rule writes arrive in the creator's language. Rules act as the creator; without one they are stored disabled and policies are skipped (nobody could approve). Everything passes the same validation as a hand-written policy or rule; what fails is skipped and logged (`WorkspaceTemplateResult.Processes.Skipped`), and applying a template again adds nothing twice.

The shipped templates use it:

|Template             |Approvals                                                         |Rules
|---------------------|------------------------------------------------------------------|------------------------------------------------
|Service Desk         |*Change authorization* (Authorization → Scheduled / Rejected); *Release go-live* on the new **Release** class (Go-live approval → Deployment / back to Build) |escalate incidents at risk (`sla.atrisk`) and notify the assignee; note missed targets (`sla.breached`); acknowledge new service requests
|Finance              |*Payment approval* of invoices (Approval → Approved for Payment / Rejected) |-
|Procurement          |*Order approval* of purchase orders (Approval → Approved / Draft): purchasing, and the budget head from 2,500 net on; repeated when supplier, quantity, price, tax rate, amount, currency, cost center or budget item change |-
|Software Development |-                                                                 |note failed pipelines and deployments reported by GitLab, Jenkins or Automic (`integration.received`)

The Service Desk's **Release** class (ITIL release management) runs Planned → Build → Test → Go-live approval → Deployment → Deployed, with Rolled back and Cancelled, and carries version, release type, planned date and rollback plan.
