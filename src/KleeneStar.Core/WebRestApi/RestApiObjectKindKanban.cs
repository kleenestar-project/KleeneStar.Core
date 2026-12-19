using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Project-wide base for the object Kanban endpoint of a kind's overview tab control.
    /// By default, columns are the workflow status categories (To Do, In Progress, Waiting,
    /// Done) and swimlanes are the classes of the workspace that have at least one active
    /// object of the <see cref="Kind"/>. Once the board is customized through its "…" menus
    /// (<see cref="UpdateColumns"/>, <see cref="UpdateSwimlanes"/>), the persisted
    /// <see cref="KanbanBoard"/> (<see cref="CoreHub.KanbanBoardManager"/>) takes over: its
    /// columns/swimlanes own their display name, color and order independently of the shared
    /// <see cref="StatusCategory"/>/<see cref="Class"/> rows they place cards by by. Each
    /// active object of the <see cref="Kind"/> becomes a card placed by its workflow-field
    /// value. A concrete subclass only fixes the kind it lists (issue, asset, …); each
    /// concrete endpoint registers at its own route, so the base must stay abstract.
    /// <para>
    /// The board filter (<see cref="KanbanBoard.Filter"/>, a WQL expression over the object)
    /// narrows what the board is made of: the cards, the classes that populate the default
    /// swimlanes and the objects that decide whether a customized board needs its "Other"
    /// swimlane are all read through <see cref="Narrow"/>, so the board never shows a lane
    /// for an object it does not show a card for. A filter the request carries wins over the
    /// stored one, which is how the settings dialog previews what it is about to store.
    /// </para>
    /// <para>
    /// A drop is a state change. The board offers the workflow statuses of its classes
    /// (<see cref="KanbanStatusCatalog"/>, addressed by name across classes), every column
    /// holds some of them - the ones an administrator assigned through the column menu
    /// (<see cref="KanbanBoardColumn.Statuses"/>), otherwise those of its category - and
    /// every card says which it may be moved to (<c>GetOfferedStatuses</c>: reachable and let
    /// through by the guards, empty for a caller who may not change the object). A drop into a
    /// column with one fitting status moves the card at once, with several the board asks which;
    /// <see cref="MoveCard"/> then runs the transition, guards, validators and post functions
    /// included. A transition the workflow gives a form is not run by a drop: the card names
    /// the transition's dialog (<see cref="RestApiKanbanCard.MoveDialogs"/>), the board opens it
    /// instead of saving the drop, and <see cref="MoveCard"/> refuses such a move. A
    /// board whose classes have no workflow offers no statuses and moves cards on screen only,
    /// as before.
    /// </para>
    /// </summary>
    public abstract class RestApiObjectKindKanban : RestApiKanban<Model.Entities.Object>
    {
        /// <summary>
        /// The id of the synthetic swimlane a card falls into when its class was excluded from
        /// (or never added to) a customized board's swimlane list.
        /// </summary>
        private const string OtherSwimlaneId = "other";

        /// <summary>
        /// Gets the persisted kind key the board is scoped to.
        /// </summary>
        protected abstract string Kind { get; }

        /// <summary>
        /// Gets the tab type that owns this board.
        /// </summary>
        protected virtual ObjectViewType BoardViewType => ObjectViewType.Kanban;

        /// <summary>
        /// Resolves an optional sprint the board is additionally scoped to: when non-null,
        /// only objects committed to that sprint become cards (and only their classes form
        /// swimlanes). The default returns <see langword="null"/>, so the board shows every
        /// object of the kind in the workspace. The sprint board of the Scrum tab overrides
        /// this to show the active sprint only.
        /// </summary>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The sprint id to scope to, or <see langword="null"/> for the whole workspace.</returns>
        protected virtual Guid? ResolveSprint(IRequest request) => null;

        /// <summary>
        /// Applies an optional in-memory quickfilter to the board's objects (both the cards
        /// and the swimlane population). The default is a no-op, so the board shows every
        /// object of the kind/sprint. The sprint board overrides this to honour the personal
        /// scope chips (assigned to me, favorites) that a WebIndex query cannot express.
        /// </summary>
        /// <param name="objects">The objects that would become cards / populate swimlanes.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The filtered objects.</returns>
        protected virtual IEnumerable<Model.Entities.Object> ApplyQuickfilter(IEnumerable<Model.Entities.Object> objects, IRequest request) => objects;

        /// <summary>
        /// Resolves the board the request addresses: who its configuration is stored under,
        /// which objects it is made of and which classes its lanes and statuses come from. The
        /// default is the board of the <see cref="Kind"/> in the workspace the route names; an
        /// insight's board overrides it with the objects its query selects.
        /// </summary>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The board scope, or <see langword="null"/> when the route names no board.</returns>
        protected virtual KanbanBoardScope ResolveScope(IRequest request)
        {
            var workspace = GetWorkspace(request);

            if (workspace is null)
            {
                return null;
            }

            var kind = Kind;

            return new KanbanBoardScope
            {
                OwnerId = workspace.Id,
                ViewId = BoardViewScope.Workspace(request, workspace.Id, kind, BoardViewType),
                BoardKind = kind,
                Apply = query => query
                    .WhereEquals(x => x.WorkspaceId, workspace.Id)
                    .WhereEquals(x => x.Kind, kind),
                Classes = () => [.. CoreHub.ClassManager
                    .GetClasses(new Query<Model.Entities.Class>().WhereEquals(x => x.WorkspaceId, workspace.Id))],
                Catalog = () => KanbanStatusCatalog.Build(workspace.Id, kind)
            };
        }

        /// <summary>
        /// Determines whether the caller may arrange the board - its columns, swimlanes and
        /// filter. The default asks for the right to change the workspace's content.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> when the board may be arranged.</returns>
        protected virtual bool MayArrange(IRequest request)
        {
            return ContentAuthorization.MayWriteContent(request);
        }

        /// <summary>
        /// Returns a <see cref="KleeneStarDbContext"/> so <see cref="CoreHub.ObjectManager"/>
        /// can run its queries; the base class' default query context would cast to null
        /// in the manager and trigger an NRE downstream.
        /// </summary>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns how a WQL statement is turned into a query: translatable, because the board
        /// reads the database. The board filter itself is applied in memory (<see cref="ApplyWql"/>
        /// leaves the query alone), so this only governs what the framework base would translate.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Leaves the query alone: the board filter is applied in memory by <see cref="Narrow"/>,
        /// beside the quickfilter and the sprint scope, because the swimlane population is read
        /// without a query and has to see the same objects the cards do - and because an
        /// expression the store cannot translate must narrow the board rather than fail it.
        /// </summary>
        /// <param name="wql">The effective WQL filter.</param>
        /// <param name="query">The card query.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The query, unchanged.</returns>
        protected override IQuery<Model.Entities.Object> ApplyWql(string wql, IQuery<Model.Entities.Object> query, IRequest request)
        {
            return query;
        }

        /// <summary>
        /// Applies everything that decides which objects the board is made of, in one place:
        /// the sprint scope, the kind's quickfilter and the board filter.
        /// </summary>
        /// <param name="objects">The active objects of the kind in the workspace.</param>
        /// <param name="sprintId">The sprint to scope to, or <see langword="null"/>.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The objects the board shows.</returns>
        private IEnumerable<Model.Entities.Object> Narrow(IEnumerable<Model.Entities.Object> objects, Guid? sprintId, IRequest request)
        {
            objects = objects
                .Where(x => x.State == WorkspaceState.Active)
                .Where(x => sprintId is null || CoreHub.SprintManager.GetPlanning(x).SprintId == sprintId);

            objects = ApplyQuickfilter(objects, request);

            return WqlFilter.Apply(RetrieveFilter(request?.GetParameter("wql")?.Value, request), objects);
        }

        /// <summary>
        /// Returns the persisted board columns when the board has been customized, otherwise
        /// one column per workflow status category, ordered To Do, In Progress, Waiting, Done.
        /// </summary>
        protected override IEnumerable<RestApiKanbanColumn> RetrieveColumns(IRequest request)
        {
            var scope = ResolveScope(request);

            if (scope is null)
            {
                yield break;
            }

            var board = CoreHub.KanbanBoardManager.GetBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);
            var catalog = scope.Catalog();

            if (board?.Columns is { Count: > 0 })
            {
                var statusKeys = ColumnStatusKeys(board, catalog);

                foreach (var column in board.Columns.OrderBy(c => c.Position))
                {
                    yield return new RestApiKanbanColumn
                    {
                        Id = column.Id.ToString(),
                        Label = column.Name,
                        Color = column.Color,
                        ColorCss = ResolveCategoryColorCss(column.CategoryId),
                        StatusIds = catalog.IsEmpty ? null : statusKeys[column.Id]
                    };
                }

                yield break;
            }

            foreach (var category in ObjectBoardProjection.GetOrderedCategories())
            {
                yield return new RestApiKanbanColumn
                {
                    Id = category.Id.ToString(),
                    Label = ObjectBoardProjection.CategoryLabel(category),
                    ColorCss = ObjectBoardProjection.CategoryColorCss(category),
                    StatusIds = catalog.IsEmpty ? null : catalog.KeysOfCategory(category.Id)
                };
            }
        }

        /// <summary>
        /// Offers the workflow statuses of the board's classes, which turns a drop into a
        /// state change and gives every column a status list an administrator can edit. A board
        /// whose classes carry no workflow offers none and keeps moving cards on screen only.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The statuses, or null for a board without workflow statuses.</returns>
        protected override IEnumerable<RestApiKanbanStatus> RetrieveStatuses(IRequest request)
        {
            var catalog = ResolveScope(request)?.Catalog();

            return catalog is null || catalog.IsEmpty ? null : catalog.Statuses;
        }

        /// <summary>
        /// Moves a dropped card into the status the user chose, through the workflow: the
        /// transition has to exist, its guards and validators have to pass, and its post
        /// functions run - exactly what the state dropdown on the object page does.
        /// </summary>
        /// <remarks>
        /// The framework has already checked the drop against what the board offered; this
        /// asks again, because the workflow, the object or the caller's rights may have changed
        /// since the board was loaded. A refusal is a <see cref="RestApiRefusal"/>: the board
        /// takes the card back and shows its message, so every reason is written for the user,
        /// in the language of the request.
        /// </remarks>
        /// <param name="move">The card, its destination and the chosen status.</param>
        /// <param name="request">The current HTTP request.</param>
        protected override void MoveCard(RestApiKanbanMove move, IRequest request)
        {
            var @object = Guid.TryParse(move?.CardId, out var objectId)
                ? CoreHub.ObjectManager.GetObject(objectId)
                : null;

            if (@object is null || string.IsNullOrWhiteSpace(move.StatusId))
            {
                return;
            }

            var cls = CoreHub.ClassManager.GetClass(@object.ClassId);
            var field = cls is null ? null : ObjectBoardProjection.BuildClassContext(cls).WorkflowField;
            var workflow = field?.WorkflowId is Guid workflowId
                ? CoreHub.WorkflowManager.GetWorkflowWithStructure(workflowId)
                : null;

            if (workflow is null)
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.workflow"));
            }

            var current = CoreHub.WorkflowManager.ResolveStatus(workflow, CoreHub.ValueManager.GetValue(@object.Id, field.Id)?.Data);

            // a reorder inside the column keeps the status
            if (KanbanStatusCatalog.Key(current) == move.StatusId)
            {
                return;
            }

            if (!ContentAuthorization.MayWrite(@object, request, typeof(WebPermissions.TransitionExecutePermission)))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.permission"));
            }

            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var target = CoreHub.WorkflowManager
                .GetOfferedStatuses(workflow, current, @object, field, identityId)
                .FirstOrDefault(x => KanbanStatusCatalog.Key(x) == move.StatusId)
                ?? throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.property.workflow.transition.notallowed"));

            // a transition with a form runs through its dialog, which the board opens instead of
            // saving the drop; a drop that arrives anyway comes from a board loaded before the
            // form was given to the transition
            if (ScreenTransition(workflow, current, target, null) is not null)
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.screen"));
            }

            var result = CoreHub.WorkflowManager.ExecuteTransition(@object.Id, field.Id, target.Id, identityId);

            if (!result.Succeeded && result.Outcome != WorkflowTransitionOutcome.Unchanged)
            {
                throw new RestApiRefusal(WebWorkflow.WorkflowTransitionNotice.Explain(result, request));
            }
        }

        /// <summary>
        /// Returns the persisted board swimlanes when the board has been customized (plus a
        /// synthetic "Other" swimlane when an active object's class was excluded from the
        /// list), otherwise one swimlane per class that has at least one active object of the
        /// kind in the workspace, ordered by class name.
        /// </summary>
        protected override IEnumerable<RestApiKanbanSwimlane> RetrieveSwimlanes(IRequest request)
        {
            var scope = ResolveScope(request);

            if (scope is null)
            {
                yield break;
            }

            var board = CoreHub.KanbanBoardManager.GetBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);

            if (board?.Swimlanes is { Count: > 0 })
            {
                foreach (var swimlane in board.Swimlanes.OrderBy(s => s.Position))
                {
                    yield return new RestApiKanbanSwimlane
                    {
                        Id = swimlane.Id.ToString(),
                        Label = swimlane.Name,
                        Color = swimlane.Color,
                        Filter = swimlane.Filter,
                        Expanded = true
                    };
                }

                if (HasUnconfiguredActiveObjects(scope, board, request))
                {
                    yield return new RestApiKanbanSwimlane
                    {
                        Id = OtherSwimlaneId,
                        Label = "Other",
                        Expanded = true
                    };
                }

                yield break;
            }

            var populatedClassIds = GetActiveObjects(scope, ResolveSprint(request), request)
                .Select(x => x.ClassId)
                .ToHashSet();

            var classes = scope.Classes()
                .Where(x => populatedClassIds.Contains(x.Id))
                .OrderBy(x => x.Name);

            foreach (var cls in classes)
            {
                yield return new RestApiKanbanSwimlane
                {
                    Id = cls.Id.ToString(),
                    Label = cls.Name,
                    Expanded = true
                };
            }
        }

        /// <summary>
        /// Returns one card per active object of the kind, placed in the column/swimlane its
        /// workflow status category / class resolve to. Objects without a resolvable workflow
        /// value fall into the first (To Do) column; once the board is customized, an object
        /// whose category/class was excluded from the board falls into the first configured
        /// column / the synthetic "Other" swimlane instead.
        /// </summary>
        protected override IEnumerable<RestApiKanbanCard> RetrieveCards(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            var scope = ResolveScope(request);

            if (scope is null)
            {
                yield break;
            }

            var board = CoreHub.KanbanBoardManager.GetBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);

            var categories = ObjectBoardProjection.GetOrderedCategories();
            var categoriesById = categories.ToDictionary(x => x.Id, x => x);
            var defaultCategory = categories.FirstOrDefault();

            Dictionary<Guid, string> columnIdByCategoryId = null;
            var fallbackColumnId = defaultCategory?.Id.ToString();

            if (board?.Columns is { Count: > 0 } boardColumns)
            {
                columnIdByCategoryId = boardColumns
                    .Where(c => c.CategoryId.HasValue)
                    .GroupBy(c => c.CategoryId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().Id.ToString());

                fallbackColumnId = boardColumns.OrderBy(c => c.Position).First().Id.ToString();
            }

            Dictionary<Guid, string> swimlaneIdByClassId = null;

            if (board?.Swimlanes is { Count: > 0 } boardSwimlanes)
            {
                swimlaneIdByClassId = boardSwimlanes
                    .Where(s => s.ClassId.HasValue)
                    .GroupBy(s => s.ClassId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().Id.ToString());
            }

            // a status an administrator assigned to a column explicitly places its cards there,
            // ahead of the category the status belongs to
            var catalog = scope.Catalog();
            var columnIdByStatusKey = new Dictionary<string, string>();

            if (board?.Columns is { Count: > 0 } assignedColumns && !catalog.IsEmpty)
            {
                foreach (var column in assignedColumns.OrderBy(c => c.Position))
                {
                    foreach (var key in KanbanStatusCatalog.Parse(column.Statuses) ?? [])
                    {
                        columnIdByStatusKey.TryAdd(key, column.Id.ToString());
                    }
                }
            }

            var mayMoveByClass = new Dictionary<Guid, bool>();
            var screenForms = new Dictionary<Guid, bool>();
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            var contextByClass = new Dictionary<Guid, ObjectBoardClassContext>();
            var identityById = new Dictionary<Guid, Identity>();
            var sprintId = ResolveSprint(request);

            query = scope.Apply(query);

            var cards = Narrow(CoreHub.ObjectManager.GetObjects(query, context), sprintId, request).ToList();

            foreach (var classId in cards.Select(x => x.ClassId).Distinct())
            {
                var cls = CoreHub.ClassManager.GetClass(classId);
                contextByClass[classId] = cls is null ? null : ObjectBoardProjection.BuildClassContext(cls);
            }

            // the workflow and priority values of every card in one read instead of three reads
            // per card
            var fieldIds = contextByClass.Values
                .Where(x => x is not null)
                .SelectMany(x => new[] { x.WorkflowField?.Id, x.PriorityField?.Id })
                .Concat(contextByClass.Keys.Select(x => catalog.WorkflowOf(x).Field?.Id))
                .OfType<Guid>();
            var values = CoreHub.ValueManager.GetData(cards.Select(x => x.Id), fieldIds);
            var estimates = ObjectEstimate.Of(cards);

            string Data(Guid objectId, Field field)
            {
                return field is not null && values.TryGetValue((objectId, field.Id), out var data) ? data : null;
            }

            foreach (var entity in cards)
            {
                var classContext = contextByClass[entity.ClassId];

                var category = ObjectBoardProjection.ResolveCategory(Data(entity.Id, classContext?.WorkflowField), classContext, categoriesById)
                    ?? defaultCategory;

                var columnId = ResolveColumnId(category, columnIdByCategoryId, fallbackColumnId);
                var swimlaneId = ResolveSwimlaneId(entity.ClassId, swimlaneIdByClassId);

                var priority = ObjectBoardProjection.ResolvePriorityCode(Data(entity.Id, classContext?.PriorityField));

                if (catalog.IsEmpty)
                {
                    yield return BuildCard(entity, priority, estimates.GetValueOrDefault(entity.Id), columnId, swimlaneId, identityById);
                    continue;
                }

                var (field, workflow) = catalog.WorkflowOf(entity.ClassId);
                var current = workflow is null
                    ? null
                    : CoreHub.WorkflowManager.ResolveStatus(workflow, Data(entity.Id, field));
                var statusKey = current is null ? null : KanbanStatusCatalog.Key(current);

                if (statusKey is not null && columnIdByStatusKey.TryGetValue(statusKey, out var assignedColumnId))
                {
                    columnId = assignedColumnId;
                }

                if (!mayMoveByClass.TryGetValue(entity.ClassId, out var mayMove))
                {
                    // the permission chain is class -> workspace, so one answer serves every
                    // card of the class
                    mayMove = ContentAuthorization.MayWrite(entity, request, typeof(WebPermissions.TransitionExecutePermission));
                    mayMoveByClass[entity.ClassId] = mayMove;
                }

                var card = BuildCard(entity, priority, estimates.GetValueOrDefault(entity.Id), columnId, swimlaneId, identityById);

                card.StatusId = statusKey;

                // what the state dropdown would offer this caller: reachable and let through by
                // the guards; a card that cannot be moved still reorders within its column
                var offered = workflow is null || !mayMove
                    ? []
                    : CoreHub.WorkflowManager
                        .GetOfferedStatuses(workflow, current, entity, field, identityId)
                        .ToList();

                card.AllowedStatusIds = [.. offered.Select(KanbanStatusCatalog.Key).Distinct()];
                card.MoveDialogs = MoveDialogs(entity, field, workflow, current, offered, screenForms);

                yield return card;
            }
        }

        /// <summary>
        /// Applies a column layout change (add / rename / recolor / reorder / delete) submitted
        /// through the board "…" menu. A column carrying an existing id keeps the workflow
        /// category it already places cards by; a genuinely new column claims the next global
        /// <see cref="StatusCategory"/> not yet represented on the board, or none when every
        /// category is already in use (it then stays a decorative, cardless bucket, since the
        /// generic column-add flow carries no category picker).
        /// </summary>
        /// <param name="layout">The layout payload carrying the full ordered column list.</param>
        /// <param name="request">The current HTTP request. Cannot be null.</param>
        protected override void UpdateColumns(RestApiDashboardLayout layout, IRequest request)
        {
            // the framework's save entry point is not virtual; the refusal reaches the user as the
            // board's own error message
            if (!MayArrange(request))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.arrange"));
            }

            var scope = ResolveScope(request);

            if (scope is null || layout?.Columns is null)
            {
                return;
            }

            var board = CoreHub.KanbanBoardManager.EnsureBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);
            var existingById = board.Columns.ToDictionary(c => c.Id);
            var existingByKey = board.Columns.Where(c => c.Key is not null).ToDictionary(c => c.Key);
            var catalog = scope.Catalog();
            var shownKeys = ColumnStatusKeys(board, catalog);

            var usedCategoryIds = board.Columns
                .Where(c => c.CategoryId.HasValue)
                .Select(c => c.CategoryId!.Value)
                .ToHashSet();

            var availableCategories = new Queue<StatusCategory>
            (
                ObjectBoardProjection.GetOrderedCategories().Where(c => !usedCategoryIds.Contains(c.Id))
            );

            var columns = layout.Columns.Select(column =>
            {
                var id = ParseId(column.Id);
                var key = ClientKey(column.Id);
                var existing = ResolveExisting(id, key, existingById, existingByKey);

                var categoryId = existing?.CategoryId;
                if (existing is null && availableCategories.Count > 0)
                {
                    categoryId = availableCategories.Dequeue().Id;
                }

                return new KanbanBoardColumn(id == Guid.Empty ? Guid.NewGuid() : id)
                {
                    BoardId = board.Id,
                    Key = key,
                    Name = FallbackName(column.Title, "Column"),
                    Color = column.Color,
                    CategoryId = categoryId,
                    Statuses = ResolveStoredStatuses(column.StatusIds, existing, categoryId, shownKeys, catalog)
                };
            }).ToList();

            CoreHub.KanbanBoardManager.SetColumns(board.Id, columns);
        }

        /// <summary>
        /// Decides what a saved column stores as its statuses.
        /// </summary>
        /// <remarks>
        /// The board sends every column's status list with every column change - a rename
        /// included - so a list is stored explicitly only when it differs from what the column
        /// showed. Otherwise a column that followed its category would be pinned to today's
        /// statuses by the first rename, and a status added to the workflow later would never
        /// reach it.
        /// </remarks>
        /// <param name="submitted">The status keys the board sent, or null from a board without statuses.</param>
        /// <param name="existing">The stored column, or null for a new one.</param>
        /// <param name="categoryId">The category the column places cards by.</param>
        /// <param name="shownKeys">The status keys each stored column showed before the change.</param>
        /// <param name="catalog">The statuses the board offers.</param>
        /// <returns>The value to store in <see cref="KanbanBoardColumn.Statuses"/>.</returns>
        private static string ResolveStoredStatuses
        (
            IEnumerable<string> submitted,
            KanbanBoardColumn existing,
            Guid? categoryId,
            IReadOnlyDictionary<Guid, IReadOnlyList<string>> shownKeys,
            KanbanStatusCatalog catalog
        )
        {
            if (submitted is null || catalog.IsEmpty)
            {
                return existing?.Statuses;
            }

            var keys = submitted.Where(catalog.Contains).Distinct().ToList();
            var shown = existing is not null && shownKeys.TryGetValue(existing.Id, out var before)
                ? before
                : catalog.KeysOfCategory(categoryId);

            if (keys.ToHashSet().SetEquals(shown))
            {
                return existing?.Statuses;
            }

            // a column the board just added arrives without statuses; it follows the category
            // it was given, as columns always did
            if (existing is null && keys.Count == 0)
            {
                return null;
            }

            return KanbanStatusCatalog.Format(keys);
        }

        /// <summary>
        /// Returns the status keys each stored column holds: the ones assigned to it, or - for
        /// a column that follows its category - the statuses of that category no other column
        /// claimed explicitly, so a status is never offered by two columns at once.
        /// </summary>
        /// <param name="board">The board with its columns.</param>
        /// <param name="catalog">The statuses the board offers.</param>
        /// <returns>The keys per column id, in catalog order.</returns>
        private static Dictionary<Guid, IReadOnlyList<string>> ColumnStatusKeys(KanbanBoard board, KanbanStatusCatalog catalog)
        {
            var assigned = board.Columns
                .ToDictionary(c => c.Id, c => KanbanStatusCatalog.Parse(c.Statuses)?.Where(catalog.Contains).ToList());

            var claimed = assigned.Values
                .Where(x => x is not null)
                .SelectMany(x => x)
                .ToHashSet();

            return board.Columns.ToDictionary
            (
                c => c.Id,
                c => assigned[c.Id] is { } keys
                    ? (IReadOnlyList<string>)keys
                    : [.. catalog.KeysOfCategory(c.CategoryId).Where(x => !claimed.Contains(x))]
            );
        }

        /// <summary>
        /// Applies a swimlane layout change (add / rename / recolor / reorder / delete) submitted
        /// through the board "…" menu. A swimlane carrying an existing id keeps the class it already
        /// places cards by; a genuinely new swimlane claims the next class of the workspace not
        /// yet represented on the board (regardless of whether it currently has active
        /// objects), or none when every class is already in use.
        /// </summary>
        /// <param name="layout">
        /// The layout payload whose <see cref="RestApiDashboardLayout.Swimlanes"/> carries the
        /// new swimlane list.
        /// </param>
        /// <param name="request">The current HTTP request. Cannot be null.</param>
        protected override void UpdateSwimlanes(RestApiDashboardLayout layout, IRequest request)
        {
            // the framework's save entry point is not virtual; the refusal reaches the user as the
            // board's own error message
            if (!MayArrange(request))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.arrange"));
            }

            var scope = ResolveScope(request);

            if (scope is null || layout?.Swimlanes is null)
            {
                return;
            }

            var board = CoreHub.KanbanBoardManager.EnsureBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);
            var existingById = board.Swimlanes.ToDictionary(s => s.Id);
            var existingByKey = board.Swimlanes.Where(s => s.Key is not null).ToDictionary(s => s.Key);

            var usedClassIds = board.Swimlanes
                .Where(s => s.ClassId.HasValue)
                .Select(s => s.ClassId!.Value)
                .ToHashSet();

            var availableClasses = new Queue<Model.Entities.Class>
            (
                scope.Classes()
                    .Where(c => !usedClassIds.Contains(c.Id))
                    .OrderBy(c => c.Name)
            );

            var swimlanes = layout.Swimlanes.Select(swimlane =>
            {
                var id = ParseId(swimlane.Id);
                var key = ClientKey(swimlane.Id);
                var existing = ResolveExisting(id, key, existingById, existingByKey);

                var classId = existing?.ClassId;
                if (existing is null && availableClasses.Count > 0)
                {
                    classId = availableClasses.Dequeue().Id;
                }

                return new KanbanBoardSwimlane(id == Guid.Empty ? Guid.NewGuid() : id)
                {
                    BoardId = board.Id,
                    Key = key,
                    Name = FallbackName(swimlane.Title, "Swimlane"),
                    Color = swimlane.Color,
                    Filter = swimlane.Filter,
                    ClassId = classId
                };
            }).ToList();

            CoreHub.KanbanBoardManager.SetSwimlanes(board.Id, swimlanes);
        }

        /// <summary>
        /// Persists the board-level WQL filter submitted through the board settings dialog. The
        /// filter narrows the board from the next load on (see <see cref="Narrow"/>); a blank
        /// one clears it.
        /// </summary>
        /// <remarks>
        /// An expression that does not compile against the object is refused here, at the
        /// moment it is written, rather than being stored and silently ignored on every read:
        /// a board that quietly shows everything is worse than a dialog that says why it
        /// cannot save. The refusal (<see cref="RestApiRefusal"/>) reaches the user with the
        /// parser's reason.
        /// </remarks>
        /// <param name="layout">
        /// The layout payload whose <see cref="RestApiDashboardLayout.Filter"/> carries the
        /// submitted WQL filter.
        /// </param>
        /// <param name="request">The current HTTP request. Cannot be null.</param>
        /// <exception cref="RestApiRefusal">The filter does not compile, or the caller may not arrange the board.</exception>
        protected override void UpdateSettings(RestApiDashboardLayout layout, IRequest request)
        {
            // the framework's save entry point is not virtual; the refusal reaches the user as the
            // board's own error message
            if (!MayArrange(request))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.arrange"));
            }

            var scope = ResolveScope(request);

            if (scope is null)
            {
                return;
            }

            var filter = string.IsNullOrWhiteSpace(layout?.Filter) ? null : layout.Filter.Trim();

            if (!WqlFilter.TryValidate<Model.Entities.Object>(filter, out var error))
            {
                // the parser names its reason by an i18n key
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:object.kanban.refused.filter", I18N.Translate(request, error)));
            }

            var board = CoreHub.KanbanBoardManager.EnsureBoard(scope.OwnerId, scope.BoardKind, scope.ViewId);

            CoreHub.KanbanBoardManager.SetFilter(board.Id, filter);
        }

        /// <summary>
        /// Seeds the board settings dialog with the persisted board filter when the request
        /// (e.g. a full page reload) carries none of its own.
        /// </summary>
        /// <param name="wql">The WQL filter carried on the request, or null.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The active WQL filter, or null when the board has none.</returns>
        protected override string RetrieveFilter(string wql, IRequest request)
        {
            if (!string.IsNullOrWhiteSpace(wql))
            {
                return wql;
            }

            var scope = ResolveScope(request);

            if (scope is null)
            {
                return null;
            }

            return CoreHub.KanbanBoardManager.GetBoard(scope.OwnerId, scope.BoardKind, scope.ViewId)?.Filter;
        }

        /// <summary>
        /// Returns the transition that moves an object from its current state into a target
        /// state and shows a form before it runs.
        /// </summary>
        /// <remarks>
        /// The transition is the first active one between the two states, the one the dialog
        /// (<see cref="WebFragment.Object.ObjectTransitionFormFragment"/>) resolves as well; an
        /// archived form counts as none (<see cref="WebFragment.Object.ObjectWorkflowTargets.ScreenForm"/>).
        /// </remarks>
        /// <param name="workflow">The workflow, loaded with its structure.</param>
        /// <param name="current">The current state, or <see langword="null"/>.</param>
        /// <param name="target">The target state.</param>
        /// <param name="screenForms">Whether a transition shows its form, by transition id,
        /// shared across the cards of one request; may be <see langword="null"/>.</param>
        /// <returns>The transition, or <see langword="null"/> when the move needs no input.</returns>
        private static Transition ScreenTransition(Workflow workflow, Status current, Status target, Dictionary<Guid, bool> screenForms)
        {
            if (current is null || target is null)
            {
                return null;
            }

            var transition = (workflow?.Transitions ?? [])
                .FirstOrDefault(t => t.State == TransitionState.Active && t.SourceId == current.Id && t.TargetId == target.Id);

            if (transition?.ScreenFormId is null)
            {
                return null;
            }

            if (screenForms is null || !screenForms.TryGetValue(transition.Id, out var shows))
            {
                shows = WebFragment.Object.ObjectWorkflowTargets.ScreenForm(transition) is not null;

                if (screenForms is not null)
                {
                    screenForms[transition.Id] = shows;
                }
            }

            return shows ? transition : null;
        }

        /// <summary>
        /// Collects the dialogs of the moves that ask for input first: the address of the
        /// transition dialog per status key, for every offered state reached through a transition
        /// with a form.
        /// </summary>
        /// <remarks>
        /// They become the card's <see cref="RestApiKanbanCard.MoveDialogs"/>. The board does not
        /// store a drop into such a state; it opens the dialog in the page's form modal, keeps
        /// the page when the dialog succeeds and loads itself again. The dialog's submit moves
        /// the object.
        /// </remarks>
        /// <param name="object">The object of the card.</param>
        /// <param name="field">The workflow field.</param>
        /// <param name="workflow">The workflow, loaded with its structure.</param>
        /// <param name="current">The current state, or <see langword="null"/>.</param>
        /// <param name="offered">The states the card may be moved to.</param>
        /// <param name="screenForms">Whether a transition shows its form, by transition id.</param>
        /// <returns>The dialogs by status key, or <see langword="null"/> when no move asks for input.</returns>
        private static Dictionary<string, string> MoveDialogs(Model.Entities.Object @object, Field field, Workflow workflow, Status current, IEnumerable<Status> offered, Dictionary<Guid, bool> screenForms)
        {
            var screens = new Dictionary<string, string>();

            foreach (var status in offered ?? [])
            {
                if (ScreenTransition(workflow, current, status, screenForms) is null)
                {
                    continue;
                }

                var key = KanbanStatusCatalog.Key(status);
                var uri = WebFragment.Object.ObjectWorkflowTargets.ScreenUri(@object, field, status)?.ToString();

                // the dialog is loaded by the page that shows the board, so the address stays on
                // the origin the board was opened from rather than on the configured external one
                if (Uri.TryCreate(uri, UriKind.Absolute, out var absolute))
                {
                    uri = absolute.PathAndQuery;
                }

                if (key.Length > 0 && !string.IsNullOrEmpty(uri))
                {
                    screens.TryAdd(key, uri);
                }
            }

            return screens.Count == 0 ? null : screens;
        }

        /// <summary>
        /// Builds the kanban card of a single object, including the assignee avatar data
        /// and the priority/story-point footer chips.
        /// </summary>
        /// <param name="entity">The object to project.</param>
        /// <param name="priority">The priority display code of the object, or an empty string.</param>
        /// <param name="points">The estimate of the object, or <see langword="null"/> when its
        /// class carries none (<see cref="ObjectEstimate"/>).</param>
        /// <param name="columnId">The resolved column id the card is placed in.</param>
        /// <param name="swimlaneId">The resolved swimlane id the card is placed in.</param>
        /// <param name="identityById">A request-scoped identity cache.</param>
        /// <returns>The kanban card.</returns>
        private static RestApiKanbanCard BuildCard
        (
            Model.Entities.Object entity,
            string priority,
            int? points,
            string columnId,
            string swimlaneId,
            Dictionary<Guid, Identity> identityById
        )
        {
            var assignee = ResolveIdentity(entity.AssigneeId, identityById);

            var card = new RestApiKanbanCard
            {
                // the card id is the object id, which the board writes onto the card as
                // data-card-id and a master-detail resolves from there
                Id = entity.Id.ToString(),
                Label = string.IsNullOrWhiteSpace(entity.Summary) ? entity.Key : entity.Summary,
                Html = $"<strong>{WebUtility.HtmlEncode(entity.Key)}</strong><br/>{WebUtility.HtmlEncode(entity.Summary)}",
                ColumnId = columnId,
                SwimlaneId = swimlaneId,
                AssigneeId = assignee?.Id.ToString(),
                AssigneeName = assignee?.Name,
                AssigneeInitials = assignee is null ? null : ObjectBoardProjection.Initials(assignee.Name),
                AssigneeColor = assignee is null ? null : ObjectBoardProjection.AvatarColor(assignee.Id),
                AssigneeImage = ObjectBoardProjection.AvatarImage(assignee),
                Footer = BuildFooter(priority, points).ToList()
            };

            return card;
        }

        /// <summary>
        /// Builds the footer chips of a card: the priority code (when the object carries
        /// a priority value) and the story-point estimate (when estimated).
        /// </summary>
        /// <param name="priority">The priority display code of the object, or an empty string.</param>
        /// <param name="points">The estimate, or <see langword="null"/> when the class carries
        /// none; an estimate of zero is not estimated yet and shows no chip.</param>
        /// <returns>The footer chips.</returns>
        private static IEnumerable<RestApiKanbanCardChip> BuildFooter(string priority, int? points)
        {
            if (!string.IsNullOrWhiteSpace(priority))
            {
                yield return new RestApiKanbanCardChip
                {
                    Label = priority,
                    Icon = new IconFlag(),
                    Color = new PropertyColorBackgroundBadge(PriorityBadgeColor(priority)),
                    Title = "Priority"
                };
            }

            if (points is > 0)
            {
                yield return new RestApiKanbanCardChip
                {
                    Label = points.ToString(),
                    Icon = new IconScaleBalanced(),
                    Color = new PropertyColorBackgroundBadge(TypeColorBackgroundBadge.Secondary),
                    Title = "Story points"
                };
            }
        }

        /// <summary>
        /// Maps a priority display code to the badge color of its chip.
        /// </summary>
        /// <param name="priority">The priority display code.</param>
        /// <returns>The badge color.</returns>
        private static TypeColorBackgroundBadge PriorityBadgeColor(string priority)
        {
            return priority switch
            {
                "P1" => TypeColorBackgroundBadge.Danger,
                "P2" => TypeColorBackgroundBadge.Warning,
                "P3" => TypeColorBackgroundBadge.Info,
                "P4" => TypeColorBackgroundBadge.Secondary,
                _ => TypeColorBackgroundBadge.Secondary
            };
        }

        /// <summary>
        /// Resolves the workspace addressed by the request route.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The workspace, or <see langword="null"/>.</returns>
        private static Workspace GetWorkspace(IRequest request)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            return CoreHub.WorkspaceManager.GetWorkspaceByKey(workspaceKey);
        }

        /// <summary>
        /// Returns the active objects of the board, optionally narrowed to the objects
        /// committed to <paramref name="sprintId"/>.
        /// </summary>
        /// <param name="scope">The board scope.</param>
        /// <param name="sprintId">The sprint to scope to, or <see langword="null"/> for the whole board.</param>
        /// <param name="request">The request that provides the operational context for the quickfilter.</param>
        /// <returns>The active objects.</returns>
        private IEnumerable<Model.Entities.Object> GetActiveObjects(KanbanBoardScope scope, Guid? sprintId, IRequest request)
        {
            var query = scope.Apply(new Query<Model.Entities.Object>());

            return Narrow(CoreHub.ObjectManager.GetObjects(query), sprintId, request);
        }

        /// <summary>
        /// Determines whether any active object's class was excluded from (or never added to)
        /// a customized board's swimlane list, meaning the "Other" catch-all swimlane must be
        /// shown so the object's card is not silently dropped.
        /// </summary>
        /// <param name="scope">The board scope.</param>
        /// <param name="board">The customized board.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns><see langword="true"/> when at least one active object has no configured swimlane.</returns>
        private bool HasUnconfiguredActiveObjects(KanbanBoardScope scope, KanbanBoard board, IRequest request)
        {
            var configuredClassIds = board.Swimlanes
                .Where(s => s.ClassId.HasValue)
                .Select(s => s.ClassId!.Value)
                .ToHashSet();

            return GetActiveObjects(scope, ResolveSprint(request), request)
                .Any(x => !configuredClassIds.Contains(x.ClassId));
        }

        /// <summary>
        /// Resolves the column a resolved status category places a card in: the board column
        /// bound to the category, the board's first column when the category is not (or no
        /// longer) represented on a customized board, or the category id itself on the default,
        /// uncustomized board.
        /// </summary>
        /// <param name="category">The object's resolved status category, or null.</param>
        /// <param name="columnIdByCategoryId">
        /// The category-to-column lookup of a customized board, or null on the default board.
        /// </param>
        /// <param name="fallbackColumnId">
        /// The column id to fall back to (the board's first column, or the first default
        /// category) when the category carries no match.
        /// </param>
        /// <returns>The resolved column id.</returns>
        private static string ResolveColumnId(StatusCategory category, Dictionary<Guid, string> columnIdByCategoryId, string fallbackColumnId)
        {
            if (columnIdByCategoryId is null)
            {
                return category?.Id.ToString();
            }

            if (category is not null && columnIdByCategoryId.TryGetValue(category.Id, out var columnId))
            {
                return columnId;
            }

            return fallbackColumnId;
        }

        /// <summary>
        /// Resolves the swimlane a card's class places it in: the board swimlane bound to the
        /// class, the synthetic "Other" swimlane when the class is not (or no longer)
        /// represented on a customized board, or the class id itself on the default,
        /// uncustomized board.
        /// </summary>
        /// <param name="classId">The card's class id.</param>
        /// <param name="swimlaneIdByClassId">
        /// The class-to-swimlane lookup of a customized board, or null on the default board.
        /// </param>
        /// <returns>The resolved swimlane id.</returns>
        private static string ResolveSwimlaneId(Guid classId, Dictionary<Guid, string> swimlaneIdByClassId)
        {
            if (swimlaneIdByClassId is null)
            {
                return classId.ToString();
            }

            return swimlaneIdByClassId.TryGetValue(classId, out var swimlaneId) ? swimlaneId : OtherSwimlaneId;
        }

        /// <summary>
        /// Resolves a client column/swimlane id (from a layout update payload) to the existing
        /// board row it addresses: first by business id, then by the transient client key a
        /// session-new row keeps until the next reload.
        /// </summary>
        /// <typeparam name="TRow">The board row type (<see cref="KanbanBoardColumn"/> or <see cref="KanbanBoardSwimlane"/>).</typeparam>
        /// <param name="id">The parsed business id, or <see cref="Guid.Empty"/> for a client-generated id.</param>
        /// <param name="key">The client key, or null when <paramref name="id"/> is a business id.</param>
        /// <param name="existingById">The board's existing rows, keyed by business id.</param>
        /// <param name="existingByKey">The board's existing rows that still carry a client key.</param>
        /// <returns>The matched existing row, or null when the row is genuinely new.</returns>
        private static TRow ResolveExisting<TRow>(Guid id, string key, Dictionary<Guid, TRow> existingById, Dictionary<string, TRow> existingByKey)
            where TRow : class
        {
            if (id != Guid.Empty && existingById.TryGetValue(id, out var byId))
            {
                return byId;
            }

            if (!string.IsNullOrEmpty(key) && existingByKey.TryGetValue(key, out var byKey))
            {
                return byKey;
            }

            return null;
        }

        /// <summary>
        /// Returns the color CSS class of the workflow status category a column is bound to, or
        /// the neutral fallback when the column is unbound (every category was already in use
        /// when it was added).
        /// </summary>
        /// <param name="categoryId">The category id a column is bound to, or null.</param>
        /// <returns>The CSS class.</returns>
        private static string ResolveCategoryColorCss(Guid? categoryId)
        {
            if (categoryId is not Guid id)
            {
                return "wx-color-secondary";
            }

            var category = ObjectBoardProjection.GetOrderedCategories().FirstOrDefault(c => c.Id == id);

            return category is not null ? ObjectBoardProjection.CategoryColorCss(category) : "wx-color-secondary";
        }

        /// <summary>
        /// Returns a non-empty display name, falling back to a default when the client cleared it.
        /// </summary>
        /// <param name="title">The title from the payload.</param>
        /// <param name="fallback">The fallback name.</param>
        /// <returns>The name to persist.</returns>
        private static string FallbackName(string title, string fallback)
        {
            return string.IsNullOrWhiteSpace(title) ? fallback : title;
        }

        /// <summary>
        /// Parses a client column/swimlane id into its business id. A client-generated id for a
        /// newly added row (not a GUID) resolves to <see cref="Guid.Empty"/>, signalling a fresh row.
        /// </summary>
        /// <param name="id">The client id.</param>
        /// <returns>The parsed GUID, or <see cref="Guid.Empty"/> for a new row.</returns>
        private static Guid ParseId(string id)
        {
            return Guid.TryParse(id, out var parsed) ? parsed : Guid.Empty;
        }

        /// <summary>
        /// Returns the transient client key for a column/swimlane: the client id of a
        /// session-new row (a non-GUID token), or null once the row is addressed by its
        /// business id.
        /// </summary>
        /// <param name="id">The client id.</param>
        /// <returns>The client key, or null for a row addressed by its business id.</returns>
        private static string ClientKey(string id)
        {
            return Guid.TryParse(id, out _) ? null : id;
        }

        /// <summary>
        /// Resolves an identity through a request-scoped cache.
        /// </summary>
        /// <param name="identityId">The identity id, or <see langword="null"/>.</param>
        /// <param name="identityById">The cache.</param>
        /// <returns>The identity, or <see langword="null"/>.</returns>
        private static Identity ResolveIdentity(Guid? identityId, Dictionary<Guid, Identity> identityById)
        {
            if (identityId is not Guid id)
            {
                return null;
            }

            if (!identityById.TryGetValue(id, out var identity))
            {
                identity = CoreHub.IdentityManager.GetIdentity(id);
                identityById[id] = identity;
            }

            return identity;
        }
    }
}
