using KleeneStar.Core.Test;
using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;

namespace KleeneStar.Core.Test.WWW.Api.Forms
{
    /// <summary>
    /// Tests the draft mode of the form editor
    /// (<see cref="KleeneStar.Core.WWW.Api._1_.Forms.FormEditorDraft"/> together with
    /// <see cref="KleeneStar.Core.WWW.Api._1_.Forms.FormEditor"/>): a draft is stored apart from
    /// the form, the editor opens on it, a stale save is refused, and the publication ends it.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestFormEditorDraft
    {
        private static readonly Guid WorkspaceId = Guid.Parse("F0ED0000-0000-0000-0000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("F0ED0000-0000-0000-0000-000000000002");
        private static readonly Guid FormId = Guid.Parse("F0ED0000-0000-0000-0000-000000000003");
        private static readonly Guid TitleFieldId = Guid.Parse("F0ED0000-0000-0000-0000-000000000004");
        private static readonly Guid AdministratorId = Guid.Parse("F0ED0000-0000-0000-0000-000000000006");
        private static readonly Guid OutsiderId = Guid.Parse("F0ED0000-0000-0000-0000-000000000007");

        /// <summary>
        /// Seeds a class with one field, an empty form, an administrator and an outsider.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (db.Forms.Any(x => x.Id == FormId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-fd", Name = "workspace" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Ticket", WorkspaceId = WorkspaceId });
            db.Forms.Add(new Form { Id = FormId, Name = "Standard", FormType = FormType.Default, ClassId = ClassId });
            db.Fields.Add(new Field { Id = TitleFieldId, Name = "Title", FieldType = FieldType.Text, ClassId = ClassId, State = FieldState.Active });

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
        /// Builds a structure with one tab holding the title field.
        /// </summary>
        /// <param name="revision">The draft revision the structure was edited on top of.</param>
        /// <param name="tab">The name of the tab.</param>
        /// <returns>The structure.</returns>
        private static RestApiFormEditorItem Structure(int revision, string tab = "Details")
        {
            return new RestApiFormEditorItem
            {
                FormId = FormId.ToString(),
                FormName = "Standard",
                Version = 0,
                DraftRevision = revision,
                Tabs =
                [
                    new RestApiFormEditorTabItem
                    {
                        Id = "t1",
                        Name = tab,
                        Children = [new RestApiFormEditorFieldItem { Id = TitleFieldId.ToString(), Label = "Title", Type = "text" }]
                    }
                ]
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
        private static RestApiFormEditorDraftItem Store(RestApiFormEditorItem item, Guid identityId)
        {
            using (CoreHub.SessionManager.BeginIdentity(identityId))
            {
                return Invoke<RestApiFormEditorDraftItem>(new KleeneStar.Core.WWW.Api._1_.Forms.FormEditorDraft(), "StoreDraft", [FormId.ToString(), item, null, null]);
            }
        }

        /// <summary>
        /// A stored draft leaves the form untouched, and the editor opens on the draft.
        /// </summary>
        [Fact]
        public void StoreDraft_KeepsTheFormAndTheEditorOpensOnTheDraft()
        {
            Seed(nameof(StoreDraft_KeepsTheFormAndTheEditorOpensOnTheDraft));

            var stored = Store(Structure(0, "Drafted"), AdministratorId);

            Assert.NotNull(stored);
            Assert.Equal(1, stored.Revision);
            Assert.Empty(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs);

            using (CoreHub.SessionManager.BeginIdentity(AdministratorId))
            {
                var opened = Invoke<RestApiFormEditorItem>(new KleeneStar.Core.WWW.Api._1_.Forms.FormEditor(), "RetrieveItem", [FormId.ToString(), null, null]);

                Assert.Equal("Drafted", Assert.Single(opened.Tabs).Name);
                Assert.Equal(0, opened.DraftRevision);
            }
        }

        /// <summary>
        /// A save edited on top of a revision that is no longer the stored one is refused.
        /// </summary>
        [Fact]
        public void StoreDraft_RefusesAStaleRevision()
        {
            Seed(nameof(StoreDraft_RefusesAStaleRevision));

            Assert.NotNull(Store(Structure(0), AdministratorId));
            Assert.Null(Store(Structure(0, "Other"), AdministratorId));
            Assert.Equal(2, Store(Structure(1, "Later"), AdministratorId).Revision);
        }

        /// <summary>
        /// The publication applies the structure and ends the draft.
        /// </summary>
        [Fact]
        public void Publication_EndsTheDraft()
        {
            Seed(nameof(Publication_EndsTheDraft));

            Store(Structure(0, "Drafted"), AdministratorId);

            using (CoreHub.SessionManager.BeginIdentity(AdministratorId))
            {
                Invoke<RestApiFormEditorItem>(new KleeneStar.Core.WWW.Api._1_.Forms.FormEditor(), "UpdateItem", [FormId.ToString(), Structure(0, "Drafted"), null, null]);
            }

            Assert.Null(CoreHub.FormManager.GetDraft(FormId));
            Assert.Equal("Drafted", Assert.Single(CoreHub.FormManager.GetFormWithStructure(FormId).Tabs).Name);
        }

        /// <summary>
        /// Someone who does not administer the class may not draft.
        /// </summary>
        [Fact]
        public void StoreDraft_RefusesAnOutsider()
        {
            Seed(nameof(StoreDraft_RefusesAnOutsider));

            Assert.Throws<RestApiRefusal>(() => Store(Structure(0), OutsiderId));
            Assert.Null(CoreHub.FormManager.GetDraft(FormId));
        }

        /// <summary>
        /// A draft naming a field the class does not define is refused with the reason, as its
        /// publication would be.
        /// </summary>
        [Fact]
        public void StoreDraft_RefusesAnUnknownField()
        {
            Seed(nameof(StoreDraft_RefusesAnUnknownField));

            var item = Structure(0);
            item.Tabs.First().Children = [new RestApiFormEditorFieldItem { Id = "n1", Label = "Nothing", Type = "string" }];

            Assert.Throws<RestApiRefusal>(() => Store(item, AdministratorId));
        }
    }
}
