using WebExpress.WebCore.WebIcon;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebUI.WebPage;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// The overview of the imports: search, table or list with the import beside it, pager,
    /// the filters and the entries of an import's menu.
    /// </summary>
    internal static class ImportView
    {
        private const string FilterActive = "qf_active";
        private const string FilterDisabled = "qf_disabled";
        private const string FilterFailed = "qf_failed";

        public static IReadOnlyList<(string Id, string Label, IIcon Icon, TypeColorText Color)> Filters { get; } =
        [
            (FilterActive, "kleenestar.core:import.state.active", new IconCircleCheck(), TypeColorText.Success),
            (FilterDisabled, "kleenestar.core:import.state.disabled", new IconCirclePause(), TypeColorText.Danger),
            (FilterFailed, "kleenestar.core:import.filter.failed", new IconTriangleExclamation(), TypeColorText.Warning)
        ];

        public static Workspace Workspace(IRequest request)
        {
            return request is not null && JsonApi.Authorize(request, out var workspace) is null ? workspace : null;
        }

        public static IQueryable<ImportDefinition> Definitions(KleeneStarDbContext context, Workspace workspace)
        {
            var id = workspace?.Id ?? Guid.Empty;

            return context is null || workspace is null
                ? Enumerable.Empty<ImportDefinition>().AsQueryable()
                : context.ImportDefinitions.AsNoTracking().Where(x => x.WorkspaceId == id);
        }

        public static IQuery<ImportDefinition> Filter(IEnumerable<string> filters, IQuery<ImportDefinition> query, IRequest request)
        {
            var set = new HashSet<string>(filters ?? [], StringComparer.OrdinalIgnoreCase);

            if (set.Contains(FilterActive) != set.Contains(FilterDisabled))
            {
                var enabled = set.Contains(FilterActive);

                query = query.Where(x => x.Enabled == enabled);
            }

            if (set.Contains(FilterFailed) && Workspace(request) is { } workspace)
            {
                var failed = CoreHub.ImportManager.GetImports(workspace.Id)
                    .Where(x => CoreHub.ImportManager.GetRuns(x.Id, 1).FirstOrDefault()?.Status is ImportRunStatus.Failed or ImportRunStatus.PartiallyFailed)
                    .Select(x => x.Id)
                    .ToList();

                query = query.Where(x => failed.Contains(x.Id));
            }

            return query;
        }

        public static IEnumerable<RestApiOption> Options(ImportDefinition definition, IRequest request)
        {
            var key = request.GetParameter<WorkspaceKeyParameter>();

            yield return new RestApiOptionHeader(request) { Text = "webexpress.webapp:header.setting.label" };

            yield return new RestApiOptionCustom(request)
            {
                Text = I18N.Translate(request, "kleenestar.core:import.open"),
                Icon = new IconArrowUpRightFromSquare(),
                Uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>(key, definition.Id)
            };

            yield return new RestApiOptionCustom(request)
            {
                Text = I18N.Translate(request, "kleenestar.core:import.run.now"),
                Icon = new IconPlay(),
                PrimaryAction = new ActionModal("modal-form", ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Run>(key, definition.Id), TypeModalSize.Default)
            };

            yield return new RestApiOptionEdit(request)
            {
                Icon = new IconPen(),
                PrimaryAction = new ActionModal("modal-form", ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Edit>(key, definition.Id), TypeModalSize.ExtraLarge)
            };

            yield return new RestApiOptionSeparator(request);

            yield return new RestApiOptionDelete(request)
            {
                Icon = new IconTrash(),
                PrimaryAction = new ActionModal("modal-form", ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Delete>(key, definition.Id), TypeModalSize.Small)
            };
        }

        public static ControlView View()
        {
            const string id = "imports";
            var searchId = $"{id}-search";
            var pagingId = $"{id}-paging";
            var domain = DataChangedNotifier.DomainName(typeof(ImportDefinition));

            var search = new ControlAdvancedSearch(searchId)
            {
                ServiceFactory = renderContext => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Wql>()?.BindParameters(renderContext.Request)?.ToString())
            };

            IBinding Bind(IRenderControlContext _) => new Binding()
                .Add(new BindSearch() { Source = searchId })
                .Add(new BindQuickbar())
                .Add(new BindPaging() { Source = pagingId });

            var table = new ControlDataTable($"{id}-table")
            {
                Fill = _ => true,
                Bind = Bind
            };

            table.DataService<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Table>(descriptor => descriptor.WithDomain(domain));

            var list = new ListDetailControl()
            {
                ServiceFactory = renderContext => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.List>()?.BindParameters(renderContext.Request)?.ToString()),
                Bind = Bind
            };
            var view = new ControlView(id) { Layout = _ => TypeLayoutView.ToggleGroup };

            view.Add(new ControlViewHeader($"{id}-header").Add(search));
            view.Add
            (
                new ControlViewItem($"{id}-view-table")
                {
                    Icon = _ => new IconTable(),
                    Title = _ => "kleenestar.core:view.table.title"
                }.Add(table),
                new ControlViewItem($"{id}-view-list")
                {
                    Icon = _ => new IconList(),
                    Title = _ => "kleenestar.core:view.list.title"
                }.Add(list)
            );
            view.Add(new ControlViewFooter($"{id}-footer").Add(new ControlPagination(pagingId)));

            return view;
        }
    }
}
