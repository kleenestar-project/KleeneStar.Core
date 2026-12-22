using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// Serves whom a hierarchy path or a saved search can be shared with: the groups, then the
    /// accounts with their avatars, each under a heading.
    /// </summary>
    /// <remarks>
    /// The groups come first: they are few, the group of signed-in accounts heads them, and the
    /// selection shows only its first entries (<c>WebControl/ShareSelection</c>), so behind a
    /// long list of accounts they were cut off. An account is found by typing its name.
    /// <para>
    /// The value the dialog submits is the id list the path stores, so the recipients are a
    /// selection over both tables rather than a grant. The built-in group of signed-in accounts
    /// is among the groups and stands for everyone; the anonymous group is not offered, because a
    /// path is a setting of signed-in users. The caller is left out, since the owner needs no
    /// share. Nobody signed in shares nothing and is offered nobody.
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:hierarchypath.share.label")]
    [Cache]
    public sealed class Principals : RestApiSelection<Group>
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Principals()
        {
        }

        /// <summary>
        /// Creates the query context the groups are read in.
        /// </summary>
        /// <returns>The query context.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns how a WQL statement is turned into a query: translatable, because the
        /// query runs against the database.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Leaves the group query alone: the typed term narrows groups and accounts alike, so it
        /// is applied to both lists in <see cref="RetrieveItems"/>.
        /// </summary>
        /// <param name="search">The typed term.</param>
        /// <param name="query">The query.</param>
        /// <param name="request">The request.</param>
        /// <returns>The query, unchanged.</returns>
        protected override IQuery<Group> Filter(string search, IQuery<Group> query, IRequest request)
        {
            return query;
        }

        /// <summary>
        /// Returns the active groups and the accounts matching the typed term, each ordered by
        /// name (the signed-in group first) and listed under a heading of its own, so a group and an account sharing a name
        /// are told apart. An account shows its avatar, a group the group icon.
        /// </summary>
        /// <param name="query">The query parameters.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request, carrying the typed term as <c>q</c>.</param>
        /// <returns>The selection items.</returns>
        protected override IEnumerable<RestApiSelectionItem> RetrieveItems(IQuery<Group> query, IQueryContext context, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return [];
            }

            var term = request?.GetParameter("q")?.Value;
            term = string.IsNullOrWhiteSpace(term) || term == "null" ? null : term.Trim();

            bool Matches(params string[] texts)
            {
                return term is null || texts.Any(x => (x ?? string.Empty).Contains(term, StringComparison.CurrentCultureIgnoreCase));
            }

            var people = I18N.Translate(request, "kleenestar.core:hierarchypath.share.people");
            var groupHeading = I18N.Translate(request, "kleenestar.core:hierarchypath.share.groups");
            var groupIcon = new IconUsers().Class;

            var identities = CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active && x.Id != identityId && Matches(x.Name, x.Email))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Id,
                    Text = x.Name,
                    Image = Picture(x),
                    Group = people
                });

            var groups = CoreHub.GroupManager
                .GetGroups(new Query<Group>())
                .Where(x => x.State == GroupState.Active && x.Id != Group.AnonymousId && Matches(x.Name))
                .OrderBy(x => x.Id == Group.AuthenticatedId ? 0 : 1)
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Id,
                    Text = x.Name,
                    Icon = groupIcon,
                    Group = groupHeading
                });

            return [.. groups, .. identities];
        }

        /// <summary>
        /// Returns the picture an account is listed with: its portrait, or its initials on its
        /// accent colour. The mark generated at creation is no portrait and would give everybody
        /// the same star, so it is replaced by the initials as on the boards and in the header.
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <returns>The address of the picture, a data address for the initials.</returns>
        internal static string Picture(Identity identity)
        {
            var portrait = ObjectBoardProjection.AvatarImage(identity);

            if (portrait is not null)
            {
                return portrait;
            }

            var svg = new XElement(Svg + "svg",
                new XAttribute("viewBox", "0 0 32 32"),
                new XElement(Svg + "circle",
                    new XAttribute("cx", 16),
                    new XAttribute("cy", 16),
                    new XAttribute("r", 16),
                    new XAttribute("fill", CoreHub.AccentColor(identity.Id))),
                new XElement(Svg + "text",
                    new XAttribute("x", 16),
                    new XAttribute("y", 16),
                    new XAttribute("dy", ".35em"),
                    new XAttribute("text-anchor", "middle"),
                    new XAttribute("font-family", "sans-serif"),
                    new XAttribute("font-size", 13),
                    new XAttribute("font-weight", 600),
                    new XAttribute("fill", "#fff"),
                    ObjectBoardProjection.Initials(identity.Name)));

            return "data:image/svg+xml;charset=utf-8," + Uri.EscapeDataString(svg.ToString(SaveOptions.DisableFormatting));
        }
    }
}
