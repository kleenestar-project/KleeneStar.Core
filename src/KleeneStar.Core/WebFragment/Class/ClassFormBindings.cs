using KleeneStar.Core.WebParameter;
using System;
using System.Collections.Generic;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Class
{
    /// <summary>
    /// The path variable bindings the class dialogs need for the services that are keyed by
    /// the workspace route parameter while the dialog itself is keyed by the class.
    /// </summary>
    /// <remarks>
    /// The edit and clone dialogs use a class route, while the name check uses a workspace
    /// route. The binding resolves the workspace key from the class addressed by the dialog.
    /// </remarks>
    internal static class ClassFormBindings
    {
        /// <summary>
        /// Builds the <c>workspacekey</c> binding for a dialog keyed by the class id.
        /// </summary>
        /// <param name="renderContext">The current render context, or null.</param>
        /// <returns>The bindings to apply, empty when no workspace is resolvable.</returns>
        public static IEnumerable<KeyValuePair<string, string>> WorkspaceKeyOfClass(IRenderControlContext renderContext)
        {
            var classParameter = renderContext?.Request?.GetParameter<ClassIdParameter>();

            if (classParameter is null)
            {
                return Array.Empty<KeyValuePair<string, string>>();
            }

            var @class = CoreHub.ClassManager?.GetClass(classParameter);

            if (string.IsNullOrEmpty(@class?.Workspace?.Key))
            {
                return Array.Empty<KeyValuePair<string, string>>();
            }

            return
            [
                new KeyValuePair<string, string>(WorkspaceKeyParameter.Key, @class.Workspace.Key)
            ];
        }
    }
}
