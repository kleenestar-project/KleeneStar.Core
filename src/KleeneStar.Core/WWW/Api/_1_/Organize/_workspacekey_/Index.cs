using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using WorkspaceEntity = KleeneStar.Model.Entities.Workspace;

namespace KleeneStar.Core.WWW.Api._1_.Organize._workspacekey_
{
    /// <summary>
    /// The object hierarchy of a workspace for the organize dialog, a
    /// <see cref="WebExpress.WebApp.WebControl.ControlDataHierarchyEditor"/>. WebExpress's
    /// <see cref="RestApiHierarchyEditor{TIndexItem}"/> speaks the protocol (levels in pages,
    /// search with paths, reveal, moves of many nodes each on its own) and keeps the rules every
    /// hierarchy shares; this endpoint answers from the objects of the workspace.
    /// </summary>
    /// <remarks>
    /// Every read goes through <see cref="IObjectManager"/>, so security levels and content
    /// visibility bite; counting and paging happen in the database. A node is an object: label
    /// its key, description its summary, icon its class icon, parent its visible parent
    /// (<see langword="null"/> at the top level) and children the number of its readable children.
    /// The top level holds the objects without a parent and those whose parent the caller may not
    /// read; the home page of the workspace is no node. A level is ordered by key number (key
    /// length, then key); the search (<c>?q=</c>) matches key or summary. A move goes through
    /// <see cref="ObjectMove.Attempt"/> - authorization, hierarchy rules and lock as for
    /// <c>/api/1/objects/move</c> - and the change notices of one move are announced together.
    /// An unknown workspace answers empty levels and refuses every node.
    /// </remarks>
    [WorkspaceKeySegment]
    [Title("kleenestar.core:workspace.organize.title")]
    [Cache]
    [WriteScope(Model.Entities.AccessTokenScope.WriteTickets)]
    public sealed class Index : RestApiHierarchyEditor<ObjectEntity>
    {
        /// <summary>
        /// The workspace of a request, resolved once however many nodes a request touches.
        /// </summary>
        private static readonly ConditionalWeakTable<IRequest, StrongBox<WorkspaceEntity>> _workspaces = [];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Returns a page of the children of an object, or of the top level.
        /// </summary>
        /// <param name="parentId">The parent object, or <see langword="null"/> for the top level.</param>
        /// <param name="offset">The position of the first node of the page.</param>
        /// <param name="limit">The size of the page.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The page with the number of nodes of the whole level.</returns>
        protected override RestApiHierarchyEditorPage RetrieveLevel(string parentId, int offset, int limit, IQueryContext context, IRequest request)
        {
            var workspace = ResolveWorkspace(request);
            var parent = parentId is null ? null : Read(parentId, workspace);

            if (workspace is null || (parentId is not null && parent is null))
            {
                return new RestApiHierarchyEditorPage();
            }

            var total = CoreHub.ObjectManager.CountObjects(LevelQuery(workspace, parent));
            var objects = CoreHub.ObjectManager.GetObjects(Ordered(LevelQuery(workspace, parent)).WithPaging(offset, limit)).ToList();

            return new RestApiHierarchyEditorPage
            {
                Items = Nodes(workspace, objects, _ => parent?.Id),
                Total = total
            };
        }

        /// <summary>
        /// Returns a page of the objects whose key or summary contains a text, each with its path.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="offset">The position of the first match of the page.</param>
        /// <param name="limit">The size of the page.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The page with the number of all matches.</returns>
        protected override RestApiHierarchyEditorPage Search(string text, int offset, int limit, IQueryContext context, IRequest request)
        {
            var workspace = ResolveWorkspace(request);

            if (workspace is null)
            {
                return new RestApiHierarchyEditorPage();
            }

            IQuery<ObjectEntity> Matches()
            {
                var lower = text.ToLowerInvariant();

                return Workspace(workspace)
                    .Where(x => (x.Key != null && x.Key.ToLower().Contains(lower)) || (x.Summary != null && x.Summary.ToLower().Contains(lower)));
            }

            var total = CoreHub.ObjectManager.CountObjects(Matches());
            var objects = CoreHub.ObjectManager.GetObjects(Ordered(Matches()).WithPaging(offset, limit)).ToList();
            var paths = objects.ToDictionary(x => x.Id, x => Ancestry(x, workspace));
            var nodes = Nodes(workspace, objects, x => paths[x.Id].LastOrDefault()?.Id);

            // the path is known from the ancestry already, so the base need not walk it node by node
            foreach (var node in nodes)
            {
                node.Path = [.. paths[Guid.Parse(node.Id)].Select(x => new RestApiHierarchyEditorPathItem
                {
                    Id = x.Id.ToString(),
                    Label = x.Key,
                    Description = x.Summary
                })];
            }

            return new RestApiHierarchyEditorPage
            {
                Items = nodes,
                Total = total
            };
        }

