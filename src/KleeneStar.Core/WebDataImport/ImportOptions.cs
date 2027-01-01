using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// A database the installation offers the imports of named workspaces.
    /// </summary>
    public sealed class ImportConnection
    {
        /// <summary>Gets or sets the provider: <c>Sqlite</c>, <c>SqlServer</c> or a registered invariant name.</summary>
        public string Provider { get; set; } = "Sqlite";

        /// <summary>Gets or sets the connection string. Keep passwords in environment variables.</summary>
        public string ConnectionString { get; set; }

        /// <summary>
        /// Gets or sets the keys of the workspaces that may use the connection, separated by
        /// commas; <c>*</c> for every workspace. Without it nobody may.
        /// </summary>
        public string Workspaces { get; set; }

        /// <summary>
        /// Checks whether a workspace may use the connection.
        /// </summary>
        /// <param name="workspaceKey">The key of the workspace.</param>
        /// <returns>True when it may.</returns>
        public bool Allows(string workspaceKey)
        {
            return (Workspaces ?? string.Empty)
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Any(x => x == "*" || string.Equals(x, workspaceKey, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// What the installation allows the imports of its workspaces
    /// (<c>Plugins:kleenestar.core:Import</c>).
    /// </summary>
    public sealed class ImportOptions
    {
        /// <summary>The name of the settings section.</summary>
        public const string Section = "Import";

        /// <summary>
        /// Gets or sets the directory import files are read from; every workspace reads from the
        /// subdirectory of its key. Relative paths are below the data directory of the host.
        /// </summary>
        public string Directory { get; set; } = "import";

        /// <summary>Gets or sets whether addresses of the host itself and link-local ones may be read.</summary>
        public bool AllowLocalAddresses { get; set; }

        /// <summary>Gets or sets the largest file or answer read, in megabytes.</summary>
        public int MaxSizeMegabytes { get; set; } = 32;

        /// <summary>Gets or sets the most rows one run takes.</summary>
        public int MaxRows { get; set; } = 10000;

        /// <summary>Gets or sets the databases offered, by name.</summary>
        public Dictionary<string, ImportConnection> Connections { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Reads the options from the plugin's settings.
        /// </summary>
        /// <param name="pluginSettings">The settings. May be null.</param>
        /// <returns>The options; the defaults where nothing is said.</returns>
        public static ImportOptions From(IConfiguration pluginSettings)
        {
            var options = new ImportOptions();

            pluginSettings?.GetSection(Section).Bind(options);

            return options;
        }
    }
}
