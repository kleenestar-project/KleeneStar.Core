using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebUri;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// What the pages of a workspace's imports share.
    /// </summary>
    internal static class ImportPages
    {
        /// <summary>
        /// Refuses a caller who does not administer the workspace, sets the trail and returns
        /// the workspace.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The page.</param>
        /// <param name="current">The address of a page below the overview, or null.</param>
        /// <returns>The workspace, or null.</returns>
        public static Workspace Open(IRenderContext renderContext, VisualTreeWebApp visualTree, IUri current = null)
        {
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(keyParameter?.Value);

            if (workspace is not null && !ContentAuthorization.MayAdministerWorkspace(workspace.Id, renderContext.Request))
            {
                throw PageAuthorization.Refuse();
            }

            var overview = Overview(keyParameter);

            visualTree.BreadcrumbUri = current is null
                ? WorkspaceBreadcrumb.For(renderContext, workspace, overview)
                : WorkspaceBreadcrumb.For(renderContext, workspace, overview, current);

            return workspace;
        }

        /// <summary>
        /// Returns the import the address names, when it belongs to the workspace.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The import, or null.</returns>
        public static ImportDefinition Definition(IRenderContext renderContext, Workspace workspace)
        {
            var definition = Guid.TryParse(renderContext.Request.GetParameter<ImportIdParameter>()?.Value, out var id)
                ? CoreHub.ImportManager.GetImport(id)
                : null;

            return definition is not null && definition.WorkspaceId == workspace?.Id ? definition : null;
        }

        public static IUri Overview(WorkspaceKeyParameter keyParameter)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Index>()?.BindParameters(keyParameter);
        }

        public static IUri Uri<TPage>(WorkspaceKeyParameter keyParameter, Guid id)
            where TPage : IEndpoint
        {
            return CoreHub.GetUri<TPage>()?
                .BindParameters(keyParameter)?
                .BindParameters(new ImportIdParameter(id));
        }

        public static ControlText Note(string key)
        {
            return new ControlText()
            {
                Text = _ => key,
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
            };
        }

        public static string StatusKey(ImportRunStatus status)
        {
            return status == ImportRunStatus.PartiallyFailed
                ? "kleenestar.core:import.status.partial"
                : $"kleenestar.core:import.status.{status.ToString().ToLowerInvariant()}";
        }

        public static IIcon StatusIcon(ImportRunStatus status)
        {
            return status switch
            {
                ImportRunStatus.Running => new IconSpinner(),
                ImportRunStatus.Succeeded => new IconCircleCheck(),
                ImportRunStatus.PartiallyFailed => new IconTriangleExclamation(),
                _ => new IconCircleXmark()
            };
        }

        public static string Schedule(ImportDefinition definition, Func<string, string> translate, CultureInfo culture)
        {
            return definition.Schedule switch
            {
                ImportScheduleKind.Interval => string.Format(CultureInfo.InvariantCulture, translate("kleenestar.core:import.schedule.every"), definition.IntervalMinutes),
                ImportScheduleKind.Daily => $"{translate("kleenestar.core:import.schedule.daily")} {definition.TimeOfDay}",
                ImportScheduleKind.Weekly => $"{translate("kleenestar.core:import.schedule.weekly")} {(culture ?? CultureInfo.InvariantCulture).DateTimeFormat.GetDayName(definition.Weekday)} {definition.TimeOfDay}",
                _ => translate("kleenestar.core:import.schedule.manual")
            };
        }
    }
}
