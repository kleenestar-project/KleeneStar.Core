using KleeneStar.Core.WebIdentity;
using KleeneStar.Model.Entities;
using System.Text;
using WebExpress.WebCore.WebMessage;
using EmployeesApi = global::KleeneStar.Core.WWW.Api._1_.Employees.Index;

namespace KleeneStar.Core.Test.WWW.Api
{
    /// <summary>
    /// Tests the write side of the employee directory: it names the line managers approvals ask,
    /// so it ends only when an administrator empties the selection.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEmployeesEndpoint
    {
        private static readonly Guid WorkspaceId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000201");
        private static readonly Guid ClassId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000202");
        private static readonly Guid AccountId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000203");
        private static readonly Guid ManagerId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000204");

        /// <summary>
        /// Creates the class of the employees, saves the directory and signs an administrator in.
        /// </summary>
        /// <param name="name">The name of the test.</param>
        /// <returns>The fixture.</returns>
        private static SecondFactorFixture Seed(string name)
        {
            var fixture = new SecondFactorFixture(name) { Confirmed = true };
            var administrator = SecondFactorFixture.Add("administrator");

            if (CoreHub.GroupManager.GetGroup(Group.AdministratorsId) is null)
            {
                CoreHub.GroupManager.Add(new Group { Id = Group.AdministratorsId, Name = "Administrators", State = GroupState.Active });
            }

            CoreHub.GroupManager.ChangeMembers(Group.AdministratorsId, [administrator.Id], []);
            CoreHub.WorkspaceManager.Add(new Workspace { Id = WorkspaceId, Key = "EMP", Name = "Personal" });
            CoreHub.ClassManager.Add(new Class { Id = ClassId, Name = "Employee", WorkspaceId = WorkspaceId });
            CoreHub.FieldManager.Add(new Field { Id = AccountId, Name = "Account", ClassId = ClassId, FieldType = FieldType.User, State = FieldState.Active });
            CoreHub.FieldManager.Add(new Field { Id = ManagerId, Name = "Manager", ClassId = ClassId, FieldType = FieldType.User, State = FieldState.Active });
            EmployeeDirectory.Save(new EmployeeDirectorySettings { ClassId = ClassId, AccountFieldId = AccountId, ManagerFieldId = ManagerId }, administrator.Id);
            fixture.Caller = administrator;

            return fixture;
        }

        /// <summary>
        /// Saves a body.
        /// </summary>
        /// <param name="body">The body as it is sent.</param>
        /// <returns>The status.</returns>
        private static int Put(string body)
        {
            var request = SecondFactorFixture.Post(new { }, "PUT");

            typeof(Request).GetProperty(nameof(Request.Content)).SetValue(request, Encoding.UTF8.GetBytes(body));

            return new EmployeesApi().Update(request).Status;
        }

        /// <summary>
        /// A body that is broken, empty or names no class is refused and changes nothing.
        /// </summary>
        /// <param name="body">The body.</param>
        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("{}")]
        [InlineData("{\"classId\": ")]
        [InlineData("{\"classId\": null}")]
        [InlineData("{\"classId\": \"not an id\"}")]
        [InlineData("{\"classId\": \"00000000-0000-0000-0000-000000000000\"}")]
        [InlineData("{\"accountFieldId\": \"E5E5E5E5-0000-4000-8000-000000000203\"}")]
        public void Update_RefusesWhatNamesNoClass(string body)
        {
            using var fixture = Seed(nameof(Update_RefusesWhatNamesNoClass) + body.Length);

            Assert.Equal(400, Put(body));
            Assert.Equal(ClassId, EmployeeDirectory.Settings?.ClassId);
            Assert.Equal(ManagerId, EmployeeDirectory.Settings?.ManagerFieldId);
        }

        /// <summary>
        /// The emptied selection, as the form posts it, ends the directory.
        /// </summary>
        [Fact]
        public void Update_TheEmptiedSelectionEndsTheDirectory()
        {
            using var fixture = Seed(nameof(Update_TheEmptiedSelectionEndsTheDirectory));

            Assert.Equal(200, Put("{\"classId\": \"\", \"accountFieldId\": \"\", \"managerFieldId\": \"\"}"));
            Assert.Null(EmployeeDirectory.Settings);
        }
    }
}
