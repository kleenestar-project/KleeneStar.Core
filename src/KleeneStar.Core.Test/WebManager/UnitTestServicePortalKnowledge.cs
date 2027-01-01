using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Provides unit tests for the choice of the classes that form the knowledge base of a portal:
    /// naming a class opens its articles to the customers, so only an administrator does it, and
    /// only with a class whose objects are articles.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestServicePortalKnowledge
    {
        private static readonly Guid AdminId = Guid.Parse("5B1E7A10-7A10-4A10-8A10-5B1E7A100001");
        private static readonly Guid MemberId = Guid.Parse("5B1E7A10-7A10-4A10-8A10-5B1E7A100002");
        private static readonly Guid WorkspaceId = Guid.Parse("5B1E7A10-7A10-4A10-8A10-5B1E7A100003");
        private static readonly Guid PersonalId = Guid.Parse("5B1E7A10-7A10-4A10-8A10-5B1E7A100004");
        private static readonly Guid KnowledgeId = Guid.Parse("5B1E7A10-7A10-4A10-8A10-5B1E7A100005");

        /// <summary>
        /// Verifies that written documents of a workspace in use are offered, and only to an
        /// administrator.
        /// </summary>
        [Fact]
        public void GetKnowledgeClasses_OffersWrittenDocumentsOnly()
        {
            // arrange
            Seed(nameof(GetKnowledgeClasses_OffersWrittenDocumentsOnly));

            // act & validation
            Assert.Equal(KnowledgeId, Assert.Single(CoreHub.ServicePortalManager.GetKnowledgeClasses(AdminId)).Id);
            Assert.Empty(CoreHub.ServicePortalManager.GetKnowledgeClasses(MemberId));
            Assert.Empty(CoreHub.ServicePortalManager.GetKnowledgeClasses(Guid.Empty));
        }

        /// <summary>
        /// Verifies that the classes are stored with the portal, each once, and can be taken away.
        /// </summary>
        [Fact]
        public void SavePortal_StoresTheClasses()
        {
            // arrange
            Seed(nameof(SavePortal_StoresTheClasses));
            var manager = CoreHub.ServicePortalManager;

            // act
            var portal = manager.SavePortal(AdminId, Portal(Guid.Empty, KnowledgeId, KnowledgeId), null);

            // validation
            Assert.Equal([KnowledgeId], manager.GetServicePortal(portal.Id).KnowledgeClassIds);
            Assert.Equal(KnowledgeId, Assert.Single(manager.GetKnowledgeClasses(manager.GetServicePortal(portal.Id))).Id);

            manager.SavePortal(AdminId, Portal(portal.Id), null);

            Assert.Empty(manager.GetServicePortal(portal.Id).KnowledgeClassIds);
        }

        /// <summary>
        /// Verifies that a class is refused whose objects are no articles, and that nothing is
        /// stored then.
        /// </summary>
        /// <param name="name">The name of the class.</param>
        [Theory]
        [InlineData("Incident")]
        [InlineData("Record")]
        [InlineData("Sheet")]
        [InlineData("Base")]
        [InlineData("Retired")]
        [InlineData("Diary")]
        [InlineData(null)]
        public void SavePortal_RefusesOtherClasses(string name)
        {
            // arrange
            const string database = nameof(SavePortal_RefusesOtherClasses);
            Seed(database + name);

            using var db = CoreHubFixture.CreateDbContext(database + name);
            var id = name is null ? Guid.NewGuid() : db.Classes.Single(x => x.Name == name).Id;

            // act & validation
            Assert.Throws<ServicePortalRefusal>(() => CoreHub.ServicePortalManager.SavePortal(AdminId, Portal(Guid.Empty, KnowledgeId, id), null));
            Assert.Empty(CoreHub.ServicePortalManager.GetServicePortals());
        }

        /// <summary>
        /// Verifies that a class which is no candidate any more stays named while something else is
        /// saved, shows nothing meanwhile, and is not added to another portal.
        /// </summary>
        [Fact]
        public void SavePortal_KeepsAClassOfAnArchivedWorkspace()
        {
            // arrange
            const string database = nameof(SavePortal_KeepsAClassOfAnArchivedWorkspace);
            Seed(database);
            var manager = CoreHub.ServicePortalManager;
            var portal = manager.SavePortal(AdminId, Portal(Guid.Empty, KnowledgeId), null);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Single(x => x.Id == WorkspaceId).State = WorkspaceState.Archived;
                db.SaveChanges();
            }

            // act
            manager.SavePortal(AdminId, Portal(portal.Id, KnowledgeId), null);

            // validation
            Assert.Equal([KnowledgeId], manager.GetServicePortal(portal.Id).KnowledgeClassIds);
            Assert.Empty(manager.GetKnowledgeClasses(manager.GetServicePortal(portal.Id)));

            var other = Portal(Guid.Empty, KnowledgeId);
            other.Name = "Other";

            Assert.Throws<ServicePortalRefusal>(() => manager.SavePortal(AdminId, other, null));
        }

        /// <summary>
        /// Verifies that only an administrator opens a knowledge base.
        /// </summary>
        [Fact]
        public void SavePortal_IsLeftToAdministrators()
        {
            // arrange
            Seed(nameof(SavePortal_IsLeftToAdministrators));

            // act & validation
            Assert.Throws<ServicePortalRefusal>(() => CoreHub.ServicePortalManager.SavePortal(MemberId, Portal(Guid.Empty, KnowledgeId), null));
        }

        /// <summary>
        /// Describes a portal with a knowledge base.
        /// </summary>
        private static ServicePortal Portal(Guid id, params Guid[] classes)
        {
            return new ServicePortal { Id = id, Name = "Help", KnowledgeClassIds = [.. classes] };
        }

        /// <summary>
        /// Seeds an administrator, a member and one class of every sort.
        /// </summary>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            var administrators = new Group { Id = Group.AdministratorsId, Name = "Admin" };
            db.Groups.Add(administrators);
            db.Identities.Add(new Identity { Id = AdminId, Name = "Admin", UserName = "root", Email = "root@example.com", PasswordHash = "x", GroupMemberships = [new IdentityGroupMembership { Group = administrators }] });
            db.Identities.Add(new Identity { Id = MemberId, Name = "Member", UserName = "member", Email = "member@example.com", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "KB", Name = "Desk" });
            db.Workspaces.Add(new Workspace { Id = PersonalId, Key = "ME", Name = "Member's own", OwnerId = MemberId });

            void Add(string name, string kind, Action<Class> change = null, Guid? id = null)
            {
                var cls = new Class { Id = id ?? Guid.NewGuid(), Name = name, Kind = kind, WorkspaceId = WorkspaceId };

                change?.Invoke(cls);
                db.Classes.Add(cls);
            }

            Add("Knowledge", ObjectKind.Document, id: KnowledgeId);
            Add("Incident", ObjectKind.Issue);
            Add("Record", ObjectKind.Document, x => x.Renderer = ObjectRenderer.Form);
            Add("Sheet", ObjectKind.Document, x => x.Renderer = ObjectRenderer.Spreadsheet);
            Add("Base", ObjectKind.Document, x => x.IsAbstract = true);
            Add("Retired", ObjectKind.Document, x => x.State = ClassState.Archived);
            Add("Diary", ObjectKind.Document, x => x.WorkspaceId = PersonalId);
            db.SaveChanges();
        }
    }
}
