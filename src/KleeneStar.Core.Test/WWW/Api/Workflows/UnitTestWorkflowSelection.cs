using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using Fields = KleeneStar.Core.WWW.Api._1_.Fields.Index;
using Selection = KleeneStar.Core.WWW.Api._1_.Workflows._classid_.Index;
using WorkflowEntity = KleeneStar.Model.Entities.Workflow;

namespace KleeneStar.Core.Test.WWW.Api.Workflows
{
    /// <summary>
    /// Checks the selection contract and name search used by the workflow field.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWorkflowSelection
    {
        private static readonly Guid BaseClassId = Guid.Parse("5E1EC700-0000-0000-0000-000000000002");
        private static readonly Guid ClassId = Guid.Parse("5E1EC700-0000-0000-0000-000000000003");
        private static readonly Guid ForeignClassId = Guid.Parse("5E1EC700-0000-0000-0000-000000000004");
        private static readonly Guid OwnId = Guid.Parse("5E1EC700-0000-0000-0000-000000000005");
        private static readonly Guid InheritedId = Guid.Parse("5E1EC700-0000-0000-0000-000000000006");
        private static readonly Guid ArchivedId = Guid.Parse("5E1EC700-0000-0000-0000-000000000007");
        private static readonly Guid ForeignId = Guid.Parse("5E1EC700-0000-0000-0000-000000000008");
        private static readonly Guid HeldId = Guid.Parse("5E1EC700-0000-0000-0000-000000000009");

        /// <summary>
        /// Verifies that an empty search lists the workflows and a partial name narrows the list.
        /// </summary>
        /// <param name="search">The text entered into the workflow picker.</param>
        /// <param name="expected">The expected names in alphabetical order.</param>
        [Theory]
        [InlineData("", "Compute Handover,Maintenance")]
        [InlineData("hAND", "Compute Handover")]
        [InlineData("missing", "")]
        public void SelectionFiltersWorkflowNames(string search, string expected)
        {
            // arrange
            var database = $"{nameof(SelectionFiltersWorkflowNames)}_{search}";
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var workspace = new Workspace { Key = "OPS", Name = "Operations" };
            var owner = new Class { Name = "Compute Node", WorkspaceId = workspace.Id };
            db.Workspaces.Add(workspace);
            db.Classes.Add(owner);
            db.Workflows.AddRange(
                new WorkflowEntity { Name = "Compute Handover", ClassId = owner.Id },
                new WorkflowEntity { Name = "Maintenance", ClassId = owner.Id });
            db.SaveChanges();
            var endpoint = new Selection();
            var filter = typeof(Selection).GetMethod("Filter", BindingFlags.Instance | BindingFlags.NonPublic,
                [typeof(string), typeof(IQuery<WorkflowEntity>), typeof(IRequest)]);

            // act
            var query = (IQuery<WorkflowEntity>)filter.Invoke(endpoint, [search, new Query<WorkflowEntity>(), null]);
            var names = CoreHub.WorkflowManager.GetWorkflows(query, db).Select(x => x.Name).Order();

            // validation
            Assert.IsAssignableFrom<RestApiSelection<WorkflowEntity>>(endpoint);
            Assert.Equal(expected, string.Join(",", names));
        }

        /// <summary>
        /// Verifies that the active workflows of the class and its base class are offered by name,
        /// and neither an inactive one nor one of another class.
        /// </summary>
        [Fact]
        public void SelectionOffersActiveWorkflowsOfTheClassChainByName()
        {
            // arrange
            Seed(nameof(SelectionOffersActiveWorkflowsOfTheClassChainByName));

            // act
            var ids = Offered(nameof(SelectionOffersActiveWorkflowsOfTheClassChainByName), false);

            // validation
            Assert.Equal([InheritedId, OwnId], ids);
        }

        /// <summary>
        /// Verifies that a request for chosen values also answers an inactive workflow a field
        /// holds, but no other inactive one and none of another class.
        /// </summary>
        [Fact]
        public void SelectionNamesTheWorkflowAFieldHolds()
        {
            // arrange
            Seed(nameof(SelectionNamesTheWorkflowAFieldHolds));

            // act
            var ids = Offered(nameof(SelectionNamesTheWorkflowAFieldHolds), true);

            // validation
            Assert.Equal([InheritedId, OwnId, HeldId], ids);
        }

        /// <summary>
        /// Verifies which workflow a field accepts on saving.
        /// </summary>
        /// <param name="workflow">The submitted workflow.</param>
        /// <param name="held">The workflow the field already holds.</param>
        /// <param name="accepted">Whether the reference may be stored.</param>
        [Theory]
        [InlineData("5E1EC700-0000-0000-0000-000000000005", null, true)]
        [InlineData("5E1EC700-0000-0000-0000-000000000006", null, true)]
        [InlineData("5E1EC700-0000-0000-0000-000000000007", null, false)]
        [InlineData("5E1EC700-0000-0000-0000-000000000008", null, false)]
        [InlineData("5E1EC700-0000-0000-0000-000000000009", "5E1EC700-0000-0000-0000-000000000009", true)]
        public void FieldAcceptsOnlyAssignableWorkflows(string workflow, string held, bool accepted)
        {
            // arrange
            Seed($"{nameof(FieldAcceptsOnlyAssignableWorkflows)}_{workflow}");
            var field = new Field { Name = "Status", ClassId = ClassId, WorkflowId = held is null ? null : Guid.Parse(held) };
            var payload = new RestApiCrudFormData { [nameof(Field.WorkflowId)] = workflow };
            var may = typeof(Fields).GetMethod("MayAssignWorkflow", BindingFlags.Static | BindingFlags.NonPublic);

            // act
            var result = may.Invoke(null, [field, payload, Guid.Parse(workflow)]);

            // validation
            Assert.Equal(accepted, result);
        }

        /// <summary>
        /// Seeds a class with a base class, their workflows and one of another class; one field
        /// holds an archived workflow.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var workspace = new Workspace { Key = "OPS", Name = "Operations" };
            db.Workspaces.Add(workspace);
            db.Classes.AddRange(
                new Class { Id = BaseClassId, Name = "Node", WorkspaceId = workspace.Id, AccessModifier = AccessModifier.Public },
                new Class { Id = ClassId, Name = "Compute Node", WorkspaceId = workspace.Id, AccessModifier = AccessModifier.Public, InheritedId = BaseClassId },
                new Class { Id = ForeignClassId, Name = "Ticket", WorkspaceId = workspace.Id, AccessModifier = AccessModifier.Public });
            db.Workflows.AddRange(
                new WorkflowEntity { Id = OwnId, Name = "Maintenance", ClassId = ClassId, State = WorkflowState.Active },
                new WorkflowEntity { Id = InheritedId, Name = "Handover", ClassId = BaseClassId, State = WorkflowState.Active },
                new WorkflowEntity { Id = ArchivedId, Name = "Retired", ClassId = ClassId, State = WorkflowState.Archived },
                new WorkflowEntity { Id = ForeignId, Name = "Triage", ClassId = ForeignClassId, State = WorkflowState.Active },
                new WorkflowEntity { Id = HeldId, Name = "Old", ClassId = ClassId, State = WorkflowState.Archived });
            db.Fields.Add(new Field { Name = "Status", ClassId = ClassId, WorkflowId = HeldId });
            db.SaveChanges();
        }

        /// <summary>
        /// Applies the rule of the selection of the class to the stored workflows.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        /// <param name="chosen">Whether chosen values are asked for.</param>
        /// <returns>The ids of the offered workflows in their order.</returns>
        private static Guid[] Offered(string database, bool chosen)
        {
            using var db = CoreHubFixture.CreateDbContext(database);
            var narrow = typeof(Selection).GetMethod("Narrow", BindingFlags.Static | BindingFlags.NonPublic);
            var query = (IQuery<WorkflowEntity>)narrow.Invoke(null, [new Query<WorkflowEntity>(), db, ClassId, chosen]);

            return [.. CoreHub.WorkflowManager.GetWorkflows(query, db).Select(x => x.Id)];
        }
    }
}
