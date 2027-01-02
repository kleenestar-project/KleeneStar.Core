using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// The wizard an approval policy is created and changed in: what it is called and what it
    /// approves, who approves in which steps, and what the workflow does around it.
    /// </summary>
    /// <remarks>
    /// It loads and saves through <c>/api/1/approvalpolicies/{workspacekey}</c>, which answers
    /// the steps as the tree of the step editor (<see cref="ApprovalBlocks"/>) and writes the
    /// tree it receives as text. The states offered follow the class chosen on the first page.
    /// </remarks>
    internal static class ApprovalPolicyWizard
    {
        private const string Prefix = "kleenestar.core:approval.wizard";

        /// <summary>
        /// Builds the wizard.
        /// </summary>
        /// <param name="workspace">The workspace the policy belongs to.</param>
        /// <param name="policy">The policy to change, or <see langword="null"/> for a new one.</param>
        /// <param name="template">The template a new policy starts from, or <see langword="null"/>.</param>
        /// <returns>The wizard.</returns>
        public static ControlDataWizard Build(Workspace workspace, ApprovalPolicy policy, ApprovalTemplate template)
        {
            var api = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(new WorkspaceKeyParameter(workspace.Key))?.ToString();
            var service = policy is null && template is not null ? $"{api}?template={template.Key}" : api;
            var classes = CoreHub.ClassManager
                .GetClasses(new Query<Class>().WhereEquals(x => x.WorkspaceId, workspace.Id))
                .Where(x => x.State == ClassState.Active || x.Id == policy?.ClassId)
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            var wizard = new ControlDataWizard("approval-policy-wizard")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(service),
                ItemId = _ => policy?.Id.ToString(),
                Mode = _ => policy is null ? TypeRestFormMode.Add : TypeRestFormMode.Edit,
                Method = _ => RequestMethod.POST,
                FinishLabel = _ => policy is null ? $"{Prefix}.finish.add" : $"{Prefix}.finish.edit",
                FinishIcon = _ => policy is null ? new IconPlus() : new IconSave(),
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            wizard.Add(PolicyPage(policy, template, classes), StepsPage(classes), WorkflowPage(classes));

            return wizard;
        }

        /// <summary>
        /// Creates the page that names the policy, chooses its class and says whether it is used.
        /// </summary>
        /// <param name="policy">The policy to change, or <see langword="null"/> for a new one.</param>
        /// <param name="template">The template a new policy starts from, or <see langword="null"/>.</param>
        /// <param name="classes">The classes offered.</param>
        /// <returns>The page.</returns>
        private static ControlDataWizardPage PolicyPage(ApprovalPolicy policy, ApprovalTemplate template, List<Class> classes)
        {
            var page = new ControlDataWizardPage("policy")
            {
                Title = _ => $"{Prefix}.policy.title",
                Subtitle = _ => $"{Prefix}.policy.subtitle",
                SummarySource = _ => "name"
            };

            page.Add(new PresetHiddenInput("approval-policy-id") { Name = _ => "id", Value = _ => policy?.Id.ToString() ?? string.Empty });

            if (template is not null)
            {
                page.Add(new ControlFormItemStaticText() { Label = _ => template.Label, Text = _ => template.Description });
            }

            var @class = new ControlFormItemInputSelection("approval-policy-class")
            {
                Name = _ => "classId",
                Label = _ => "kleenestar.core:approval.policy.class",
                Placeholder = _ => $"{Prefix}.policy.class.placeholder",
                Help = _ => $"{Prefix}.policy.class.help",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var item in classes)
            {
                var name = item.Name;
                var image = item.Icon?.Uri;

                @class.Add(new ControlFormItemInputSelectionItem(item.Id.ToString())
                {
                    Text = _ => name,
                    Image = _ => image,
                    Icon = _ => image is null ? new IconClass() : null
                });
            }

            var state = new ControlFormItemInputSelection("approval-policy-state")
            {
                Name = _ => "state",
                Label = _ => "kleenestar.core:approval.policy.state",
                Help = _ => $"{Prefix}.policy.state.help",
                Required = _ => true,
                StickySelection = _ => true
            };

            state.Add
            (
                new ControlFormItemInputSelectionItem("active") { Text = _ => "kleenestar.core:approval.policy.state.active", Icon = _ => ChoiceIcon.State("active"), Color = _ => TypeColorSelection.Success },
                new ControlFormItemInputSelectionItem("disabled") { Text = _ => "kleenestar.core:approval.policy.state.disabled", Icon = _ => ChoiceIcon.State("disabled"), Color = _ => TypeColorSelection.Danger }
            );

            // how far the policy reaches, chosen as a class's access modifier is
            var modifier = new ControlFormItemInputSelection("approval-policy-modifier")
            {
                Name = _ => "accessModifier",
                Label = _ => "kleenestar.core:approval.policy.inheritance",
                Help = _ => $"{Prefix}.policy.inheritance.help",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var item in new[] { "private", "protected", "internal", "public" })
            {
                modifier.Add(new ControlFormItemInputSelectionItem(item) { Text = _ => $"kleenestar.core:accessmodifier.{item}.label", Icon = _ => ChoiceIcon.Modifier(), Color = _ => TypeColorSelection.Primary });
            }

            page.Add
            (
                new ControlFormItemInputText("approval-policy-name")
                {
                    Name = _ => "name",
                    Label = _ => "kleenestar.core:approval.policy.name",
                    Placeholder = _ => $"{Prefix}.policy.name.placeholder",
                    MaxLength = _ => 128,
                    Required = _ => true
                },
                @class,
                new ControlFormItemInputText("approval-policy-description")
                {
                    Name = _ => "description",
                    Label = _ => "kleenestar.core:approval.policy.description",
                    Format = _ => TypeEditTextFormat.Wysiwyg,
                    LinkLibraryUri = CoreHub.EditorLinkLibrary
                },
                modifier,
                state
            );

            return page;
        }

        /// <summary>
        /// Creates the page that edits the steps and says whether the requester decides as well.
        /// </summary>
        /// <param name="classes">The classes whose fields can say whose approver is determined.</param>
        /// <returns>The page.</returns>
        private static ControlDataWizardPage StepsPage(List<Class> classes)
        {
            // no summary source: the steps travel as JSON, which the step indicator would print
            var page = new ControlDataWizardPage("steps")
            {
                Title = _ => $"{Prefix}.steps.title",
                Subtitle = _ => $"{Prefix}.steps.subtitle"
            };

            page.Add
            (
                ApprovalBlocks.Configure(new ControlFormItemInputBlocks("approval-policy-flow")
                {
                    // the framework's selection of people draws every picture round
                    Classes = ["wx-avatar-selection"],
                    Name = _ => "flow",
                    Label = _ => "kleenestar.core:approval.policy.steps",
                    Help = _ => $"{Prefix}.steps.help",
                    Placeholder = _ => $"{Prefix}.steps.empty",
                    Required = _ => true
                }, classes.SelectMany(x => ClassFields.Active(x.Id))),
                new ControlFormItemInputCheck("approval-policy-self")
                {
                    Name = _ => "allowSelfApproval",
                    Label = _ => "kleenestar.core:approval.policy.self",
                    Help = _ => $"{Prefix}.steps.self.help",
                    Layout = _ => TypeLayoutCheck.Switch
                }
            );

            return page;
        }

        /// <summary>
        /// Creates the page that chooses the workflow state requesting the approval and the states
        /// it ends in.
        /// </summary>
        /// <param name="classes">The classes whose states are offered.</param>
        /// <returns>The page.</returns>
        private static ControlDataWizardPage WorkflowPage(List<Class> classes)
        {
            var page = new ControlDataWizardPage("workflow")
            {
                Title = _ => $"{Prefix}.workflow.title",
                Subtitle = _ => $"{Prefix}.workflow.subtitle"
            };
            var statuses = classes
                .SelectMany(x => CoreHub.StatusManager.GetStatuses(new ClassIdParameter(x.Id)).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => (ClassId: x.Id.ToString(), Status: s)))
                .ToList();

            ControlFormItemInputSelection States(string id, string field, string label, string help, string none)
            {
                var selection = new ControlFormItemInputSelection(id)
                {
                    Name = _ => field,
                    Label = _ => label,
                    Help = _ => help,
                    Placeholder = _ => none,
                    DependsOn = _ => "classId"
                };

                foreach (var (classId, status) in statuses)
                {
                    var name = status.Name;

                    selection.Add(new ControlFormItemInputSelectionItem(status.Id.ToString())
                    {
                        Text = _ => name,
                        Icon = _ => new IconCircleDot(),
                        Requires = _ => [classId]
                    });
                }

                return selection;
            }

            // what is approved: a later change of one of these requests the approval again
            var decisive = new ControlFormItemInputSelection("approval-policy-decisive")
            {
                Name = _ => "decisiveFieldIds",
                Label = _ => "kleenestar.core:approval.policy.decisive",
                Help = _ => $"{Prefix}.workflow.decisive.help",
                Placeholder = _ => $"{Prefix}.workflow.decisive.none",
                MultiSelect = _ => true,
                DependsOn = _ => "classId"
            };

            foreach (var (classId, field) in classes.SelectMany(x => ClassFields.Active(x.Id).Where(f => f.FieldType != FieldType.Workflow).Select(f => (x.Id.ToString(), f))))
            {
                var name = field.DisplayName ?? field.Name;

                decisive.Add(new ControlFormItemInputSelectionItem(field.Id.ToString())
                {
                    Text = _ => name,
                    Icon = _ => new IconTag(),
                    Requires = _ => [classId]
                });
            }

            page.Add
            (
                States("approval-policy-request", "requestStatusId", "kleenestar.core:approval.policy.request", $"{Prefix}.workflow.request.help", $"{Prefix}.workflow.request.none"),
                States("approval-policy-approved", "approvedStatusId", "kleenestar.core:approval.policy.approved", $"{Prefix}.workflow.outcome.help", $"{Prefix}.workflow.outcome.none"),
                States("approval-policy-rejected", "rejectedStatusId", "kleenestar.core:approval.policy.rejected", $"{Prefix}.workflow.outcome.help", $"{Prefix}.workflow.outcome.none"),
                decisive
            );

            return page;
        }
    }
}
