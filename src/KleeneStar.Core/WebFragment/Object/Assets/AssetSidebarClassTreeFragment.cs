using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPolicies;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Displays the workspace's asset classes as hierarchical sidebar links.
    /// </summary>
    /// <remarks>
    /// Classes are nested beneath their explicit parents. A class whose parent is outside
    /// the visible asset classes appears at the top level. Each link opens the asset overview
    /// with the corresponding class filter applied.
    /// </remarks>
    [Section<SectionSidebarPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Assets._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Condition<global::KleeneStar.Core.WebPermission.PolicyCondition<WorkspaceViewPolicy>>]
    [Order(10)]
    [Cache]
    public sealed class AssetSidebarClassTreeFragment : FragmentControlSidebarItemLink
    {
        private readonly IObjectManager _objectManager;
        private readonly IWorkspaceManager _workspaceManager;
        private readonly IClassManager _classManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">
        /// The context associated with the fragment, providing necessary data and services
        /// for its operation. Cannot be null.
        /// </param>
        /// <param name="objectManager">
        /// The object manager used to resolve the asset a detail page shows. Cannot be null.
        /// </param>
        /// <param name="workspaceManager">
        /// The workspace manager used to resolve the workspace from the request. Cannot be null.
        /// </param>
        /// <param name="classManager">
        /// The class manager used to retrieve the asset classes. Cannot be null.
        /// </param>
        public AssetSidebarClassTreeFragment(IFragmentContext fragmentContext, IObjectManager objectManager, IWorkspaceManager workspaceManager, IClassManager classManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;
            _workspaceManager = workspaceManager;
            _classManager = classManager;
        }

        /// <summary>
        /// Renders the section: the header followed by the root entries of the class tree,
        /// or - when the workspace has no asset class - by a disabled empty entry. Returns
        /// <c>null</c> only when the fragment's render conditions exclude it.
        /// </summary>
        /// <param name="renderContext">The context in which the fragment is rendered.</param>
        /// <param name="visualTree">The visual tree used for rendering the fragment.</param>
        /// <returns>An HTML node representing the rendered fragment, or <c>null</c> when suppressed.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var request = renderContext?.Request;
            var objectKey = request?.GetParameter<ObjectKeyParameter>()?.Value;
            var asset = string.IsNullOrEmpty(objectKey) ? null : _objectManager.GetObjectByKey(objectKey);
            var workspace = _workspaceManager.GetWorkspaceByKey(request?.GetParameter<WorkspaceKeyParameter>()?.Value)
                ?? asset?.Workspace;
            var classes = GetClasses(workspace);

            // the overview highlights the class it is narrowed to, a detail page the class of
            // the asset it shows; either way the path down to it is expanded
            var currentId = asset?.ClassId ?? ObjectClassFilter.Resolve(request)?.Id;
            var activePath = ResolveActivePath(classes, currentId);

            var header = new ControlSidebarItemHeader(Id + "-header")
            {
                Text = _ => "kleenestar.core:object.kind.assets.classes.label"
            };

            var nodes = new HtmlList(header.Render(renderContext, visualTree));

            if (classes.Count == 0)
            {
                var empty = new ControlSidebarItemLink("asset-class-empty")
                {
                    Text = _ => "kleenestar.core:object.kind.assets.classes.none.label",
                    Active = _ => TypeActive.Disabled
                };

                nodes.Add(empty.Render(renderContext, visualTree));

                return nodes;
            }

            foreach (var entry in BuildEntries(workspace, classes, currentId, activePath))
            {
                nodes.Add(entry.Render(renderContext, visualTree));
            }

            return nodes;
        }

        /// <summary>
        /// Fetches the active asset classes of the workspace whose objects the caller may
        /// read, ordered by name.
        /// </summary>
        /// <param name="workspace">The workspace, or <c>null</c>.</param>
        /// <returns>The classes. The list may be empty.</returns>
        private IReadOnlyList<Model.Entities.Class> GetClasses(Model.Entities.Workspace workspace)
        {
            if (workspace is null)
            {
                return [];
            }

            var query = new Query<Model.Entities.Class>()
                .WhereEquals(x => x.WorkspaceId, workspace.Id);

            return [.. _classManager.GetClasses(query)
                .Where(x => x.State == ClassState.Active)
                .Where(x => ObjectKind.Normalize(x.Kind) == ObjectKind.Asset)
                .Where(x => ContentVisibility.MayReadObjectsOf(x.Id))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
        }

        /// <summary>
        /// Resolves the set of class ids that must be expanded so the current class is
        /// visible: the class itself and each of its parents within the listed set.
        /// </summary>
        /// <param name="classes">The listed classes.</param>
        /// <param name="currentId">The class the page shows, or <c>null</c>.</param>
        /// <returns>The ids on the path from a root down to the current class.</returns>
        private static IReadOnlySet<Guid> ResolveActivePath(IReadOnlyList<Model.Entities.Class> classes, Guid? currentId)
        {
            var path = new HashSet<Guid>();

            if (currentId is null)
            {
                return path;
            }

            var byId = classes.ToDictionary(x => x.Id);
            var cursor = byId.GetValueOrDefault(currentId.Value);

            // visited ids break cycles in the parent chain
            while (cursor is not null && path.Add(cursor.Id))
            {
                cursor = cursor.ParentId is Guid parentId && parentId != Guid.Empty
                    ? byId.GetValueOrDefault(parentId)
                    : null;
            }

            return path;
        }

        /// <summary>
        /// Builds sidebar entries from the shared class hierarchy.
        /// </summary>
        /// <param name="workspace">The workspace the overview belongs to.</param>
        /// <param name="classes">The visible asset classes.</param>
        /// <param name="currentId">The class the page shows, or <c>null</c>.</param>
        /// <param name="activePath">The class identifiers to expand.</param>
        /// <returns>The top-level entries with their nested links.</returns>
        private static IEnumerable<IControlSidebarItem> BuildEntries(Model.Entities.Workspace workspace, IReadOnlyList<Model.Entities.Class> classes, Guid? currentId, IReadOnlySet<Guid> activePath)
        {
            return ClassForest.Build(classes).Select(node => BuildEntry(workspace, node, 0, currentId, activePath));
        }

        /// <summary>
        /// Builds a link and its nested entries for the supplied class node.
        /// </summary>
        /// <param name="workspace">The workspace the overview belongs to.</param>
        /// <param name="node">The class and its visible children.</param>
        /// <param name="depth">The nesting depth. Root entries start expanded.</param>
        /// <param name="currentId">The class the page shows, or <c>null</c>.</param>
        /// <param name="activePath">The class identifiers to expand.</param>
        /// <returns>The link with its subtree.</returns>
        private static IControlSidebarItem BuildEntry(Model.Entities.Workspace workspace, ClassNode node, int depth, Guid? currentId, IReadOnlySet<Guid> activePath)
        {
            var @class = node.Class;
            var description = ProseText.ToPlainText(@class.Description);

            var entry = new ControlSidebarItemLink("asset-class-" + @class.Id.ToString("N"))
            {
                Text = _ => @class.Name,
                Tooltip = _ => string.IsNullOrWhiteSpace(description) ? @class.Name : description,
                Uri = _ => ClassUri(workspace, @class),
                Icon = _ => (IIcon)@class.Icon ?? new IconCube(),
                Active = _ => @class.Id == currentId
                    ? TypeActive.Active
                    : TypeActive.None,
                Expanded = _ => depth == 0 || activePath.Contains(@class.Id)
            };

            foreach (var child in node.Children)
            {
                entry.Add(BuildEntry(workspace, child, depth + 1, currentId, activePath));
            }

            return entry;
        }

        /// <summary>
        /// Returns the address of the asset overview narrowed to a class.
        /// </summary>
        /// <param name="workspace">The workspace the overview belongs to.</param>
        /// <param name="class">The class.</param>
        /// <returns>The address.</returns>
        private static IUri ClassUri(Model.Entities.Workspace workspace, Model.Entities.Class @class)
        {
            // a fresh address on every call, so the query added here accumulates nowhere
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Assets._workspacekey_.Index>()?
                .BindParameters(new WorkspaceKeyParameter(workspace.Key))?
                .Add(new UriQuery(ObjectClassFilter.Parameter, @class.Id.ToString()));
        }
    }
}
