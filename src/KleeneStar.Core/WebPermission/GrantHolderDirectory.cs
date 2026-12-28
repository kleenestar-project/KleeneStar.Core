using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// An entry a dialog offers for sharing or for a grant.
    /// </summary>
    /// <param name="Holder">The group, organization or account.</param>
    /// <param name="Icon">The css class of its icon, or null when it has a picture.</param>
    /// <param name="Image">The address of its picture, or null when it has an icon.</param>
    public sealed record GrantHolderEntry(GrantHolder Holder, string Icon, string Image)
    {
        /// <summary>
        /// Gets the heading the entry is listed under, as an internationalization key.
        /// </summary>
        public string Heading => Holder.Kind switch
        {
            GrantHolderKind.Group => "kleenestar.core:share.groups",
            GrantHolderKind.Organization => "kleenestar.core:share.organizations",
            _ => "kleenestar.core:share.people"
        };
    }

    /// <summary>
    /// The groups, organizations and accounts the dialogs for sharing and for permissions offer,
    /// with the icon or picture each is shown with.
    /// </summary>
    public static class GrantHolderDirectory
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Lists what can be chosen: the active groups (the group of signed-in accounts first),
        /// the organizations and the active accounts, each ordered by name.
        /// </summary>
        /// <remarks>
        /// The groups come first: they are few, and a selection shows only its first entries, so
        /// behind a long list of accounts they would be cut off. An account is found by typing.
        /// </remarks>
        /// <param name="term">The typed term, or null for everything.</param>
        /// <param name="anonymous">Whether the group of anonymous visitors is offered.</param>
        /// <param name="except">An account that is left out, or <see cref="Guid.Empty"/>.</param>
        /// <returns>The entries.</returns>
        public static IEnumerable<GrantHolderEntry> List(string term, bool anonymous, Guid except)
        {
            bool Matches(params string[] texts)
            {
                return string.IsNullOrWhiteSpace(term)
                    || texts.Any(x => (x ?? string.Empty).Contains(term.Trim(), StringComparison.CurrentCultureIgnoreCase));
            }

            var groups = CoreHub.GroupManager
                .GetGroups(new Query<Group>())
                .Where(x => x.State == GroupState.Active && (anonymous || x.Id != Group.AnonymousId) && Matches(x.Name))
                .OrderBy(x => x.Id == Group.AuthenticatedId ? 0 : 1)
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => Describe(new GrantHolder(GrantHolderKind.Group, x.Id, x.Name), null));

            var organizations = CoreHub.OrganizationManager
                .GetOrganizations()
                .Where(x => Matches(x.Name))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => Describe(new GrantHolder(GrantHolderKind.Organization, x.Id, x.Name), null));

            var identities = CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active && x.Id != except && Matches(x.Name, x.Email))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => Describe(new GrantHolder(GrantHolderKind.Identity, x.Id, GrantHolder.NameOf(x)), x));

            return [.. groups, .. organizations, .. identities];
        }

        /// <summary>
        /// Describes a holder with the icon or picture it is shown with.
        /// </summary>
        /// <param name="id">The id of a group, an organization or an account.</param>
        /// <returns>The entry, or null when the id names none of them.</returns>
        public static GrantHolderEntry Find(Guid id)
        {
            return GrantHolder.Find(id) is { } holder
                ? Describe(holder, holder.Kind == GrantHolderKind.Identity ? CoreHub.IdentityManager.GetIdentity(id) : null)
                : null;
        }

        /// <summary>
        /// Adds icon or picture to a holder.
        /// </summary>
        /// <param name="holder">The holder.</param>
        /// <param name="identity">The account, when the holder is one.</param>
        /// <returns>The entry.</returns>
        private static GrantHolderEntry Describe(GrantHolder holder, Identity identity)
        {
            return holder.Kind switch
            {
                GrantHolderKind.Group => new GrantHolderEntry(holder, new IconUsers().Class, null),
                GrantHolderKind.Organization => new GrantHolderEntry(holder, new IconBuilding().Class, null),
                _ => new GrantHolderEntry(holder, null, Picture(identity))
            };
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
