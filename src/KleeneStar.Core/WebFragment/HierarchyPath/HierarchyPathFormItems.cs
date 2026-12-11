using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebHierarchy;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// The fields the add and edit forms of a hierarchy path share, laid out in three tabs:
    /// the name, the levels, and whom the path is shared with.
    /// </summary>
    internal static class HierarchyPathFormItems
    {
        /// <summary>
        /// Creates the name field.
        /// </summary>
        /// <returns>The field.</returns>
        public static ControlFormItemInputText BuildName()
        {
            return new ControlFormItemInputText()
            {
                Name = _ => "name",
                Label = _ => "kleenestar.core:hierarchypath.name.label",
                Placeholder = _ => "kleenestar.core:hierarchypath.name.placeholder",
                Required = _ => true,
                MaxLength = _ => HierarchyPathSupport.MaxNameLength
            };
        }

        /// <summary>
        /// Creates the structure editor: the folders of the path with their levels.
        /// </summary>
        /// <returns>The editor.</returns>
        public static HierarchyPathInput BuildLevels()
        {
            return new HierarchyPathInput()
            {
                Name = _ => "levels",
                // the tab names the editor, so it carries no label of its own
                Help = _ => "kleenestar.core:hierarchypath.levels.help"
            };
        }

        /// <summary>
        /// Creates the choice of the accounts and groups the path is shared with.
        /// </summary>
        /// <remarks>
        /// The value is the id list the path stores. The group of signed-in accounts stands for
        /// everyone; nobody chosen keeps the path to its owner.
        /// </remarks>
        /// <returns>The field.</returns>
        public static ControlDataFormItemInputSelection BuildShare()
        {
            return new ControlDataFormItemInputSelection()
            {
                Name = _ => "sharedWith",
                // the framework's selection of people draws the avatars of the accounts round
                Classes = ["wx-avatar-selection"],
                Label = _ => "kleenestar.core:hierarchypath.share.label",
                Placeholder = _ => "kleenestar.core:hierarchypath.share.placeholder",
                Help = _ => "kleenestar.core:hierarchypath.share.help",
                MultiSelect = _ => true,
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.HierarchyPaths.Principals>()?.ToString())
            };
        }

        /// <summary>
        /// Lays the fields out in their tabs.
        /// </summary>
        /// <param name="name">The name field.</param>
        /// <param name="levels">The levels editor.</param>
        /// <param name="share">The choice of recipients.</param>
        /// <returns>The tab group.</returns>
        public static ControlFormItemGroupTab BuildTabs(ControlFormItemInputText name, HierarchyPathInput levels, ControlDataFormItemInputSelection share)
        {
            var general = new ControlFormItemGroupTabView("hierarchypath-general")
            {
                Title = _ => "kleenestar.core:hierarchypath.tab.general"
            };
            general.Add(name);

            var structure = new ControlFormItemGroupTabView("hierarchypath-levels")
            {
                Title = _ => "kleenestar.core:hierarchypath.tab.levels"
            };
            structure.Add(levels);

            var sharing = new ControlFormItemGroupTabView("hierarchypath-share")
            {
                Title = _ => "kleenestar.core:hierarchypath.tab.share"
            };
            sharing.Add(share);

            // the id lets the tab group remember the open tab, so it stays open when a new
            // path, once saved, reopens in its edit form
            var tabs = new ControlFormItemGroupTab("hierarchypath-tabs")
            {
                Layout = _ => TypeLayoutTab.Underline
            };
            tabs.AddView(general, structure, sharing);

            return tabs;
        }
    }
}
