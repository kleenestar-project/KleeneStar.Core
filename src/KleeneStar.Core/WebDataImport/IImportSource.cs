using WebExpress.WebCore.WebIcon;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// A kind of source a workspace imports objects from.
    /// </summary>
    /// <remarks>
    /// Every <b>public sealed</b> class implementing this contract with a public parameterless
    /// constructor, in any plugin, is offered by the import of a workspace
    /// (<see cref="WebManager.IImportSourceManager"/>). A source reads rows of named values;
    /// which of them becomes which attribute of an object is the mapping of the import.
    /// <para>
    /// A source runs with the rights of the host, and its settings are written by the
    /// administrator of a workspace, not of the installation. It must not reach what that
    /// person may not see: files stay below <see cref="ImportSourceContext.Directory"/>,
    /// addresses go through <see cref="ImportContent"/>, and credentials are the
    /// installation's (<see cref="ImportOptions"/>), never a setting of the import.
    /// </para>
    /// </remarks>
    public interface IImportSource
    {
        /// <summary>Gets the key stored with an import. Lower case, stable.</summary>
        string Key { get; }

        /// <summary>Gets the i18n key of the name.</summary>
        string Name { get; }

        /// <summary>Gets the i18n key of the description.</summary>
        string Description { get; }

        /// <summary>Gets the position among the sources.</summary>
        int Order { get; }

        /// <summary>Gets the icon the choice of the source carries.</summary>
        IIcon Icon => new IconDownload();

        /// <summary>
        /// Returns the settings the source asks for in a workspace.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The settings, in the order they are asked for.</returns>
        IReadOnlyList<ImportSetting> Settings(Workspace workspace);

        /// <summary>
        /// Reads the rows of the source.
        /// </summary>
        /// <param name="context">The settings and the surroundings of the read.</param>
        /// <returns>The columns and rows.</returns>
        /// <exception cref="ImportException">The source cannot be read.</exception>
        ImportData Read(ImportSourceContext context);
    }

    /// <summary>
    /// How a setting of a source is entered.
    /// </summary>
    public enum ImportSettingType
    {
        /// <summary>One line of text.</summary>
        Text,

        /// <summary>Several lines of text.</summary>
        Multiline,

        /// <summary>One of the offered choices.</summary>
        Choice
    }

    /// <summary>
    /// A setting a source asks for.
    /// </summary>
    public sealed class ImportSetting
    {
        /// <summary>Gets the key the value is stored under.</summary>
        public required string Key { get; init; }

        /// <summary>Gets the i18n key of the label.</summary>
        public required string Label { get; init; }

        /// <summary>Gets the i18n key of the help text.</summary>
        public string Help { get; init; }

        /// <summary>Gets how the value is entered.</summary>
        public ImportSettingType Type { get; init; }

        /// <summary>Gets whether a value is mandatory.</summary>
        public bool Required { get; init; }

        /// <summary>Gets the choices of a <see cref="ImportSettingType.Choice"/>, value and label.</summary>
        public IReadOnlyList<(string Value, string Label)> Choices { get; init; } = [];
    }

    /// <summary>
    /// What a source reads with.
    /// </summary>
    public sealed class ImportSourceContext
    {
        /// <summary>Gets the values of the settings, by key.</summary>
        public required IReadOnlyDictionary<string, string> Values { get; init; }

        /// <summary>Gets the workspace of the import.</summary>
        public required Workspace Workspace { get; init; }

        /// <summary>Gets the installation's options of the imports.</summary>
        public required ImportOptions Options { get; init; }

        /// <summary>Gets the directory files of this workspace may be read from.</summary>
        public required string Directory { get; init; }

        /// <summary>Gets the token that ends a read that takes too long.</summary>
        public CancellationToken Cancellation { get; init; }

        /// <summary>
        /// Returns the value of a setting, trimmed.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The value, or null when it is blank.</returns>
        public string Value(string key)
        {
            return Values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
        }
    }

    /// <summary>
    /// The rows of a source.
    /// </summary>
    public sealed class ImportData
    {
        /// <summary>Gets the names of the columns, in the order of the source.</summary>
        public required IReadOnlyList<string> Columns { get; init; }

        /// <summary>Gets the rows. A column a row lacks is empty.</summary>
        public required IReadOnlyList<IReadOnlyDictionary<string, string>> Rows { get; init; }
    }

    /// <summary>
    /// A message about an import, told in the reader's language: an i18n key and its arguments.
    /// </summary>
    /// <param name="Key">The i18n key.</param>
    /// <param name="Arguments">The arguments of the placeholders.</param>
    public sealed record ImportMessage(string Key, params string[] Arguments)
    {
        /// <summary>The prefix of the keys of the messages.</summary>
        public const string Prefix = "kleenestar.core:import.problem.";

        /// <summary>
        /// Creates the message of a problem.
        /// </summary>
        /// <param name="name">The last part of the key.</param>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The message.</returns>
        public static ImportMessage Problem(string name, params string[] arguments)
        {
            return new ImportMessage(Prefix + name, arguments);
        }

        /// <summary>
        /// Returns the text in a language.
        /// </summary>
        /// <param name="translate">Translates a key.</param>
        /// <returns>The text.</returns>
        public string Text(Func<string, string> translate)
        {
            var text = translate(Key) ?? Key;

            for (var i = 0; i < (Arguments?.Length ?? 0); i++)
            {
                text = text.Replace("{" + i + "}", Arguments[i]);
            }

            return text;
        }
    }

    /// <summary>
    /// A source or a row that cannot be taken.
    /// </summary>
    public sealed class ImportException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The last part of the i18n key.</param>
        /// <param name="arguments">The arguments.</param>
        public ImportException(string name, params string[] arguments)
            : base($"{name} {string.Join(" ", arguments)}".Trim())
        {
            Problem = ImportMessage.Problem(name, arguments);
        }

        /// <summary>Gets the message for the reader.</summary>
        public ImportMessage Problem { get; }
    }
}
