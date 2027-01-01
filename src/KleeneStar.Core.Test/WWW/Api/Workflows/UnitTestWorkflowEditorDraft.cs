using KleeneStar.Core.Test;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.Test.WWW.Api.Workflows
{
    /// <summary>
    /// Tests the draft mode of the workflow designer
    /// (<see cref="KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditorDraft"/> together with
    /// <see cref="KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditor"/>): a draft is stored
    /// apart from the workflow, the designer opens on it, a stale save is refused, and the
    /// publication ends it.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWorkflowEditorDraft
    {
        private static readonly Guid WorkspaceId = Guid.Parse("D7AF0000-0000-0000-0000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("D7AF0000-0000-0000-0000-000000000002");
        private static readonly Guid WorkflowId = Guid.Parse("D7AF0000-0000-0000-0000-000000000003");
        private static readonly Guid CategoryId = Guid.Parse("D7AF0000-0000-0000-0000-000000000004");
        private static readonly Guid OpenId = Guid.Parse("D7AF0000-0000-0000-0000-000000000005");
        private static readonly Guid DoneId = Guid.Parse("D7AF0000-0000-0000-0000-000000000006");
        private static readonly Guid AdministratorId = Guid.Parse("D7AF0000-0000-0000-0000-000000000007");
        private static readonly Guid OutsiderId = Guid.Parse("D7AF0000-0000-0000-0000-000000000008");

        /// <summary>
        /// Seeds a workflow whose only state is "Open", a second status "Done" the class offers,
        /// an administrator and an outsider.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (db.Workflows.Any(x => x.Id == WorkflowId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-wd", Name = "main" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Ticket", WorkspaceId = WorkspaceId });
            db.StatusCategories.Add(new StatusCategory { Id = CategoryId, Name = "Open", Color = "#abcdef", IsDefault = true });
            db.Statuses.AddRange
            (
                new Status { Id = OpenId, Name = "Open", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active },
                new Status { Id = DoneId, Name = "Done", ClassId = ClassId, CategoryId = CategoryId, State = StatusState.Active }
            );
            db.Workflows.Add(new Model.Entities.Workflow
            {
                Id = WorkflowId,
                Name = "Approval",
                ClassId = ClassId,
                State = WorkflowState.Active,
                WorkflowStatuses = [new WorkflowStatus { StatusId = OpenId, X = 80, Y = 180, IsStart = true }]
            });

            var administrators = new Group { Id = Group.AdministratorsId, Name = "Admin" };
            db.Groups.Add(administrators);
            db.Identities.Add(new Identity
            {
                Id = AdministratorId,
                Name = "Administrator",
                UserName = "administrator",
                Email = "administrator@example.com",
                PasswordHash = "x",
                GroupMemberships = [new IdentityGroupMembership { Group = administrators }]
            });
            db.Identities.Add(new Identity { Id = OutsiderId, Name = "Outsider", UserName = "outsider", Email = "outsider@example.com", PasswordHash = "x" });

            db.SaveChanges();
        }

        /// <summary>
        /// Builds a definition with the states "Open" and "Done".
        /// </summary>
        /// <param name="revision">The draft revision the definition was edited on top of.</param>
        /// <returns>The definition.</returns>
        private static RestApiWorkflowResult Definition(int revision)
        {
            return new RestApiWorkflowResult
            {
                Id = WorkflowId.ToString(),
                DraftRevision = revision,
                States =
                [
                    new RestApiWorkflowState { Id = OpenId.ToString(), Label = "Open", X = 80, Y = 180, IsStart = true },
                    new RestApiWorkflowState { Id = DoneId.ToString(), Label = "Done", X = 300, Y = 180, IsEnd = true }
                ],
                Transitions = []
            };
        }

        /// <summary>
        /// Invokes a protected member of a sealed endpoint, unwrapping the reflection envelope.
        /// </summary>
        private static T Invoke<T>(object endpoint, string name, object[] args)
        {
            var method = endpoint.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(method);

            try
            {
                return (T)method.Invoke(endpoint, args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                throw ex.InnerException;
            }
        }

        /// <summary>
        /// Stores a draft as the given identity.
        /// </summary>
        private static RestApiWorkflowDraftItem Store(RestApiWorkflowResult workflow, Guid identityId)
        {
            using (CoreHub.SessionManager.BeginIdentity(identityId))
            {
                return Invoke<RestApiWorkflowDraftItem>(new KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditorDraft(), "StoreDraft", [WorkflowId.ToString(), workflow, null, null]);
            }
        }

        /// <summary>
        /// Checks that SQLite returns the same case sensitive state keys as the designer.
        /// </summary>
        [Fact]
        public void StateCatalogMatchesPickerIdsOnSqlite()
        {
            // arrange
            var name = nameof(StateCatalogMatchesPickerIdsOnSqlite);
            Seed(name);
            using var db = SqliteDbContextFactory.Create("Data Source=:memory:");
            db.Database.OpenConnection();
            db.Database.EnsureCreated();
            using var source = CoreHubFixture.CreateDbContext(name);
            db.Workspaces.AddRange(source.Workspaces.AsNoTracking());
            db.Classes.AddRange(source.Classes.AsNoTracking());
            db.StatusCategories.AddRange(source.StatusCategories.AsNoTracking());
            db.Statuses.AddRange(source.Statuses.AsNoTracking());
            db.Workflows.AddRange(source.Workflows.AsNoTracking());
            db.SaveChanges();
            using var actor = CoreHub.SessionManager.BeginIdentity(AdministratorId);
            var endpoint = new KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditorDraft();

            // act
            var catalog = Invoke<IEnumerable<RestApiWorkflowState>>(endpoint, "RetrieveStateCatalog",
                [WorkflowId.ToString(), db, null]);

            // validation
            Assert.Equal(Definition(0).States.Select(x => x.Id).Order(), catalog.Select(x => x.Id).Order());
        }

        /// <summary>
        /// A stored draft leaves the workflow untouched, and the designer opens on the draft.
        /// </summary>
        [Fact]
        public void StoreDraft_KeepsTheWorkflowAndTheDesignerOpensOnTheDraft()
        {
            var name = nameof(StoreDraft_KeepsTheWorkflowAndTheDesignerOpensOnTheDraft);
            Seed(name);

            Assert.Equal(1, Store(Definition(0), AdministratorId).Revision);

            using var db = CoreHubFixture.CreateDbContext(name);
            Assert.Single(db.Set<WorkflowStatus>().Where(x => x.WorkflowId == WorkflowId));

            using (CoreHub.SessionManager.BeginIdentity(AdministratorId))
            {
                var states = Invoke<IEnumerable<RestApiWorkflowState>>(new KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditor(), "RetrieveStates", [WorkflowId.ToString(), (IQueryContext)db, null]);

                Assert.Equal(["Open", "Done"], states.Select(x => x.Label));
            }
        }

        /// <summary>
        /// A save edited on top of a revision that is no longer the stored one is refused.
        /// </summary>
        [Fact]
        public void StoreDraft_RefusesAStaleRevision()
        {
            Seed(nameof(StoreDraft_RefusesAStaleRevision));

            Assert.NotNull(Store(Definition(0), AdministratorId));
            Assert.Null(Store(Definition(0), AdministratorId));
            Assert.Equal(2, Store(Definition(1), AdministratorId).Revision);
        }

        /// <summary>
        /// The publication applies the workflow and ends the draft.
        /// </summary>
        [Fact]
        public void Publication_EndsTheDraft()
        {
            var name = nameof(Publication_EndsTheDraft);
            Seed(name);

            Store(Definition(0), AdministratorId);

            using (var db = CoreHubFixture.CreateDbContext(name))
            using (CoreHub.SessionManager.BeginIdentity(AdministratorId))
            {
                Invoke<object>(new KleeneStar.Core.WWW.Api._1_.Workflows.WorkflowEditor(), "Update", [WorkflowId.ToString(), Definition(0), (IQueryContext)db, null]);
            }

            using var check = CoreHubFixture.CreateDbContext(name);
            Assert.Null(CoreHub.WorkflowManager.GetDraft(WorkflowId));
            Assert.Equal(2, check.Set<WorkflowStatus>().Count(x => x.WorkflowId == WorkflowId));
        }

        /// <summary>
        /// Someone who does not administer the class may not draft.
        /// </summary>
        [Fact]
        public void StoreDraft_RefusesAnOutsider()
        {
            Seed(nameof(StoreDraft_RefusesAnOutsider));

            Assert.Throws<RestApiRefusal>(() => Store(Definition(0), OutsiderId));
            Assert.Null(CoreHub.WorkflowManager.GetDraft(WorkflowId));
        }
    }
}
