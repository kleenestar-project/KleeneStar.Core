using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebUri;
using System;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Class._classid_
{
    /// <summary>
    /// Provides functionality for managing the current class page.
    /// </summary>
    [WebIcon<IconClass>]
    [ClassIdSegment]
    [Scope<IScopeGeneral>]
    [Cache]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Identifies requests from the class list's detail pane.
        /// </summary>
        internal const string PreviewParameter = "preview";

        private readonly IClassManager _classManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="classManager">
        /// The class manager used to retrieve class information. Cannot be null.
        /// </param>
        public Index(IClassManager classManager)
        {
            _classManager = classManager;
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var classParameter = renderContext.Request.GetParameter<ClassIdParameter>();
            var guid = Guid.TryParse(classParameter.Value, out var id) ? id : Guid.Empty;
            var @class = _classManager.GetClass(guid);
            var workspace = @class?.Workspace;
            var uri = renderContext.PageContext.ApplicationContext.Route
                .Concat(new WorkspaceKeyUriPathSegmentVariable<WorkspaceKeyParameter>()
                {
                    Value = @class?.Workspace?.Key,
                    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Issues._workspacekey_.Index>()
                        .BindParameters(new WorkspaceKeyParameter(workspace?.Key))
                        .BindParameters(renderContext.Request)
                })
                .Concat(new UriPathSegmentConstant("classes")
                {
                    Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Classes._workspacekey_.Index>()
                        .BindParameters(new WorkspaceKeyParameter(workspace?.Key))
                        .BindParameters(renderContext.Request)
                })
                .Concat(new ClassIdUriPathSegmentVariable<ClassIdParameter>()
                {
                    Uri = renderContext.Request.Uri
                })
                .ToUri()
                .BindParameters(new WorkspaceKeyParameter(workspace?.Key))
                .BindParameters(renderContext.Request);

            visualTree.BreadcrumbUri = uri;

            visualTree.Title = @class?.Name;
            visualTree.Content.MainPanel.Headline.Title = @class?.Name;

            if (@class is not null && renderContext.Request.GetParameter(PreviewParameter)?.Value == "1")
            {
                AddPreviewActions(renderContext, visualTree, @class);
            }
        }

        /// <summary>
        /// Adds the full class view link and the overflow actions to the detail pane.
        /// </summary>
        /// <param name="renderContext">The context of the class preview request.</param>
        /// <param name="visualTree">The visual tree containing the headline.</param>
        /// <param name="class">The class shown in the pane.</param>
        private static void AddPreviewActions(IRenderContext renderContext, VisualTreeWebApp visualTree, Model.Entities.Class @class)
        {
            var classId = @class.Id;
            var headline = visualTree.Content.MainPanel.Headline;
            var fullUri = CoreHub.GetUri<Index>().BindParameters(new ClassIdParameter(classId));
            headline.AddSecondary(new ControlButtonLink("class-preview-open")
            {
                Text = _ => "kleenestar.core:object.preview.open.label",
                Tooltip = _ => "kleenestar.core:object.preview.open.label",
                Icon = _ => new IconArrowUpRightFromSquare(),
                Uri = _ => fullUri,
                Outline = _ => true,
                Size = _ => TypeSizeButton.Small
            });

            var parameter = new ClassIdParameter(classId);
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request);
            var actions = PermissionManager.ClassActions(identityId)(@class);

            if (actions.Contains(typeof(ClassUpdatePermission)))
            {
                headline.More.AddPrimary(new ControlDropdownItemLink("class-preview-edit")
                {
                    Text = _ => "kleenestar.core:class.edit.label",
                    Icon = _ => new IconPen(),
                    PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Edit>().BindParameters(parameter), TypeModalSize.ExtraLarge)
                });
            }

            if (actions.Contains(typeof(ClassClonePermission)))
            {
                headline.More.AddPrimary(new ControlDropdownItemLink("class-preview-clone")
                {
                    Text = _ => "kleenestar.core:class.clone.title",
                    Icon = _ => new IconClone(),
                    PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Clone>().BindParameters(parameter), TypeModalSize.ExtraLarge)
                });
            }

            if (actions.Contains(typeof(ClassManagePermissionsPermission)))
            {
                headline.More.AddPrimary(new ControlDropdownItemLink("class-preview-permissions")
                {
                    Text = _ => "kleenestar.core:class.permission.label",
                    Icon = _ => new IconUserShield(),
                    PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Permission>().BindParameters(parameter), TypeModalSize.ExtraLarge)
                });
            }

            if (actions.Contains(typeof(ClassDeletePermission)))
            {
                headline.More.AddSecondary(new ControlDropdownItemLink("class-preview-delete")
                {
                    Text = _ => "kleenestar.core:class.delete.title",
                    Icon = _ => new IconTrash(),
                    Color = _ => TypeColorText.Danger,
                    PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Delete>().BindParameters(parameter), TypeModalSize.Small)
                });
            }
        }
    }
}
