using KleeneStar.Model.Entities;
using System;
using System.IO;
using System.Linq;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// The drop zone a CSV file is uploaded with, and where the file is put: the import
    /// directory of the workspace.
    /// </summary>
    public static class ImportUpload
    {
        /// <summary>The source type the drop zone belongs to.</summary>
        public const string SourceType = "csv";

        /// <summary>
        /// Stores an uploaded file in a directory. A file of the same name is replaced, which is
        /// how new data is delivered.
        /// </summary>
        /// <param name="directory">The import directory of the workspace.</param>
        /// <param name="fileName">The name the client sent.</param>
        /// <param name="data">The content.</param>
        /// <param name="maxSizeMegabytes">The largest file taken.</param>
        /// <returns>The name the file is stored under.</returns>
        /// <exception cref="ImportException">The file is not taken.</exception>
        public static string Save(string directory, string fileName, byte[] data, int maxSizeMegabytes)
        {
            // the client names the file, never the place it goes to
            var name = (fileName ?? string.Empty).Split('/', '\\')[^1].Trim();
            var extension = Path.GetExtension(name);

            if (name.StartsWith('.')
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !(extension.Equals(".csv", StringComparison.OrdinalIgnoreCase) || extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ImportException("filetype", name);
            }

            if (data is not { Length: > 0 })
            {
                throw new ImportException("emptyfile", name);
            }

            if (data.Length > Math.Max(1, maxSizeMegabytes) * 1024L * 1024L)
            {
                throw new ImportException("toolarge");
            }

            var path = ImportContent.Resolve(directory, name);

            Directory.CreateDirectory(directory);

            if (new FileInfo(path) is { Exists: true, LinkTarget: not null })
            {
                throw new ImportException("outside", name);
            }

            // a run reading the file meanwhile sees the old or the new one, never half of it
            var part = path + "." + Guid.NewGuid().ToString("N") + ".part";

            try
            {
                File.WriteAllBytes(part, data);
                File.Move(part, path, true);
            }
            finally
            {
                File.Delete(part);
            }

            return name;
        }

        /// <summary>
        /// Builds the drop zone: the framework's upload control, posting to the upload endpoint.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <param name="definition">
        /// The import that takes the file over at once, the page being read again, or null to
        /// enter the name of the file into the field of the wizard.
        /// </param>
        /// <returns>The drop zone.</returns>
        public static IControl Zone(Workspace workspace, ImportDefinition definition)
        {
            var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Upload>()?
                .BindParameters(new global::KleeneStar.Core.WebParameter.WorkspaceKeyParameter(workspace.Key))?
                .ToString();

            if (definition is not null)
            {
                uri = $"{uri}?id={definition.Id}";
            }

            return new ControlUpload("import-upload")
            {
                Uri = _ => new UriEndpoint(uri),
                Accept = _ => ".csv,.txt",
                Multiple = _ => false,
                AutoUpload = _ => true,
                Placeholder = _ => "kleenestar.core:import.upload.placeholder",
                ReloadOnSuccess = _ => definition is not null,
                TargetField = _ => definition is null ? "setting_location" : null,
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Three)
            };
        }
    }
}
