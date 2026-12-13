using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Workspace
{
    /// <summary>
    /// The dialog that creates the caller's personal workspace: it shows the key and the name
    /// the workspace will have and follows it once created.
    /// </summary>
    /// <remarks>
    /// The key and the name are proposed by the endpoint
    /// (<see cref="global::KleeneStar.Core.WWW.Api._1_.Workspaces.Personal"/>) and are shown,
    /// not entered: the key is the user name, and both can be changed later in the workspace's
    /// own settings.
    /// </remarks>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Workspaces.Personal>]
    [Cache]
    public sealed class PersonalWorkspaceFormFragment : FragmentControlDataFormAdd
    {
        /// <summary>
        /// Gets the explanation of what is created.
        /// </summary>
        public ControlFormItemHelpText Explanation { get; } = new("personal-workspace-explanation")
        {
            Text = _ => "kleenestar.core:workspace.personal.create.description"
        };

        /// <summary>
        /// Gets the field showing the key of the workspace.
        /// </summary>
        public ControlFormItemInputText Key { get; } = new("personal-workspace-key")
        {
            Name = _ => nameof(Model.Entities.Workspace.Key),
            Label = _ => "kleenestar.core:workspace.key.label",
            Help = _ => "kleenestar.core:workspace.personal.key.help",
            Disabled = _ => true
        };

        /// <summary>
        /// Gets the field showing the name of the workspace.
        /// </summary>
        public ControlFormItemInputText WorkspaceName { get; } = new("personal-workspace-name")
        {
            Name = _ => nameof(Model.Entities.Workspace.Name),
            Label = _ => "kleenestar.core:workspace.name.label",
            Disabled = _ => true
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public PersonalWorkspaceFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Personal>();

            Add(Explanation);
            Add(Key);
            Add(WorkspaceName);

            Submit.Text = _ => "kleenestar.core:workspace.personal.create.submit";
            Submit.Icon = _ => new IconHouseUser();

            // the endpoint answers the address of the workspace as uri
            SuccessAction = _ => TypeRestFormSuccess.FollowUri;
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree, Items);
        }
    }
}
