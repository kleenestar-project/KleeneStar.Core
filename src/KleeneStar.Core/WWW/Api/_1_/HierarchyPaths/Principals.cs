using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using KleeneStar.Core.WebPermission;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// Serves whom a hierarchy path or a saved search can be shared with: the groups, the
    /// organizations, then the accounts with their avatars, each under a heading
    /// (<see cref="GrantHolderDirectory"/>).
    /// </summary>
    /// <remarks>
    /// The groups come first: they are few, the group of signed-in accounts heads them, and the
    /// selection shows only its first entries (<c>WebControl/ShareSelection</c>), so behind a
    /// long list of accounts they were cut off. An account is found by typing its name.
    /// <para>
    /// The value the dialog submits is the id list the path stores, so the recipients are a
    /// selection over the three tables rather than a grant. The built-in group of signed-in accounts
    /// is among the groups and stands for everyone; the anonymous group is not offered, because a
    /// path is a setting of signed-in users. The caller is left out, since the owner needs no
    /// share. Nobody signed in shares nothing and is offered nobody.
    /// </para>
    /// </remarks>
    [Title("kleenestar.core:hierarchypath.share.label")]
    [Cache]
    public sealed class Principals : RestApiSelection<Group>
    {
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
        /// Leaves the group query alone: the typed term narrows every kind of recipient alike,
        /// so it is applied to all lists in <see cref="RetrieveItems"/>.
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
        /// Returns the active groups, the organizations and the accounts matching the typed term,
        /// each ordered by name (the signed-in group first) and listed under a heading of its
        /// own, so a group and an account sharing a name are told apart. An account shows its
        /// avatar, the others their icon.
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

            return [.. GrantHolderDirectory.List(term, anonymous: false, except: identityId)
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Holder.Id,
                    Text = x.Holder.Name,
                    Icon = x.Icon,
                    Image = x.Image,
                    Group = I18N.Translate(request, x.Heading)
                })];
        }
    }
}