        /// <summary>
        /// Returns an object of the workspace as a node with its visible parent.
        /// </summary>
        /// <param name="id">The object id.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The node, or <see langword="null"/> when the object is unknown, unreadable, of another workspace or the home page.</returns>
        protected override RestApiHierarchyEditorNode RetrieveNode(string id, IQueryContext context, IRequest request)
        {
            var workspace = ResolveWorkspace(request);
            var @object = Read(id, workspace);

            return @object is null
                ? null
                : Nodes(workspace, [@object], x => VisibleParent(x, workspace)?.Id).Single();
        }

        /// <summary>
        /// Moves an object below another, or to the top level, as <c>/api/1/objects/move</c> does.
        /// </summary>
        /// <param name="node">The node to move.</param>
        /// <param name="parent">The new parent, or <see langword="null"/> for the top level.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns><see langword="null"/> when the object was moved; otherwise the reason it was not.</returns>
        protected override string MoveNode(RestApiHierarchyEditorNode node, RestApiHierarchyEditorNode parent, IQueryContext context, IRequest request)
        {
            var workspace = ResolveWorkspace(request);
            var @object = Read(node.Id, workspace);
            var target = parent is null ? null : Read(parent.Id, workspace);

            if (@object is null || (parent is not null && target is null))
            {
                return "The object does not exist.";
            }

            var result = ObjectMove.Attempt(@object, target, default, request);

            return result.Status == 200 ? null : result.Error ?? "The move was refused.";
        }

        /// <summary>
        /// Announces the changes of one move to the other open pages once, not once per object.
        /// </summary>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The batch of the change notices.</returns>
        protected override IDisposable BeginMove(IQueryContext context, IRequest request)
        {
            return ObjectChangeNotices.Batch();
        }

        /// <summary>
        /// Turns objects into nodes, with the number of their readable children.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="objects">The objects.</param>
        /// <param name="parentOf">The visible parent per object; <see langword="null"/> for the top level.</param>
        /// <returns>The nodes.</returns>
        private static List<RestApiHierarchyEditorNode> Nodes(WorkspaceEntity workspace, IReadOnlyList<ObjectEntity> objects, Func<ObjectEntity, Guid?> parentOf)
        {
            if (objects.Count == 0)
            {
                return [];
            }

            var ids = objects.Select(x => x.Id).ToList();
            var children = CoreHub.ObjectManager.CountChildren(Workspace(workspace)
                .Where(x => x.ParentId != null && ids.Contains(x.ParentId.Value)));

            return [.. objects.Select(x => new RestApiHierarchyEditorNode
            {
                Id = x.Id.ToString(),
                Label = x.Key,
                Description = x.Summary,
                Icon = ObjectIcon.Resolve(x)?.Uri?.ToString(),
                Uri = CoreHub.ObjectKindManager.ResolveDetailUri(x)?.ToString(),
                Parent = parentOf(x)?.ToString(),
                Children = children.TryGetValue(x.Id, out var count) ? count : 0
            })];
        }

        /// <summary>
        /// Returns the query of a level: the children of a parent, or the top level - the objects
        /// without a parent and those whose parent the caller may not read.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="parent">The parent, or <see langword="null"/> for the top level.</param>
        /// <returns>The query, without order and paging.</returns>
        private static IQuery<ObjectEntity> LevelQuery(WorkspaceEntity workspace, ObjectEntity parent)
        {
            if (parent is not null)
            {
                var parentId = parent.Id;

                return Workspace(workspace).Where(x => x.ParentId == parentId);
            }

            var hidden = HiddenParents(workspace);

            return hidden.Count == 0
                ? Workspace(workspace).Where(x => x.ParentId == null)
                : Workspace(workspace).Where(x => x.ParentId == null || hidden.Contains(x.ParentId.Value));
        }

