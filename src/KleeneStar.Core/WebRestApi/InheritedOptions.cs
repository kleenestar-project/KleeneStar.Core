using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Builds the options of the workspace inheritance selections.
    /// </summary>
    internal static class InheritedOptions
    {
        /// <summary>
        /// Turns candidate bases into selection options: abstract workspaces first and marked as
        /// such, then the others, each by name, with the workspace icon.
        /// </summary>
        /// <param name="workspaces">The candidate bases.</param>
        /// <param name="request">The request, for the culture of the abstract mark.</param>
        /// <returns>The options in display order.</returns>
        public static IReadOnlyList<RestApiSelectionItem> Create(IEnumerable<Workspace> workspaces, IRequest request)
        {
            return [.. workspaces
                .OrderByDescending(x => x.Abstract)
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Id,
                    Text = x.Abstract
                        ? I18N.Translate(request, "kleenestar.core:workspace.inherited.option.abstract", x.Name, x.Key)
                        : $"{x.Name} ({x.Key})",
                    Image = x.Icon?.Uri?.ToString(),
                    Color = TypeColorSelection.Primary.ToClass()
                })];
        }
    }
}
