using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

using FormEntity = KleeneStar.Model.Entities.Form;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Renders the shared object edit dialog with a wizard for issues and assets.
    /// </summary>
    [Title("kleenestar.core:object.edit.label")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Edit>]
    [Cache]
    public sealed class ObjectEditFormFragment : ObjectStructuredEditFormFragmentBase
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ObjectEditFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the object editor for the kind addressed by the dialog.
        /// </summary>
        /// <param name="renderContext">The context of the edit request.</param>
        /// <param name="visualTree">The visual tree used to render the editor.</param>
        /// <returns>The rendered editor, or null when the dialog is unavailable.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Check(renderContext?.Request))
            {
                return null;
            }

            var key = renderContext.Request.GetParameter<ObjectKeyParameter>();
            var @object = CoreHub.ObjectManager.GetObjectByKey(key);
            if (@object is null)
            {
                return null;
            }

            return ObjectKind.Normalize(@object.Kind) is ObjectKind.Asset or ObjectKind.Issue
                ? BuildWizard(@object).Render(renderContext, visualTree)
                : base.Render(renderContext, visualTree);
        }

        /// <summary>
        /// Creates an edit wizard with the title and description followed by the configured edit tabs.
        /// </summary>
        /// <param name="object">The existing object addressed by the wizard.</param>
        /// <returns>The wizard bound to the object and populated with its form controls.</returns>
        private ControlDataWizard BuildWizard(ObjectEntity @object)
        {
            var wizard = new ControlDataWizard(Id)
            {
                Mode = _ => TypeRestFormMode.Edit,
                ItemId = _ => @object.Id.ToString(),
                FinishLabel = _ => "kleenestar.core:object.edit.submit.label",
                ServiceFactory = ServiceFactory
            };

            var form = ObjectFormLayout.ResolveStandardForm(@object.ClassId, FormType.Edit);
            var general = new ControlDataWizardPage("object")
            {
                Title = _ => "kleenestar.core:object.add.step.object.title",
                SummarySource = _ => nameof(ObjectEntity.Summary)
            };
            general.Add(ObjectFormLayout.CreateSummaryInput(), CreateDescriptionInput(form, @object.ClassId));
            wizard.Add(general);

            var values = ObjectFieldSheet.LoadValues(@object.Id).ToDictionary(x => x.Key, x => x.Value.Data);
            var tabs = ObjectFormLayout.BuildTabs(form, @object.ClassId, values: values, workspaceId: @object.WorkspaceId,
                include: field => !ObjectFieldSheet.IsDescriptionAlias(field)
                    && !string.Equals(field.Name, nameof(ObjectEntity.Summary), StringComparison.OrdinalIgnoreCase));

            foreach (var (tab, items) in tabs)
            {
                var page = new ControlDataWizardPage($"tab-{tab.Id:N}") { Title = _ => tab.Name };
                page.Add(items);
                wizard.Add(page);
            }

            return wizard;
        }

        /// <summary>
        /// Creates the description editor using the presentation of its configured field when present.
        /// </summary>
        /// <param name="form">The configured edit form, or null.</param>
        /// <param name="classId">The class of the object being edited.</param>
        /// <returns>The description editor for the first wizard step.</returns>
        private static ControlFormItemInputText CreateDescriptionInput(FormEntity form, Guid classId)
        {
            var input = ObjectFormLayout.CreateDescriptionInput();
            if (form?.Tabs is not { Count: > 0 })
            {
                return input;
            }

            var fields = ClassFields.Active(classId).Where(ObjectFieldSheet.IsDescriptionAlias).ToDictionary(field => field.Id);
            var placement = form.Tabs.OrderBy(tab => tab.Position).SelectMany(tab => ObjectFieldSheet.Flatten(tab.Elements))
                .FirstOrDefault(fieldRef => fields.ContainsKey(fieldRef.FieldId));
            if (placement is null)
            {
                return input;
            }

            var field = fields[placement.FieldId];
            input.Label = _ => field.DisplayName ?? field.Name;
            input.Placeholder = _ => field.Placeholder;
            input.Help = _ => field.HelpText;
            input.Required = _ => field.Required;
            if (field.ClassId == classId)
            {
                ObjectFormLayout.ApplyPresentation(input, placement);
            }

            return input;
        }
    }
}
