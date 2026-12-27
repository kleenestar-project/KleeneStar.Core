using WebExpress.WebCore.WebIcon;
using KleeneStar.Model.Entities;
using Microsoft.Data.Sqlite;
using WebExpress.WebUI.WebIcon;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq;

namespace KleeneStar.Core.WebDataImport.Sources
{
    /// <summary>
    /// Imports the result of a query against a database the installation offers
    /// (<see cref="ImportOptions.Connections"/>). The workspace picks a connection by name and
    /// writes the query; address and credentials stay with the operator.
    /// </summary>
    /// <remarks>
    /// The query runs with the rights of the configured account, so that account should only
    /// read what the named workspaces may see. A SQLite database is opened read-only.
    /// </remarks>
    public sealed class DatabaseImportSource : IImportSource
    {
        /// <summary>Gets the key stored with an import.</summary>
        public string Key => "database";

        /// <summary>Gets the i18n key of the name.</summary>
        public string Name => "kleenestar.core:import.source.database";

        /// <summary>Gets the i18n key of the description.</summary>
        public string Description => "kleenestar.core:import.source.database.description";

        /// <summary>Gets the position among the sources.</summary>
        public int Order => 30;

        /// <summary>Gets the icon of the source.</summary>
        public IIcon Icon => new IconDatabase();

        /// <summary>
        /// Returns the settings the source asks for: the connections the workspace may use and
        /// the query.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The settings.</returns>
        public IReadOnlyList<ImportSetting> Settings(Workspace workspace)
        {
            var connections = CoreHub.ImportOptions.Connections
                .Where(x => x.Value.Allows(workspace?.Key))
                .Select(x => (x.Key, x.Key))
                .OrderBy(x => x.Item1, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return
            [
                new ImportSetting { Key = "connection", Label = "kleenestar.core:import.setting.connection", Help = "kleenestar.core:import.setting.connection.help", Type = ImportSettingType.Choice, Required = true, Choices = connections },
                new ImportSetting { Key = "query", Label = "kleenestar.core:import.setting.query", Help = "kleenestar.core:import.setting.query.help", Type = ImportSettingType.Multiline, Required = true }
            ];
        }

        /// <summary>
        /// Runs the query.
        /// </summary>
        /// <param name="context">The context of the read.</param>
        /// <returns>The columns and rows.</returns>
        public ImportData Read(ImportSourceContext context)
        {
            var name = context.Value("connection");
            var query = context.Value("query") ?? throw new ImportException("query");

            // asked again at every run: the operator may have withdrawn the connection
            if (name is null || !context.Options.Connections.TryGetValue(name, out var configured) || !configured.Allows(context.Workspace.Key))
            {
                throw new ImportException("connection", name ?? string.Empty);
            }

            try
            {
                using var connection = Open(configured);
                using var command = connection.CreateCommand();

                command.CommandText = query;
                command.CommandTimeout = 120;

                using var reader = command.ExecuteReader();
                var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
                var rows = new List<IReadOnlyDictionary<string, string>>();

                // one past the limit, so the run can say that the source holds more
                while (rows.Count <= context.Options.MaxRows && reader.Read())
                {
                    context.Cancellation.ThrowIfCancellationRequested();

                    var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                    for (var i = 0; i < columns.Count; i++)
                    {
                        row[columns[i]] = reader.IsDBNull(i) ? string.Empty : Text(reader.GetValue(i));
                    }

                    rows.Add(row);
                }

                return new ImportData { Columns = columns, Rows = rows };
            }
            catch (DbException ex)
            {
                throw new ImportException("database", ex.Message);
            }
        }

        /// <summary>
        /// Opens a configured connection.
        /// </summary>
        private static DbConnection Open(ImportConnection configured)
        {
            if (string.Equals(configured.Provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
            {
                var sqlite = new SqliteConnection(new SqliteConnectionStringBuilder(configured.ConnectionString) { Mode = SqliteOpenMode.ReadOnly }.ConnectionString);
                sqlite.Open();

                return sqlite;
            }

            // the SQL Server client is deployed with the SQL Server provider of the model; the
            // core does not reference it
            var factory = string.Equals(configured.Provider, "SqlServer", StringComparison.OrdinalIgnoreCase)
                ? Type.GetType("Microsoft.Data.SqlClient.SqlClientFactory, Microsoft.Data.SqlClient")?.GetField("Instance")?.GetValue(null) as DbProviderFactory
                : DbProviderFactories.TryGetFactory(configured.Provider ?? string.Empty, out var registered) ? registered : null;

            var connection = factory?.CreateConnection() ?? throw new ImportException("provider", configured.Provider ?? string.Empty);

            connection.ConnectionString = configured.ConnectionString;
            connection.Open();

            return connection;
        }

        private static string Text(object value)
        {
            return value switch
            {
                DateTime date => date.ToString("o", CultureInfo.InvariantCulture),
                bool flag => flag ? "true" : "false",
                byte[] bytes => Convert.ToBase64String(bytes),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture)
            };
        }
    }
}
