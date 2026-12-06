using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FieldEntity = KleeneStar.Model.Entities.Field;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Resolves Cascading option paths while preserving the identity of each option.
    /// </summary>
    internal static class FieldOptionHierarchy
    {
        /// <summary>
        /// Reads a parent mapping for options that exist in the field and verifies that it is acyclic.
        /// </summary>
        /// <param name="field">The field whose options are available as parents and children.</param>
        /// <param name="parents">The valid parent mapping, or an empty mapping when validation fails.</param>
        /// <returns>True when the mapping is valid or empty.</returns>
        internal static bool TryRead(FieldEntity field, out IReadOnlyDictionary<string, string> parents)
        {
            parents = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(field.OptionParents))
            {
                return true;
            }

            Dictionary<string, string> parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(field.OptionParents);
            }
            catch (JsonException)
            {
                return false;
            }

            var options = (field.Options ?? []).ToHashSet(StringComparer.Ordinal);
            if (parsed is null || parsed.Any(entry => !options.Contains(entry.Key)
                || string.IsNullOrWhiteSpace(entry.Value) || !options.Contains(entry.Value)))
            {
                return false;
            }

            foreach (var child in parsed.Keys)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                for (var node = child; parsed.TryGetValue(node, out var parent); node = parent)
                {
                    if (!visited.Add(node))
                    {
                        return false;
                    }
                }
            }

            parents = parsed;
            return true;
        }

        /// <summary>
        /// Resolves the current path of a stored cascading selection when the hierarchy changes.
        /// </summary>
        /// <param name="field">The field containing the current options.</param>
        /// <param name="data">The stored path.</param>
        /// <returns>The current path, or the original path when the last option is unavailable.</returns>
        internal static string[] ResolvePath(FieldEntity field, string data)
        {
            var stored = (data ?? string.Empty).Split([';', ','],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (stored.Length == 0 || !(field.Options ?? []).Contains(stored[^1], StringComparer.Ordinal))
            {
                return stored;
            }

            TryRead(field, out var parents);
            var path = new Stack<string>();
            path.Push(stored[^1]);
            while (parents.TryGetValue(path.Peek(), out var parent))
            {
                path.Push(parent);
            }
            return [.. path];
        }
    }
}
