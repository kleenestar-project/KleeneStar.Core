using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System.Text.Json;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests the values of the import wizard.
    /// </summary>
    public class UnitTestImportForm
    {
        /// <summary>
        /// Tests that the frequency choice decides kind and interval of the schedule.
        /// </summary>
        [Theory]
        [InlineData("manual", ImportScheduleKind.Manual, 60)]
        [InlineData("15", ImportScheduleKind.Interval, 15)]
        [InlineData("daily", ImportScheduleKind.Daily, 60)]
        [InlineData("weekly", ImportScheduleKind.Weekly, 60)]
        public void FrequencyDecidesTheSchedule(string frequency, ImportScheduleKind kind, int minutes)
        {
            var definition = new ImportDefinition();

            ImportForm.Apply(definition, new Dictionary<string, string> { ["frequency"] = frequency }, new Workspace());

            Assert.Equal(kind, definition.Schedule);
            Assert.Equal(minutes, definition.IntervalMinutes);
            Assert.Equal(frequency, ImportForm.Frequency(definition));
        }

        /// <summary>
        /// Tests that an uploaded file stays in the directory and only CSV and text are taken.
        /// </summary>
        [Fact]
        public void UploadStaysInItsDirectory()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ks-import-" + Guid.NewGuid().ToString("N"));

            try
            {
                var name = ImportUpload.Save(directory, "../..\\data.csv", [65], 1);
                ImportUpload.Save(directory, name, [66], 1);

                Assert.Equal("data.csv", name);
                Assert.Equal("B", File.ReadAllText(Path.Combine(directory, name)));
                Assert.Single(Directory.GetFiles(directory));
                Assert.Throws<ImportException>(() => ImportUpload.Save(directory, "tool.exe", [65], 1));
                Assert.Throws<ImportException>(() => ImportUpload.Save(directory, ".csv", [65], 1));
                Assert.Throws<ImportException>(() => ImportUpload.Save(directory, "empty.csv", [], 1));
                Assert.Throws<ImportException>(() => ImportUpload.Save(directory, "big.csv", new byte[1024 * 1024 + 1], 1));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Tests that a mapping is read back as it was posted, and that a payload without the
        /// mapping step leaves it alone.
        /// </summary>
        [Fact]
        public void MappingSurvivesTheForm()
        {
            var field = Guid.NewGuid();
            var definition = new ImportDefinition();
            var payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>
            (
                $$"""{ "keyColumn": ["id"], "map_summary": "title", "map_{{field}}": "city", "map_description": "", "state": "disabled" }"""
            );

            ImportForm.Apply(definition, ImportForm.Values(payload), new Workspace());
            ImportForm.Apply(definition, new Dictionary<string, string> { ["name"] = "Renamed" }, new Workspace());

            var map = ImportManager.ReadMap(definition.Mapping);

            Assert.Equal("id", definition.KeyColumn);
            Assert.False(definition.Enabled);
            Assert.Equal(2, map.Count);
            Assert.Equal("city", map[ImportManager.FieldTarget + field]);
            Assert.Equal("city", ImportForm.Of(definition)["map_" + field]);
        }
    }
}
