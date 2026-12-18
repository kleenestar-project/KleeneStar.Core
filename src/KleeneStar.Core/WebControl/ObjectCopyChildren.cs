using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The sub-objects step of the copy wizard (<c>WebFragment/Object/ObjectCopyFormFragment</c>):
    /// the names of its inputs, shared with the endpoint that reads them
    /// (<c>/api/1/objects</c>, <c>Clone</c>), the reading of the payload and the detection of the
    /// sub-objects a copy would take along.
    /// </summary>
    public static class ObjectCopyChildren
    {
        /// <summary>
        /// The switch that takes the sub-objects along.
        /// </summary>
        public const string CopyField = "CopyChildren";

        /// <summary>
        /// The text the rename replaces.
        /// </summary>
        public const string FindField = "CopyRenameFind";

        /// <summary>
        /// The text put in its place.
        /// </summary>
        public const string ReplaceField = "CopyRenameReplace";

        /// <summary>
        /// The common prefix.
        /// </summary>
        public const string PrefixField = "CopyRenamePrefix";

        /// <summary>
        /// The common suffix.
        /// </summary>
        public const string SuffixField = "CopyRenameSuffix";

        /// <summary>
        /// The most sub-objects the preview of the step lists; the rest is counted.
        /// </summary>
        public const int PreviewLimit = 50;

        /// <summary>
        /// Takes the inputs of the step out of a copy payload, so neither the binding of the
        /// object nor the field values see them, and answers what they asked for.
        /// </summary>
        /// <param name="fieldMap">The payload; its keys arrive in lower case.</param>
        /// <param name="rename">The rename of the sub-objects, or <see langword="null"/> to keep
        /// their names.</param>
        /// <returns><see langword="true"/> when the sub-objects are to be copied along.</returns>
        public static bool Detach(RestApiCrudFormData fieldMap, out ObjectRename rename)
        {
            fieldMap.Detach(CopyField, out var copy);
            fieldMap.Detach(FindField, out var find);
            fieldMap.Detach(ReplaceField, out var replace);
            fieldMap.Detach(PrefixField, out var prefix);
            fieldMap.Detach(SuffixField, out var suffix);

            rename = ObjectRename.Of(find, replace, prefix, suffix);

            return IsChecked(copy);
        }

        /// <summary>
        /// Determines whether a submitted switch is on.
        /// </summary>
        /// <param name="value">The submitted value.</param>
        /// <returns><see langword="true"/> for <c>true</c>, <c>on</c> or <c>1</c>.</returns>
        public static bool IsChecked(string value)
        {
            return value?.Trim().ToLowerInvariant() is "true" or "on" or "1";
        }

        /// <summary>
        /// Returns the sub-objects a copy of an object takes along, as the copy run plans them:
        /// what is active and the caller sees below it (an archived object is left out with
        /// everything below it), parents before children, each with its depth below the object
        /// (1 for a direct child).
        /// </summary>
        /// <param name="object">The original.</param>
        /// <param name="mayWrite">Whether the caller may change an object.</param>
        /// <returns>The sub-objects in tree order; empty when there are none or the copy with
        /// contents would be refused.</returns>
        public static IReadOnlyList<(ObjectEntity Object, int Depth)> Detect(ObjectEntity @object, Func<ObjectEntity, bool> mayWrite)
        {
            if (@object is null || CoreHub.ObjectOperationManager is not { } operations)
            {
                return [];
            }

            var plan = operations.Plan(Model.Entities.ObjectOperationKinds.Copy, @object.Id, "contents", mayWrite);

            if (plan.Refused)
            {
                return [];
            }

            var below = plan.Items.Where(x => x.Id != @object.Id).ToList();
            var children = below.ToLookup(x => x.ParentId);
            var result = new List<(ObjectEntity, int)>(below.Count);

            // depth first, siblings by name, as a tree reads
            void Walk(Guid parentId, int depth)
            {
                foreach (var child in children[parentId].OrderBy(x => x.Summary, StringComparer.CurrentCultureIgnoreCase))
                {
                    result.Add((child, depth));
                    Walk(child.Id, depth + 1);
                }
            }

            Walk(@object.Id, 1);

            return result;
        }
    }
}
