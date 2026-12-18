using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Renames the objects a copy produces in one action: a text replaced, then a common prefix
    /// put in front and a common suffix appended (<c>kleenestar.hierarchy.md</c>, recursive
    /// operations).
    /// </summary>
    /// <remarks>
    /// The parts are independent and may be combined; a part left empty does nothing. The text is
    /// replaced exactly as written (case-sensitive, every occurrence). A name that would come out
    /// blank keeps the original, because an object is never stored without a summary.
    /// </remarks>
    /// <param name="Find">The text to replace, or empty for none.</param>
    /// <param name="Replace">The text put in its place (empty removes it).</param>
    /// <param name="Prefix">The text put in front of every name, or empty.</param>
    /// <param name="Suffix">The text appended to every name, or empty.</param>
    public sealed record ObjectRename(string Find, string Replace, string Prefix, string Suffix)
    {
        /// <summary>
        /// Gets whether the rename changes nothing.
        /// </summary>
        public bool IsEmpty => string.IsNullOrEmpty(Find) && string.IsNullOrEmpty(Prefix) && string.IsNullOrEmpty(Suffix);

        /// <summary>
        /// Returns a rename of the given parts, or <see langword="null"/> when it would change nothing.
        /// </summary>
        /// <param name="find">The text to replace.</param>
        /// <param name="replace">The text put in its place.</param>
        /// <param name="prefix">The common prefix.</param>
        /// <param name="suffix">The common suffix.</param>
        /// <returns>The rename, or <see langword="null"/>.</returns>
        public static ObjectRename Of(string find, string replace, string prefix, string suffix)
        {
            var rename = new ObjectRename(find ?? string.Empty, replace ?? string.Empty, prefix ?? string.Empty, suffix ?? string.Empty);

            return rename.IsEmpty ? null : rename;
        }

        /// <summary>
        /// Applies the rename to a name.
        /// </summary>
        /// <param name="summary">The name of the original.</param>
        /// <returns>The name of the copy; the original when the result would be blank.</returns>
        public string Apply(string summary)
        {
            var result = summary ?? string.Empty;

            if (!string.IsNullOrEmpty(Find))
            {
                result = result.Replace(Find, Replace ?? string.Empty, StringComparison.Ordinal);
            }

            result = (Prefix ?? string.Empty) + result + (Suffix ?? string.Empty);

            return string.IsNullOrWhiteSpace(result) ? summary : result;
        }
    }
}