        /// <summary>
        /// Returns the parents the caller may not read (or that are no node of the tree) of
        /// objects the caller may read: their children stand at the top level.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The ids of the hidden parents.</returns>
        private static List<Guid> HiddenParents(WorkspaceEntity workspace)
        {
            var parents = CoreHub.ObjectManager.GetParentIds(new Query<ObjectEntity>()
                .WhereEquals(x => x.WorkspaceId, workspace.Id));

            if (parents.Count == 0)
            {
                return [];
            }

            var visible = Workspace(workspace).Where(x => parents.Contains(x.Id));
            var readable = CoreHub.ObjectManager.GetObjectIds(visible).ToHashSet();

            return [.. parents.Where(x => !readable.Contains(x))];
        }

        /// <summary>
        /// Returns the query of the readable nodes of a workspace: its objects without the home page.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The query.</returns>
        private static IQuery<ObjectEntity> Workspace(WorkspaceEntity workspace)
        {
            var query = new Query<ObjectEntity>().WhereEquals(x => x.WorkspaceId, workspace.Id);

            return workspace.HomeId is Guid home
                ? query.Where(x => x.Id != home)
                : query;
        }

        /// <summary>
        /// Orders a query by key number: shorter keys first, then by key.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>The ordered query.</returns>
        private static IQuery<ObjectEntity> Ordered(IQuery<ObjectEntity> query)
        {
            return query
                .OrderByAsc(x => x.Key.Length)
                .ThenByAsc(x => x.Key);
        }

        /// <summary>
        /// Returns the visible ancestors of an object within the tree, root first, without the object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The ancestors.</returns>
        private static List<ObjectEntity> Ancestry(ObjectEntity @object, WorkspaceEntity workspace)
        {
            var chain = ObjectHierarchy.GetVisibleAncestry(@object).ToList();

            chain.RemoveAt(chain.Count - 1);

            // the tree starts below the home page and below any object of another workspace
            var start = chain.FindLastIndex(x => x.WorkspaceId != workspace.Id || x.Id == workspace.HomeId);

            return start < 0 ? chain : chain[(start + 1)..];
        }

        /// <summary>
        /// Resolves the workspace of the route, once per request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The workspace, or <see langword="null"/>.</returns>
        private static WorkspaceEntity ResolveWorkspace(IRequest request)
        {
            if (request is null)
            {
                return null;
            }

            return _workspaces.GetValue(request, x => new StrongBox<WorkspaceEntity>(
                CoreHub.WorkspaceManager.GetWorkspaceByKey(x.GetParameter<WorkspaceKeyParameter>()?.Value))).Value;
        }

        /// <summary>
        /// Reads a node of the workspace through the object manager.
        /// </summary>
        /// <param name="id">The object id.</param>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The object, or <see langword="null"/> when it is unknown, unreadable, of another workspace or the home page.</returns>
        private static ObjectEntity Read(string id, WorkspaceEntity workspace)
        {
            return workspace is not null && Guid.TryParse(id, out var guid) ? Read(guid, workspace) : null;
        }

        /// <summary>
        /// Reads a node of the workspace through the object manager.
        /// </summary>
        /// <param name="id">The object id.</param>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The object, or <see langword="null"/> when it is unknown, unreadable, of another workspace or the home page.</returns>
        private static ObjectEntity Read(Guid id, WorkspaceEntity workspace)
        {
            var @object = CoreHub.ObjectManager.GetObject(id);

            return @object?.WorkspaceId == workspace.Id && @object.Id != workspace.HomeId ? @object : null;
        }

        /// <summary>
        /// Returns the parent of an object when it is a node the caller may read.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The parent, or <see langword="null"/> at the top level.</returns>
        private static ObjectEntity VisibleParent(ObjectEntity @object, WorkspaceEntity workspace)
        {
            return @object?.ParentId is Guid parentId ? Read(parentId, workspace) : null;
        }
    }
}
