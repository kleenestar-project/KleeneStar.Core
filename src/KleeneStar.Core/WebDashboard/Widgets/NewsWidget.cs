using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The latest posts of the blogs of the board's workspaces - what the team announced - each
    /// with its opening lines, its author and when it was published.
    /// </summary>
    /// <remarks>
    /// Settings: <c>limit</c>, the number of posts of a page (1 to 20, 5 by default), and
    /// <c>teaser</c>, whether the opening lines are shown (on by default). The posts are read
    /// in the board's workspaces whatever kind the board stands for, so the board of the issues
    /// shows the news of its workspace as well.
    /// </remarks>
    public sealed class NewsWidget : IDashboardWidget
    {
        /// <summary>
        /// The length the opening of a post is cut to.
        /// </summary>
        private const int TeaserLength = 180;

        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_news";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 60;

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters.
        /// </summary>
        public bool FiltersObjects => true;

        /// <summary>
        /// Computes the list of posts.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The list.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var limit = context.Number("limit", 5, 1, 20);
            var teaser = context.Flag("teaser", true);
            var query = context.ObjectsOfKind(ObjectKind.Blog, out var error);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            var total = CoreHub.ObjectManager.CountObjects(query);
            var offset = context.PageOffset(limit, total);
            var posts = CoreHub.ObjectManager.GetObjects(query.WithPaging(offset, limit)).ToList();

            var items = posts.Select(post =>
            {
                var author = post.CreatorId is Guid creatorId && CoreHub.IdentityManager.GetIdentity(creatorId) is { } identity
                    ? identity.Name ?? identity.UserName
                    : null;
                var workspace = context.SpansWorkspaces
                    ? context.Workspaces.FirstOrDefault(x => x.Id == post.WorkspaceId)?.Name
                    : null;

                return new DashboardWidgetItem
                {
                    Title = string.IsNullOrWhiteSpace(post.Summary) ? post.Key : post.Summary,
                    Uri = context.Link(post),
                    Icon = ObjectIcon.Uri(post),
                    Meta = string.Join(" · ", new[] { author, workspace }.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Teaser = teaser ? Shorten(ProseText.ToPlainText(post.Description)) : null,
                    Date = post.Created,
                    DateStyle = "relative"
                };
            }).ToList();

            var data = DashboardWidgetData.List(items, context.Translate("kleenestar.core:dashboard.widget.news.empty"));

            data.Paging = DashboardWidgetPaging.Of(offset, limit, total);

            return data;
        }

        /// <summary>
        /// Cuts a text after a word near the teaser length.
        /// </summary>
        /// <param name="text">The plain text.</param>
        /// <returns>The opening, or <see langword="null"/> when the text is blank.</returns>
        private static string Shorten(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var flat = string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            if (flat.Length <= TeaserLength)
            {
                return flat;
            }

            var cut = flat.LastIndexOf(' ', TeaserLength);

            return flat[..(cut > TeaserLength / 2 ? cut : TeaserLength)].TrimEnd(',', ';', ':', '.', ' ') + " …";
        }
    }
}
