using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebRestApi;
using System;
using System.Linq;
using System.Text.Json;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The structure editor of the hierarchy path dialog: the folders of a path in a master-detail
    /// view, each with its chain of levels - the entries a level nests and groups by and the filter
    /// that narrows it - submitted as one JSON value.
    /// </summary>
    /// <remarks>
    /// The host carries the rules the catalog offers (<c>data-rules</c>), the relation types a
    /// link entry may follow (<c>data-relations</c>), the columns of the dialog's table a group
    /// entry may group by (<c>data-groups</c>; the dialog is opened with <c>?view=&amp;context=</c>)
    /// and the levels to start from (<c>data-value</c>). The client controller is
    /// <c>kleenestar.core.HierarchyPathCtrl</c> (<c>Assets/js/kleenestar.core.hierarchy.path.js</c>);
    /// the levels are posted through a hidden input as the document
    /// <see cref="Model.Entities.HierarchyPathDefinition"/> reads.
    /// </remarks>
    public sealed class HierarchyPathInput : ControlFormItemInput<ControlFormInputValueString>
    {
        private static readonly JsonSerializerOptions _options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        public HierarchyPathInput(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Renders the host the client controller adopts.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The host element.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var rules = CoreHub.HierarchyRuleManager.Rules.Select(x => new
            {
                x.Key,
                Label = I18N.Translate(renderContext, x.Label),
                Description = I18N.Translate(renderContext, x.Description),
                x.Icon,
                x.YieldsClasses,
                x.YieldsObjects,
                x.AppliesBelowObjects,
                x.FollowsLinks
            });

            // a link between objects of the installation; a web link reaches no row
            var relations = CoreHub.ObjectRelationTypeManager.GetRelationTypes()
                .Where(x => x.Active && string.Equals(x.System ?? RelationSystem.Object, RelationSystem.Object, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Order)
                .Select(x => new
                {
                    x.Key,
                    Label = I18N.Translate(renderContext, x.Label),
                    Inverse = string.IsNullOrWhiteSpace(x.InverseLabel) ? null : I18N.Translate(renderContext, x.InverseLabel),
                    x.Icon
                });

            // the columns of the table the dialog was opened for
            var request = renderContext?.Request;
            var groups = ObjectTableGrouping.Columns(request?.GetParameter("view")?.Value, request?.GetParameter("context")?.Value, request)
                .Select(x => new { x.Id, x.Label });

            var start = HierarchyPathPresets.Get(HierarchyPathPresets.Parent).Definition.ToJson();

            // the filter of a level is the framework's WQL prompt, completing and checking the
            // attributes of objects; the editor clones this prototype into every level it draws
            var prompt = new ControlDataWqlPrompt()
            {
                ServiceFactory = _ =>
                {
                    var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.Wql>()?.ToString();

                    return string.IsNullOrEmpty(uri) ? null : DataServiceDescriptor.QueryData(uri);
                }
            };

            return new HtmlElementTextContentDiv(new HtmlElementWebFragmentsTemplate(prompt.Render(renderContext, visualTree))
            {
                Class = "ks-hierarchypath-wql"
            })
            {
                Id = Id,
                Class = Css.Concatenate("wx-kleenestar-hierarchypath", Classes)
            }
                .AddUserAttribute("name", Name?.Invoke(renderContext))
                .AddUserAttribute("data-value", start)
                .AddUserAttribute("data-rules", JsonSerializer.Serialize(rules, _options))
                .AddUserAttribute("data-relations", JsonSerializer.Serialize(relations, _options))
                .AddUserAttribute("data-groups", JsonSerializer.Serialize(groups, _options))
                .AddUserAttribute("data-max-levels", HierarchyPathSupport.MaxLevels.ToString())
                .AddUserAttribute("data-max-folders", HierarchyPathSupport.MaxFolders.ToString());
        }

        /// <summary>
        /// Creates the value of the input.
        /// </summary>
        /// <param name="value">The posted value.</param>
        /// <param name="renderContext">The render context.</param>
        /// <returns>The value.</returns>
        protected override ControlFormInputValueString CreateValue(string value, IRenderControlFormContext renderContext)
        {
            return new ControlFormInputValueString(value);
        }
    }
}
