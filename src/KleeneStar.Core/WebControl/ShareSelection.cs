using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Builds the two fields of every <i>Share</i> tab: whom a resource is shared with for
    /// viewing, and whom for editing (<see cref="WebPermission.ShareRecipients"/>). Whoever may
    /// edit may also view, so a recipient belongs in one of the two fields.
    /// </summary>
    /// <remarks>
    /// Both fields are the selection of recipients the hierarchy paths introduced
    /// (<c>/api/1/hierarchypaths/principals</c>): the groups, the group of signed-in accounts
    /// first and standing for everyone, the organizations, then the accounts with their avatars. The value is the id list
    /// the resource stores.
    /// </remarks>
    internal static class ShareSelection
    {
        /// <summary>
        /// The most recipients the selection lists before a name is typed.
        /// </summary>
        public const int MaxItems = 200;

        /// <summary>
        /// Builds the field of the recipients who may view the resource.
        /// </summary>
        /// <param name="name">The name the list is submitted and loaded under.</param>
        /// <param name="help">The help text, as an internationalization key.</param>
        /// <returns>The field.</returns>
        public static ControlDataFormItemInputSelection BuildView(string name, string help)
        {
            return Build(name, "kleenestar.core:share.view.label", help);
        }

        /// <summary>
        /// Builds the field of the recipients who may edit (and so view) the resource.
        /// </summary>
        /// <param name="name">The name the list is submitted and loaded under.</param>
        /// <param name="help">The help text, as an internationalization key.</param>
        /// <returns>The field.</returns>
        public static ControlDataFormItemInputSelection BuildEdit(string name, string help)
        {
            return Build(name, "kleenestar.core:share.edit.label", help);
        }

        /// <summary>
        /// Builds a selection of accounts, groups and organizations.
        /// </summary>
        /// <param name="name">The name the list is submitted and loaded under.</param>
        /// <param name="label">The label, as an internationalization key.</param>
        /// <param name="help">The help text, as an internationalization key.</param>
        /// <returns>The field.</returns>
        private static ControlDataFormItemInputSelection Build(string name, string label, string help)
        {
            return new ControlDataFormItemInputSelection()
            {
                Name = _ => name,
                // the framework's selection of people draws the avatars of the accounts round
                Classes = ["wx-avatar-selection"],
                Label = _ => label,
                Placeholder = _ => "kleenestar.core:share.placeholder",
                Help = _ => help,
                MultiSelect = _ => true,
                // the selection shows its first 25 entries by default, which cut the groups off
                // behind the accounts; groups come first now, and the rest stays reachable by
                // scrolling before a name is typed
                MaxItems = _ => MaxItems,
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.HierarchyPaths.Principals>()?.ToString())
            };
        }
    }
}
