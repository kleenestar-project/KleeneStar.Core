using System.Collections.Generic;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The action of the *Move up* and *Move down* entries of the managing list of hierarchy
    /// paths. Unlike the framework's request action, which sends and forgets, the client side
    /// (<c>kleenestar.core.hierarchy.path.manage.js</c>) waits for the answer and announces the
    /// move, so the list and the quickbars of the page show the new order.
    /// </summary>
    public sealed class HierarchyPathMoveAction : IAction
    {
        /// <summary>
        /// The name the client registers the action under.
        /// </summary>
        public const string Name = "kleenestar-hierarchypath-move";

        /// <summary>
        /// Returns the address of the move, with the path and the direction.
        /// </summary>
        public IUri Uri { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="uri">The address of the move, with the path and the direction.</param>
        public HierarchyPathMoveAction(IUri uri)
        {
            Uri = uri;
        }

        /// <summary>
        /// Writes the action into the attributes of an element.
        /// </summary>
        /// <param name="htmlNode">The element.</param>
        /// <param name="typeAction">Whether it is the primary or the secondary action.</param>
        /// <returns>The action.</returns>
        public IAction ApplyUserAttributes(IHtmlNode htmlNode, TypeAction typeAction)
        {
            if (htmlNode is null)
            {
                return this;
            }

            var prefix = typeAction == TypeAction.Secondary ? "secondary" : "primary";

            htmlNode.AddUserAttribute($"data-wx-{prefix}-action", Name);
            htmlNode.AddUserAttribute($"data-wx-{prefix}-method", "PUT");

            if (Uri is not null)
            {
                htmlNode.AddUserAttribute($"data-wx-{prefix}-uri", Uri.ToString());
            }

            return this;
        }

        /// <summary>
        /// Returns the action as the list hands it to its items.
        /// </summary>
        /// <returns>The action as a dictionary.</returns>
        public Dictionary<string, object> ToJson()
        {
            var dict = new Dictionary<string, object>
            {
                ["action"] = Name,
                ["method"] = "PUT"
            };

            if (Uri is not null)
            {
                dict["uri"] = Uri.ToString();
            }

            return dict;
        }
    }
}
