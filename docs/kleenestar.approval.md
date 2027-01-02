![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Approvals

Changes, releases, access requests and purchases need a decision before they go on - often by several people, in a fixed order, depending on what is asked. **Approval policies** describe that process per class; **approvals** are its instances on objects, and their **decisions** are the audit trail.

## Policies

`ApprovalPolicy` (workspace, class, unique name, steps, state, `AccessModifier`, `AllowSelfApproval`, `RequestStatusId`, `ApprovedStatusId`, `RejectedStatusId`, `DecisiveFieldIds`). The steps are lines, passed in order:

```
<name>: <any | all | n of> <approvers> [else <reviewers>] [if <WQL>] [within <hours>h]
```

|Part      |Meaning
|----------|--------------------------------------------------------------
|`any`     |one approver decides the step
|`all`     |every named account, and one member of every named group
|`n of`    |`n` distinct approvers
|approvers |user names, e-mail addresses, `group:<name>`, `@<source>`; comma-separated
|`else`    |who decides when a source determines nobody; required with a source, and a part of a name without one
|`if`      |the step applies only to objects the WQL condition matches when the approval is requested (conditional approvals); a step that does not apply is passed over, and with none left the approval is approved at once
|`within`  |the step is overdue after so many hours (`approval.overdue`)

```
Change manager: any group:Change Managers within 24h
Change advisory board: 2 of group:CAB if Summary ~ "database" within 72h
Line manager: any @supervisor else group:HR within 48h
Budget head: any group:Budget if "Net Amount" is null or "Net Amount" >= 2500
```

**Approvers determined when asked** (`WebApproval/IApproverSource`, catalog `IApproverSourceManager`; a plugin adds its own). `@<key>` names a source instead of a person; whom it finds is frozen with the approval like every other approver. The core ships `@supervisor`, the line manager of the applicant - whoever created the object, else whoever requests the approval. A source never guesses: when nobody can be determined beyond doubt, or only the applicant, who must not decide, the step goes to its reviewers (`ApprovalStep.Review`), and the approval says why in the reader's language. A step with a source but without `else` is refused when the policy is saved.

**The employee directory** (`WebIdentity/EmployeeDirectory`, *Settings → Employees*, administrators of the installation) is where `@supervisor` looks: a class of ordinary objects, with one field for the account of the employee and one for the line manager. It is chosen, never found by name, since whoever edits those objects decides who approves for others. An account belongs to exactly one record - the template *Human resources* marks its field *Account* as unique -, and an account without a record, with two, without a manager, or with an inactive one goes to the reviewers. Archived records and those in an end state do not count. The two fields may be inherited from a base class that other classes share; only the records of the chosen class count, and those of classes derived from it in the same workspace. A class derived from it in another workspace does not, since whoever may create one there would decide who approves for others.

**Decisive fields.** A policy names the fields an approval stands for (`DecisiveFieldIds`, step *Workflow* of the wizard). When one of them changes afterwards, the approval is requested again: a pending one without a decision is resolved anew, one with decisions is withdrawn, and an approved object goes back to the request state where the workflow knows a way, else it is asked for where it stands. The changer is the new requester, and `Approval.Outcome` names the fields. Numbers are compared as numbers (`899` and `899.00` are the same amount), everything else as it is written. Objects in an end state are corrected without that.

**Inheritance** (`WebApproval/ApprovalInheritance`). Policies are inherited along the workspace chain like classes, as far as `AccessModifier` reaches: `Private` (the default) not at all, `Protected` and `Internal` where the two workspaces share a tenant, `Public` everywhere down the chain. An inherited policy covers the classes derived from its class; a private one its own class only. The states are found in the workflow of the derived class **by name**; without a match nothing is requested, and a decided object stays where it is (`Approval.Outcome`). A policy of the same name in the derived workspace takes the inherited one's place for the objects it applies to; a disabled one switches it off there. Inherited policies are listed in the derived workspace with their origin and changed in their own. `IApprovalManager.GetReachingPolicies(workspace)` lists them, `GetPoliciesFor(object)` answers which apply; `GetPolicies` reads a workspace's own.

A policy is validated in full on saving (`IApprovalManager.Validate`): readable lines, known approvers, valid WQL, a quorum that named accounts can reach, states of the class's workflow, and a request state that is not an end state of the approval.

**Templates** (`WebApproval/ApprovalTemplates`): *CAB* (change manager, then 2 of CAB), *E-CAB* (one E-CAB member within 4 h), *Four-eyes*. They fill the policy wizard (`ApprovalPolicies/{workspacekey}/Templates/cab`); the groups they name have to exist.

## Approvals

An approval is requested

- by the workflow: the object reaches the policy's request state (`ApprovalManager.Connect` on `TransitionExecuted`; the actor is the requester), or is created in it because the workflow starts there,
- by hand: *Request approval* on the object (needs the right to change it),
- by a rule: automation action `approval <policy>`.

A pending approval under the same policy is not requested twice. The steps are **resolved and frozen** (`Approval.Steps`, JSON): approvers to ids, conditions against the object - a later change to the policy does not change a running or a decided approval, and the record outlives the policy.

**Deciding.** Only an approver of the current step decides, once per step (unique `(Approval, Step, Identity)`); a rejection needs a reason and ends the approval; the requester does not decide unless the policy allows it (separation of duties). Two approvers deciding at once cannot both complete a step: `Approval.Version` is a concurrency token, and the later decision is taken again on the new state. Every decision is kept with approver, time and reason (`ApprovalDecision`) and recorded in the audit log (category `Workflow`), as are request and outcome.

**Outcome.** Approved or rejected, the object is moved to the policy's approved or rejected state, on behalf of the last decider; a move the workflow refuses is kept in `Approval.Outcome` and shown on the card. The requester is notified. The requester or a workspace administrator can withdraw a pending approval. It is withdrawn by itself when the object leaves the request state for any other than the approved one: left open, it would be decided about something nobody asks for anymore, and whoever submits the object next would not count as its requester.

**Gate.** The workflow validator `approval.granted` lets a transition pass only when the object's latest (not withdrawn) approval is approved - for processes where a person moves the object after the approval. Asking a policy again takes its approval back until it approves again: neither withdrawing the new request nor the approval of another policy brings the former one back (`ModelHub.IsApproved`, the one rule for the validator and WQL).

**Notifications and escalation.** The approvers of a step get a notification when it begins (group members included, the requester excluded). Rules react to `approval.requested` (parameter: policy), `approval.completed` (`approved`, `rejected`, `cancelled`, or the policy) and `approval.overdue` (the step or the policy; raised once per step by the automation worker) - e.g. `escalate` or `notify` an overdue CAB.

## Surfaces

- **Overview** `/approvalpolicies/{workspacekey}` (workspace cog → *Approvals*, area `approvalpolicies` = workspace administration), two tabs, each a view of search, table, list with detail and pager with its filters in the sidebar (`WebApproval/ApprovalView`): *Policies*, and *Approvals* (`…/approvals`), the approvals of the workspace's objects the reader may read, filtered by state, overdue or awaiting the reader. The templates are offered in the menu of the *New policy* button only.
- **Policy** `…/policies/{id}` with `edit`, `delete` and `preview` (the detail beside the list): class, states, steps with approvers, latest approvals (`WebApproval/ApprovalSheet`).
- **Wizard** (`WebApproval/ApprovalPolicyWizard`; `…/add`, `…/templates/{key}`, `…/edit`): policy, steps, workflow. The steps are edited as blocks; `ApprovalBlocks` reads the text as a tree and writes it back. **The text stays canonical**: a comment or a line that does not read stays a text block, so opening a policy never changes it. Steps stand at the top and approvers within a step only (`Accepts` of the block editor and of the branch, set in `ApprovalBlocks.Configure`). Accounts are offered with their picture or initials, groups with the group symbol (`Icon` of the option). The states offered follow the chosen class.
- **Approval** `/approvals/{id}` with `decide`, `cancel` and `preview`: the course of the steps with every decision; `/approvalrequest/{objectkey}` requests one.
- **Quick filter** *Pending approvals* on the issue and asset overviews, their boards, plans and sprints and on insights (`ObjectKindQuickfilter.PendingApprovalId`, `IApprovalManager.GetObjectIds`): the objects with a pending approval, whoever has to decide it. It combines with the other chips, for example *Assigned to me*.
- **WQL** over objects (`WebQuickfilter/WqlApproval`), everywhere WQL is written - advanced search, saved searches, insights, own quick filters, widgets, rules. Each predicate takes the name of a policy as an optional argument, `approvalPending("CAB")`, and is negated by `not`:

|Predicate              |Holds for an object
|-----------------------|--------------------------------------------------------------
|`approvalPending()`    |with a pending approval, whoever has to decide it
|`approvalAwaitingMe()` |with a pending approval whose step the acting account may decide; nobody acting, for none
|`approvalOverdue()`    |with a pending approval whose step took longer than it may
|`approvalApproved()`   |that count as approved for the validator `approval.granted`: the latest approval, withdrawn ones aside, is approved, and no policy that had approved was asked again since
|`approvalRejected()`   |whose latest approval, withdrawn ones aside, is rejected
|`approvalCancelled()`  |whose latest approval was withdrawn

- **Object card** (issues/assets: properties; documents/blogs: in the dock at the foot of the page, above the comments, folded unless the caller has to decide): the latest approvals with state, awaited step and deadline, and *Decide* / *Withdraw* / *Request approval* as the caller may.
- Every form is a `ControlDataForm` or a wizard opened in a modal; its endpoint answers the load (`?mode`) and returns the `uri` to go on to. Addresses of pages carry no query.
- **Problems** are checked in English and told in the reader's language by `ApprovalProblemText`; a new problem text needs its pattern there and keys in en and de (`UnitTestApprovalManager`).
- **REST** `/api/1/approvals` (`GET ?object=KEY`, `POST {object, policy, reason}`), `/api/1/approvals/decide {approval, verdict, reason}`, `/api/1/approvals/cancel {approval}`, `/api/1/approvalpolicies/{workspacekey}[/delete]` (steps as text in `steps` or as the editor's tree in `flow`; on a change, steps and states left out stay), and the views' `/table`, `/list`, `/wql`, `/approvaltable`, `/approvallist`, `/approvalwql`. An approval is reached through its object: whoever cannot read the object gets `404`. JSON and form posts are both accepted.

## The page of one approval

Workspace administrators get a button back to the approvals of the workspace and the sidebar of that list:
the filters, which open the list filtered, and the policies. Everybody else gets a button back to the object
and keeps the links to the object kinds, because the list is not theirs to open.
