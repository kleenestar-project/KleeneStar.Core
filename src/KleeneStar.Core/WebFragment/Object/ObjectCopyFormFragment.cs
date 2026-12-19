using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// The copy wizard of an object (<see cref="ControlDataWizard"/> in mode
    /// <see cref="TypeRestFormMode.Clone"/> over <c>/api/1/objects</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Steps, built per request from the object's class:
    /// <list type="number">
    ///   <item><c>object</c>: the summary of the copy (required) and the description in the prose
    ///   editor (<see cref="TypeEditTextFormat.Wysiwyg"/>).</item>
    ///   <item><c>details</c>: the create form of the class (<see cref="FormType.Create"/>, else the
    ///   edit form) through <see cref="ObjectFormLayout.BuildItems"/>, its tabs as a tab group like
    ///   the view form, the dialog inputs preset from the original. A workflow field has no input
    ///   (the copy starts in the entry state); fields named <c>Summary</c> or <c>Description</c>
    ///   alias the attributes of the first step and attachment fields belong to the original,
    ///   both are left out. Without inputs there is no such step.</item>
    ///   <item><c>children</c>: present when the object has sub-objects the caller sees
    ///   (<see cref="ObjectCopyChildren.Detect"/>, as the copy run plans them): how many were
    ///   found, a switch that copies them along (off by default), the rename applied to their
    ///   copies in one action - a text replaced, a common prefix, a common suffix - and a preview
    ///   of the resulting names (<see cref="ObjectCopyChildrenPreview"/>). The endpoint copies them
    ///   below the new copy as a copy run (<c>kleenestar.hierarchy.md</c>).</item>
    ///   <item><c>securitylevel</c>: <see cref="ObjectFormLayout.CreateSecurityLevelNotice"/> and the
    ///   tiles of <see cref="SecurityLevelTiles"/>, preset with the classification of the original;
    ///   present when the class has a level the caller may assign or the notice applies.</item>
    /// </list>
    /// </para>
    /// <para>
    /// The wizard loads the copy values (<c>mode=clone</c>: summary with the copy suffix,
    /// description, field values, security level) and posts all steps at once with the id of the
    /// original. The endpoint answers the address of the copy as <c>uri</c>, which the wizard
    /// follows (<see cref="TypeRestFormSuccess.FollowUri"/>).
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:object.copy.title")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Copy>]
    [Cache]
    public sealed class ObjectCopyFormFragment : FragmentControlDataWizard
    {
        /// <summary>
        /// Gets the summary input of the copy.
        /// </summary>
        public ControlFormItemInputText Summary { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Object.Summary),
            Label = _ => "kleenestar.core:object.summary.label",
            Placeholder = _ => "kleenestar.core:object.summary.placeholder",
            Help = _ => "kleenestar.core:object.summary.help",
            Required = _ => true
        };

        /// <summary>
        /// Gets the description input of the first step.
        /// </summary>
        public ControlFormItemInputText Description { get; } = new ControlFormItemInputText()
        {
            Name = _ => nameof(Model.Entities.Object.Description),
            Label = _ => "kleenestar.core:object.description.label",
            Placeholder = _ => "kleenestar.core:object.description.placeholder",
            Format = _ => TypeEditTextFormat.Wysiwyg,
            LinkLibraryUri = CoreHub.EditorLinkLibrary,
            Required = _ => false
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ObjectCopyFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Objects.Index>();

            Mode = _ => TypeRestFormMode.Clone;
            SuccessAction = _ => TypeRestFormSuccess.FollowUri;
            FinishLabel = _ => "kleenestar.core:copy.label";
            FinishIcon = _ => new IconCopy();
            ItemId = renderContext => CoreHub.ObjectManager
                .GetObjectByKey(renderContext.Request.GetParameter<ObjectKeyParameter>())?
                .Id.ToString();
        }

        /// <summary>
        /// Renders the wizard with the steps of the object's class.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control, or <c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Check(renderContext?.Request))
            {
                return null;
            }

            var @object = CoreHub.ObjectManager.GetObjectByKey(renderContext.Request.GetParameter<ObjectKeyParameter>());

            if (@object is null)
            {
                return null;
            }

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request);

            return Render(renderContext, visualTree, BuildPages(renderContext, @object, identityId));
        }

        /// <summary>
        /// Builds the steps of the wizard.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="object">The original.</param>
        /// <param name="identityId">The identity the wizard is rendered for.</param>
        /// <returns>The steps.</returns>
        private IEnumerable<IControlDataWizardPage> BuildPages(IRenderControlContext renderContext, Model.Entities.Object @object, Guid identityId)
        {
            var first = new ControlDataWizardPage("object")
            {
                Title = _ => "kleenestar.core:object.copy.step.object.title",
                Subtitle = _ => "kleenestar.core:object.copy.step.object.subtitle",
                SummarySource = _ => nameof(Model.Entities.Object.Summary)
            };
            first.Add(Summary, Description);

            yield return first;

            // the copy is a new record and is filed through the create form; a class without one
            // uses its edit form. A field named after a system attribute (Summary, Description)
            // holds no value row and is edited on the first step; an attachment belongs to the
            // original
            var form = ObjectFormLayout.ResolveStandardForm(@object.ClassId, FormType.Create) is { Tabs.Count: > 0 } create
                ? create
                : ObjectFormLayout.ResolveStandardForm(@object.ClassId, FormType.Edit);
            var values = ObjectFieldSheet.LoadValues(@object.Id).ToDictionary(x => x.Key, x => x.Value.Data);
            var details = ObjectFormLayout.BuildItems(form, @object.ClassId, values: values, workspaceId: @object.WorkspaceId, include: f =>
                    !ObjectFieldSheet.IsDescriptionAlias(f)
                    && !string.Equals(f.Name, nameof(Model.Entities.Object.Summary), StringComparison.OrdinalIgnoreCase)
                    && f.FieldType != FieldType.Attachment)
                .ToList();

            if (details.Count > 0)
            {
                var page = new ControlDataWizardPage("details")
                {
                    Title = _ => "kleenestar.core:object.copy.step.details.title",
                    Subtitle = _ => "kleenestar.core:object.copy.step.fields.subtitle"
                };

                page.Add(details);

                yield return page;
            }

            // the sub-objects the copy would take along, as the copy run plans them; without any
            // there is no such step
            var children = ObjectCopyChildren.Detect(@object, x => ContentAuthorization.MayWrite(x, renderContext.Request));

            if (children.Count > 0)
            {
                yield return BuildChildrenPage(renderContext, children);
            }

            var notice = ObjectFormLayout.CreateSecurityLevelNotice(@object.ClassId, identityId, @object.SecurityLevelId);
            var tiles = SecurityLevelTiles.Create(renderContext, @object, identityId);

            if (notice is null && tiles is null)
            {
                yield break;
            }

            var security = new ControlDataWizardPage("securitylevel")
            {
                Title = _ => "kleenestar.core:object.copy.step.securitylevel.title",
                Subtitle = _ => "kleenestar.core:object.copy.step.securitylevel.subtitle"
            };

            if (notice is not null)
            {
                security.Add(notice);
            }

            if (tiles is not null)
            {
                security.Add(tiles);
            }

            yield return security;
        }

        /// <summary>
        /// Builds the step that offers to copy the sub-objects along and to rename them in one
        /// action.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="children">The sub-objects in tree order with their depth.</param>
        /// <returns>The step.</returns>
        private static ControlDataWizardPage BuildChildrenPage(IRenderControlContext renderContext, IReadOnlyList<(Model.Entities.Object Object, int Depth)> children)
        {
            var detected = string.Format
            (
                renderContext.Request?.Culture ?? CultureInfo.InvariantCulture,
                I18N.Translate(renderContext.Request?.Culture, "kleenestar.core:object.copy.children.detected"),
                children.Count
            );

            var page = new ControlDataWizardPage("children")
            {
                Title = _ => "kleenestar.core:object.copy.step.children.title",
                Subtitle = _ => "kleenestar.core:object.copy.step.children.subtitle"
            };

            // the inputs on the left, the preview of the names on the right
            var inputs = new ControlFormItemGroupVertical
            (
                null,
                new ControlFormItemInputCheck()
                {
                    Name = _ => ObjectCopyChildren.CopyField,
                    Label = _ => "kleenestar.core:object.copy.children.label",
                    Description = _ => detected,
                    Layout = _ => TypeLayoutCheck.Switch
                },
                new ControlFormItemInputText()
                {
                    Name = _ => ObjectCopyChildren.FindField,
                    Label = _ => "kleenestar.core:object.copy.children.find.label",
                    Placeholder = _ => "kleenestar.core:object.copy.children.find.placeholder",
                    Help = _ => "kleenestar.core:object.copy.children.find.help"
                },
                new ControlFormItemInputText()
                {
                    Name = _ => ObjectCopyChildren.ReplaceField,
                    Label = _ => "kleenestar.core:object.copy.children.replace.label",
                    Placeholder = _ => "kleenestar.core:object.copy.children.replace.placeholder"
                },
                new ControlFormItemInputText()
                {
                    Name = _ => ObjectCopyChildren.PrefixField,
                    Label = _ => "kleenestar.core:object.copy.children.prefix.label",
                    Placeholder = _ => "kleenestar.core:object.copy.children.prefix.placeholder"
                },
                new ControlFormItemInputText()
                {
                    Name = _ => ObjectCopyChildren.SuffixField,
                    Label = _ => "kleenestar.core:object.copy.children.suffix.label",
                    Placeholder = _ => "kleenestar.core:object.copy.children.suffix.placeholder"
                }
            );

            var preview = new ObjectCopyChildrenPreview()
            {
                Label = _ => "kleenestar.core:object.copy.children.preview.label",
                Children = children
            };

            // side by side, stacked on narrow screens (kleenestar.css, .ks-copy-children-columns)
            page.Add(new ControlFormItemGroupColumnVertical(null, inputs, preview) { Classes = ["ks-copy-children-columns"] });

            return page;
        }
    }
}
