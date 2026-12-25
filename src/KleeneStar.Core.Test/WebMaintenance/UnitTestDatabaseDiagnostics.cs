using KleeneStar.Model;
using KleeneStar.Model.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KleeneStar.Core.Test.WebMaintenance
{
    /// <summary>
    /// Provides unit tests for what the database settings page reads about the database.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestDatabaseDiagnostics
    {
        /// <summary>
        /// Verifies that secrets of a connection string are masked and the rest is kept.
        /// </summary>
        [Fact]
        public void SecretsAreMasked()
        {
            // act
            var masked = ModelHub.MaskConnectionString("Server=db;User Id=app;Password=\"a;b\"");
            var plain = ModelHub.MaskConnectionString("Data Source=data/db/kleenestar.db");

            // validation
            Assert.DoesNotContain("a;b", masked);
            Assert.Contains("*****", masked);
            Assert.Contains("app", masked);
            Assert.Equal("Data Source=data/db/kleenestar.db", plain);
        }

        /// <summary>
        /// Verifies that a migrated sqlite file answers with its version, size, schema state and
        /// the rows of its tables.
        /// </summary>
        [Fact]
        public void DiagnosisReadsTheDatabase()
        {
            var previous = ModelHub.DatabaseSettings;
            var path = Path.Combine(Path.GetTempPath(), $"kleenestar-diagnostics-{Guid.NewGuid():N}.db");

            try
            {
                // arrange
                ModelHub.DatabaseSettings = new DatabaseSettings { ConnectionString = $"Data Source={path}" };

                using (var db = ModelHub.CreateDbContext())
                {
                    db.Database.Migrate();
                }

                // act
                var diagnostics = ModelHub.Diagnose();

                // validation
                Assert.True(diagnostics.Connected, diagnostics.Error);
                Assert.NotNull(diagnostics.ServerVersion);
                Assert.Equal(path, diagnostics.File);
                Assert.True(diagnostics.Size > 0);
                Assert.NotEmpty(diagnostics.AppliedMigrations);
                Assert.Empty(diagnostics.PendingMigrations);
                Assert.NotEmpty(diagnostics.Tables);
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                SqliteConnection.ClearAllPools();

                foreach (var file in new[] { path, $"{path}-wal", $"{path}-shm" })
                {
                    File.Delete(file);
                }
            }
        }
    }
}
