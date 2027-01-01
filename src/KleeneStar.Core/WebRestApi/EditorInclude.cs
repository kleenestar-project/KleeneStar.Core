using KleeneStar.Core.WebControl;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// What became of a page that is to be shown within another.
    /// </summary>
    public enum EditorIncludeState
    {
        /// <summary>
        /// Its content is shown.
        /// </summary>
        Shown,

        /// <summary>
        /// There is no such object, or none the reader may read.
        /// </summary>
        Missing,

        /// <summary>
        /// It is neither a document nor a blog post, or its content is a workbook.
        /// </summary>
        Unsupported,

        /// <summary>
        /// It is one of the pages it would be shown in.
        /// </summary>
        Circular,

        /// <summary>
        /// Too many pages lie around it.
        /// </summary>
        Depth
    }

    /// <summary>
    /// A page that is to be shown within another.
    /// </summary>
    /// <param name="State">What became of it.</param>
    /// <param name="Target">The page, or <see langword="null"/> when it is missing.</param>
    /// <param name="Document">Its content as an editor document, when it is shown.</param>
    public sealed record EditorIncludeResult(EditorIncludeState State, Model.Entities.Object Target = null, string Document = null);

    /// <summary>
    /// Finds the content of a document or a blog post for the add-on <c>ks-include</c>, which
    /// shows it within another page.
    /// </summary>
    /// <remarks>
    /// The content is read for whoever reads the page, not for its author: a page the reader may
    /// not open is as missing as one that does not exist. The content may hold the same add-on
    /// again; every page around it is named when the next one is asked for, so a page that would
    /// contain itself is told apart from one that is only nested deeply.
    /// </remarks>
    public static class EditorInclude
    {
        /// <summary>
        /// The number of pages shown within each other.
        /// </summary>
        public const int MaxDepth = 3;

        /// <summary>
        /// Finds a page to be shown.
        /// </summary>
        /// <param name="key">Its key.</param>
        /// <param name="page">The key or the id of the page the outermost add-on stands on, blank
        /// while that page is not stored yet.</param>
        /// <param name="around">The ids of the pages shown around it, the outermost first,
        /// without <paramref name="page"/>.</param>
        /// <returns>The page and what became of it.</returns>
        public static EditorIncludeResult Find(string key, string page, IReadOnlyCollection<Guid> around)
        {
            var target = string.IsNullOrWhiteSpace(key) ? null : CoreHub.ObjectManager.GetObjectByKey(key.Trim());

            if (target is null)
            {
                return new EditorIncludeResult(EditorIncludeState.Missing);
            }

            if (around.Contains(target.Id)
                || string.Equals(target.Key, page?.Trim(), StringComparison.OrdinalIgnoreCase)
                || (Guid.TryParse(page, out var id) && id == target.Id))
            {
                return new EditorIncludeResult(EditorIncludeState.Circular, target);
            }

            if (around.Count >= MaxDepth)
            {
                return new EditorIncludeResult(EditorIncludeState.Depth, target);
            }

            if (!IsPage(target))
            {
                return new EditorIncludeResult(EditorIncludeState.Unsupported, target);
            }

            return new EditorIncludeResult
            (
                EditorIncludeState.Shown,
                target,
                ProseText.IsEmpty(target.Description) ? null : ProseText.ToDocument(target.Description)
            );
        }

        /// <summary>
        /// Returns whether an object has a text another page can show: a document or a blog post,
        /// but no spreadsheet.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns><see langword="true"/> when it has.</returns>
        public static bool IsPage(Model.Entities.Object @object)
        {
            var isPage = string.Equals(@object.Kind, Model.Entities.ObjectKind.Document, StringComparison.OrdinalIgnoreCase)
                || string.Equals(@object.Kind, Model.Entities.ObjectKind.Blog, StringComparison.OrdinalIgnoreCase);

            return isPage && !WorkbookText.IsWorkbook(@object.Description);
        }

        /// <summary>
        /// Reads the ids of the pages around a page.
        /// </summary>
        /// <param name="value">The ids, separated by commas.</param>
        /// <returns>The ids; what is none is left out.</returns>
        public static IReadOnlyList<Guid> ParseAround(string value)
        {
            return [.. (value ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => Guid.TryParse(x, out var id) ? id : Guid.Empty)
                .Where(x => x != Guid.Empty)];
        }
    }
}
