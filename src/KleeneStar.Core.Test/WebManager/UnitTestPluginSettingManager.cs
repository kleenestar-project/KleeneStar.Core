using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests the settings the plugins keep in the database: one value per plugin, name and
    /// workspace, which survives a restart and reads as nothing when it does not fit any more.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestPluginSettingManager
    {
        private const string PluginId = "test.plugin";

        private static readonly Guid WorkspaceId = Guid.Parse("C0C2C000-0000-4000-8000-000000000001");
        private static readonly Guid AdminId = Guid.Parse("C0C2C000-0000-4000-8000-000000000002");

        /// <summary>
        /// The value of the tests.
        /// </summary>
        private sealed class Limits
        {
            /// <summary>Gets or sets a number.</summary>
            public int Minimum { get; set; }
        }

        /// <summary>
        /// A setting of the installation and one of a workspace stand beside each other; a second
        /// write replaces the first, and both changes are told.
        /// </summary>
        [Fact]
        public void Set_KeepsOneValuePerPlace()
        {
            Seed(nameof(Set_KeepsOneValuePerPlace));

            var told = new List<PluginSetting>();
            CoreHub.PluginSettingManager.SettingUpdated += (_, x) => told.Add(x);

            CoreHub.PluginSettingManager.Set(PluginId, "limits", new Limits { Minimum = 1 }, AdminId);
            CoreHub.PluginSettingManager.Set(PluginId, "limits", new Limits { Minimum = 2 }, AdminId, WorkspaceId);
            CoreHub.PluginSettingManager.Set(PluginId, "limits", new Limits { Minimum = 3 }, Guid.Empty, WorkspaceId);

            Assert.Equal(1, CoreHub.PluginSettingManager.Get<Limits>(PluginId, "limits").Minimum);
            Assert.Equal(3, CoreHub.PluginSettingManager.Get<Limits>(PluginId, "limits", WorkspaceId).Minimum);
            Assert.Equal(2, CoreHub.PluginSettingManager.GetSettings(PluginId, "limits").Count);
            Assert.Null(CoreHub.PluginSettingManager.GetSetting(PluginId, "limits", WorkspaceId).UpdatedById);
            Assert.Null(CoreHub.PluginSettingManager.Get<Limits>("another.plugin", "limits"));
            Assert.Equal(3, told.Count);

            Assert.True(CoreHub.PluginSettingManager.Remove(PluginId, "limits", WorkspaceId));
            Assert.False(CoreHub.PluginSettingManager.Remove(PluginId, "limits", WorkspaceId));
            Assert.Null(CoreHub.PluginSettingManager.Get<Limits>(PluginId, "limits", WorkspaceId));
            Assert.Equal(1, CoreHub.PluginSettingManager.Get<Limits>(PluginId, "limits").Minimum);
        }

        /// <summary>
        /// A value an older or newer version of the plugin wrote in another shape reads as nothing.
        /// </summary>
        [Fact]
        public void Get_AnUnreadableValueIsNothing()
        {
            Seed(nameof(Get_AnUnreadableValueIsNothing));

            CoreHub.PluginSettingManager.Set(PluginId, "limits", new List<string> { "a" }, AdminId);

            Assert.Null(CoreHub.PluginSettingManager.Get<Limits>(PluginId, "limits"));
        }

        /// <summary>
        /// Seeds a workspace and an account.
        /// </summary>
        /// <param name="database">The database.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "SET", Name = "Settings" });
            db.Identities.Add(new Identity { Id = AdminId, Name = "admin", UserName = "admin", Email = "admin@example.com", PasswordHash = "x" });
            db.SaveChanges();
        }
    }
}
