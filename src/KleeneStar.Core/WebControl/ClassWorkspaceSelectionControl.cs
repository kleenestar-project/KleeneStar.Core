using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Displays class choices under workspace headings.
    /// </summary>
    internal sealed class ClassWorkspaceSelectionControl : ControlFormItemInputSelection
    {
        private readonly bool _inheritance;
        private readonly bool _allowedChildren;

        /// <summary>
        /// Initializes a class selection for inheritance or composition.
        /// </summary>
        /// <param name="inheritance">Whether sealed classes should be excluded.</param>
        /// <param name="allowedChildren">Whether to select multiple eligible child classes.</param>
        public ClassWorkspaceSelectionControl(bool inheritance, bool allowedChildren = false)
        {
            _inheritance = inheritance;
            _allowedChildren = allowedChildren;
            MultiSelect = _ => allowedChildren;
        }

        /// <summary>
        /// Renders native selection headings and options for the current workspace.
        /// </summary>
        /// <param name="renderContext">The form rendering context.</param>
        /// <param name="visualTree">The visual tree containing the selection.</param>
        /// <returns>The rendered selection.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var html = (HtmlElementTextContentDiv)base.Render(renderContext, visualTree);
            var request = renderContext.Request;
            var key = request.GetParameter<WorkspaceKeyParameter>()?.Value;
            if (string.IsNullOrWhiteSpace(key) && request.GetParameter<ClassIdParameter>() is { } classId)
            {
                key = CoreHub.ClassManager.GetClass(classId)?.Workspace?.Key;
            }

            IQuery<Class> query = new Query<Class>();
            if (_inheritance)
            {
                query = query.Where(x => !x.Sealed);
            }

            using var context = ModelHub.CreateDbContext();
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(key);
            foreach (var item in ClassWorkspaceSelection.Retrieve(query, context, workspace, _allowedChildren))
            {
                if (item.Id == Guid.Empty)
                {
                    html.Add(new HtmlElementTextContentDiv(new HtmlText(item.Text)) { Class = "wx-selection-header" });
                    continue;
                }

                var option = new ControlFormItemInputSelectionItem(item.Id.ToString())
                {
                    Text = _ => item.Text,
                    Color = _ => TypeColorSelection.Primary
                };
                html.Add(option.Render(renderContext, visualTree));
            }

            return html;
        }
    }
}
