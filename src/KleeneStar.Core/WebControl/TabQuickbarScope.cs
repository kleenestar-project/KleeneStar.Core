using KleeneStar.Core.WebHierarchy;
using WebExpress.WebApp.WebControl;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Gives every tab of a workspace overview or an insight a quickbar of its own: its own
    /// selection, and the hierarchy paths of its own view.
    /// </summary>
    /// <remarks>
    /// A tab template renders once on the server and is instantiated into a pane per tab, so
    /// the quickbar of every pane carried the same scope - none - and all of them shared the
    /// document-wide filter and arrange registry: the hierarchy path, the sort, the grouping
    /// and the active chips chosen in one tab showed in every other, and were stored under one
    /// key. The binding writes the id of the tab onto its pane as <c>data-wx-quickbar-scope</c>,
    /// which the bar and the controls bound to it resolve as their nearest scope, so each tab
    /// keeps its own selection, in its own storage key.
    /// <para>
    /// The hierarchy paths belong to the view the tab shows (<see cref="HierarchyPathContext"/>):
    /// for a template whose bar offers them, the binding also points the chip at the addresses
    /// of the tab - the table that lists the paths of the tab, and the dialog that manages
    /// them - which the tab endpoint supplies with every tab.
    /// </para>
    /// <para>
    /// Every tab also keeps quickfilters of its own. The binding adds the tab as the
    /// <c>v</c> parameter to the address of every data service of the pane and to the dialogs of
    /// its bar (WebExpress's <see cref="TypeBindMode.Query"/>), which keeps what the page wrote into
    /// those addresses, such as the class an asset page shows. The endpoints store and apply the
    /// filters under the key of the tab (<see cref="WebQuickfilter.CustomQuickfilterSupport.TabViewKey"/>);
    /// the tab endpoint supplies the id as the binding <see cref="TabBinding"/>.
    /// </para>
    /// </remarks>
    public static class TabQuickbarScope
    {
        /// <summary>
        /// The tab field the scope is taken from.
        /// </summary>
        private const string Key = "id";

        /// <summary>
        /// The query parameter that names the tab an address serves.
        /// </summary>
        public const string TabParameter = HierarchyPathContext.Parameter;

        /// <summary>
        /// The key of the tab binding carrying the id of the tab, which is added to the addresses
        /// of the pane as <see cref="TabParameter"/>.
        /// </summary>
        public const string TabBinding = "tab";

        /// <summary>
        /// The elements of a pane whose addresses name the tab: every data service, and the add
        /// chip and the edit prototype of the quickfilter bar.
        /// </summary>
        private const string TabAddresses = "wx-service, .wx-quickfilter-add, .wx-quickfilter-edit-action";

        /// <summary>
        /// The attribute the quickbar and its bound controls read their scope from.
        /// </summary>
        private const string Attribute = "data-wx-quickbar-scope";

        /// <summary>
        /// The chip offering the hierarchy paths, within the pane.
        /// </summary>
        private const string Chip = ".wx-quickhierarchy";

        /// <summary>
        /// The prototype of the chip's manage entry, which the client copies the action from.
        /// </summary>
        private const string ManagePrototype = ".wx-quickhierarchy > .wx-quickbar-arrange-manage";

        /// <summary>
        /// Returns the template binding that scopes the quickbar of a pane to its tab.
        /// </summary>
        /// <param name="tableBinding">
        /// The key of the tab binding carrying the address of the tab's table (with the tab as
        /// <c>v</c>), when the template's bar offers hierarchy paths; null otherwise.
        /// </param>
        /// <returns>The binding of a tab template.</returns>
        public static IBinding Binding(string tableBinding = null)
        {
            var bind = new BindTemplate()
                .Add(Key, TypeBindMode.Attr, name: Attribute)
                .Add(TabBinding, TypeBindMode.Query, target: TabAddresses, name: TabParameter);

            if (!string.IsNullOrWhiteSpace(tableBinding))
            {
                // the chip lists the paths of the tab, and its dialog creates them for the tab
                bind.Add(tableBinding, TypeBindMode.Attr, target: Chip, name: "data-rest-uri");
                bind.Add(HierarchyPathChip.ManageBinding, TypeBindMode.Attr, target: ManagePrototype, name: "data-wx-primary-uri");
            }

            return new Binding().Add(bind);
        }
    }
}
