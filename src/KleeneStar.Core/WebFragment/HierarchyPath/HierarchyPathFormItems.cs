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
        /// Creates the field of the accounts and groups who find the path in their chip.
        /// </summary>
        /// <returns>The field.</returns>
        public static ControlDataFormItemInputSelection BuildShareView()
        {
            return ShareSelection.BuildView("sharedWith", "kleenestar.core:hierarchypath.share.view.help");
        }

        /// <summary>
        /// Creates the field of the accounts and groups who may also change the path.
        /// </summary>
        /// <returns>The field.</returns>
        public static ControlDataFormItemInputSelection BuildShareEdit()
        {
            return ShareSelection.BuildEdit("sharedEditWith", "kleenestar.core:hierarchypath.share.edit.help");
        }

        /// <summary>
        /// Lays the fields out in their tabs.
        /// </summary>
        /// <param name="name">The name field.</param>
        /// <param name="levels">The levels editor.</param>
        /// <param name="shareView">The recipients who may view the path.</param>
        /// <param name="shareEdit">The recipients who may also change it.</param>
        /// <returns>The tab group.</returns>
        public static ControlFormItemGroupTab BuildTabs(ControlFormItemInputText name, HierarchyPathInput levels, ControlDataFormItemInputSelection shareView, ControlDataFormItemInputSelection shareEdit)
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
            sharing.Add(shareView, shareEdit);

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
