using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Class
{
    /// <summary>
    /// The permission dialog of a class, opened from the row menu of the class overview.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Class._classid_.Permission>]
    [Cache]
    public sealed class ClassPermissionFragment : FragmentControlDataPermission
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ClassPermissionFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Title = _ => "kleenestar.core:class.permission.direct";
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Class._classid_.Permission>();
            this.GroupsService<global::KleeneStar.Core.WWW.Api._1_.Class._classid_.PermissionGroups>();
            this.PoliciesService<global::KleeneStar.Core.WWW.Api._1_.Class._classid_.PermissionPolicies>();
        }

        /// <summary>
        /// Renders the editable class profiles followed by the applicable workspace profiles.
        /// </summary>
        /// <param name="renderContext">The context of the class permission dialog.</param>
        /// <param name="visualTree">The visual tree containing the dialog.</param>
        /// <returns>The dialog content or null when the fragment is unavailable.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var editor = base.Render(renderContext, visualTree);
            var request = renderContext?.Request;

            if (editor is null || !Guid.TryParse(request?.GetParameter<ClassIdParameter>()?.Value, out var classId))
            {
                return null;
            }

            var @class = CoreHub.ClassManager.GetClass(classId);
            if (@class?.Workspace is not { } workspace
                || !PageAuthorization.IsGranted(request, typeof(ClassManagePermissionsPermission), PageAuthorization.ChainOf(@class)))
            {
                return null;
            }

            var grants = CoreHub.PermissionManager.GetAssignments(PermissionScope.Workspace, workspace.Id.ToString())
                .Where(x => IsEffective(x) && PermissionManager.ReachesClass(x.Policy))
                .ToList();

            var source = I18N.Translate(request, "kleenestar.core:class.permission.inherited", workspace.Key);
            var details = WorkspaceAuthorization.MayAdminister(workspace, request);

            var inherited = RenderInherited(request, source, grants, details, workspace.OwnerId);

            return inherited is null ? editor : new HtmlList(editor, inherited);
        }

        /// <summary>
        /// Determines whether a grant can reach anybody: a disabled group, an inactive account and
        /// a removed holder hold nothing.
        /// </summary>
        /// <param name="grant">The grant.</param>
        /// <returns>True when the holder is in effect.</returns>
        private static bool IsEffective(PermissionAssignment grant)
        {
            if (grant.IdentityId is Guid identityId)
            {
                return CoreHub.IdentityManager.GetIdentity(identityId)?.State == IdentityState.Active;
            }

            return grant.OrganizationId is not null || grant.Group?.State == GroupState.Active;
        }

        /// <summary>
        /// Shows the source of inherited access and lists the granted profiles for workspace administrators.
        /// </summary>
        /// <param name="request">The request providing the display language.</param>
        /// <param name="source">The translated badge text identifying the workspace.</param>
        /// <param name="grants">The workspace assignments that reach this class.</param>
        /// <param name="details">Whether the caller may see the workspace's assignments.</param>
        /// <param name="ownerId">The owner of a personal workspace, if any.</param>
        /// <returns>The inherited section without editing controls, or null when no rights descend.</returns>
        private static IHtmlNode RenderInherited(IRequest request, string source,
            IReadOnlyCollection<PermissionAssignment> grants, bool details, Guid? ownerId)
        {
            // ownership supplies the administrator policy independently of the stored profiles
            var hasOwner = ownerId is Guid id && id != Guid.Empty
                && CoreHub.IdentityManager.GetIdentity(id)?.State == IdentityState.Active;

            if (!hasOwner && grants.Count == 0)
            {
                return null;
            }

            if (!details)
            {
                return new HtmlElementTextContentDiv(
                    ClassStructureScope.CreateSourceBadge(source),
                    new HtmlText(I18N.Translate(request, "kleenestar.core:class.permission.restricted")))
                {
                    Class = "d-flex flex-wrap align-items-center gap-2 mt-3 small text-body-secondary"
                };
            }

            const string recipient = "kleenestar.core:class.permission.recipient";
            var table = new HtmlElementTableTable
            {
                Class = "table table-sm align-middle mb-0",
                Columns = new HtmlElementTableTr(
                    new HtmlElementTableTh(new HtmlText(I18N.Translate(request, recipient))),
                    new HtmlElementTableTh(new HtmlText(I18N.Translate(request, "kleenestar.core:workspace.permissions.table.policy"))),
                    new HtmlElementTableTh(new HtmlText(I18N.Translate(request, "kleenestar.core:class.permission.source"))))
            };

            if (hasOwner)
            {
                table.Rows.Add(new HtmlElementTableTr(
                    new HtmlElementTableTd(new HtmlText(I18N.Translate(request, "kleenestar.core:class.permission.owner"))),
                    new HtmlElementTableTd(new HtmlText(PolicyCatalog.GetLabel(WorkspacePermissionDefaults.AdminPolicy, PermissionScope.Workspace))),
                    new HtmlElementTableTd(ClassStructureScope.CreateSourceBadge(source))));
            }

            foreach (var group in grants.GroupBy(x => x.HolderId))
            {
                var policies = group.Select(x => PolicyCatalog.GetLabel(x.Policy, PermissionScope.Workspace))
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                table.Rows.Add(new HtmlElementTableTr(
                    new HtmlElementTableTd(new HtmlText(group.First().Group?.Name ?? GrantHolder.Find(group.Key)?.Name)),
                    new HtmlElementTableTd(new HtmlText(string.Join(", ", policies))),
                    new HtmlElementTableTd(ClassStructureScope.CreateSourceBadge(source))));
            }

            return new HtmlElementTextContentDiv(
                new HtmlElementTextContentDiv(new HtmlText(I18N.Translate(request, "kleenestar.core:class.permission.workspace")))
                {
                    Class = "fw-semibold mb-2"
                },
                table)
            {
                Class = "table-responsive mt-3"
            };
        }
    }
}
