using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages the service portals of the customer portal.
    /// </summary>
    public sealed partial class ServicePortalManager : IServicePortalManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>Raised after a portal was added.</summary>
        public event EventHandler<ServicePortal> ServicePortalAdded;

        /// <summary>Raised after a portal was changed.</summary>
        public event EventHandler<ServicePortal> ServicePortalUpdated;

        /// <summary>Raised after a portal was removed.</summary>
        public event EventHandler<ServicePortal> ServicePortalRemoved;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The server context.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private ServicePortalManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns all portals.
        /// </summary>
        /// <returns>The portals, ordered by name.</returns>
        public IReadOnlyList<ServicePortal> GetServicePortals()
        {
            return ModelHub.GetServicePortals();
        }

        /// <summary>
        /// Returns a portal.
        /// </summary>
        /// <param name="id">The identifier.</param>
        /// <returns>The portal, or null.</returns>
        public ServicePortal GetServicePortal(Guid id)
        {
            return GetServicePortals().FirstOrDefault(x => x.Id == id);
        }

        /// <summary>
        /// Returns the active portals an account sees. An administrator sees every active
        /// portal. Everybody else has to belong to one of the named tenants, if any are named,
        /// and to one of the named groups, if any are named. A visitor sees only portals that
        /// name the anonymous group.
        /// </summary>
        /// <param name="identityId">The account, <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The portals, ordered by name.</returns>
        public IReadOnlyList<ServicePortal> GetVisibleServicePortals(Guid identityId)
        {
            var groups = PermissionManager.GroupsOf(identityId);
            var tenantId = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId)?.TenantId;
            var administrator = groups.Contains(Group.AdministratorsId);

            return [.. GetServicePortals().Where(x => x.Active && (administrator || IsAudience(x, identityId, tenantId, groups)))];
        }

        /// <summary>
        /// Adds a portal.
        /// </summary>
        /// <param name="portal">The portal.</param>
        public void Add(ServicePortal portal)
        {
            ArgumentNullException.ThrowIfNull(portal);

            portal.Created = portal.Updated = DateTime.UtcNow;
            ModelHub.Add(portal);
            ServicePortalAdded?.Invoke(this, portal);
        }

        /// <summary>
        /// Updates a portal.
        /// </summary>
        /// <param name="portal">The portal.</param>
        public void Update(ServicePortal portal)
        {
            ArgumentNullException.ThrowIfNull(portal);

            portal.Updated = DateTime.UtcNow;
            ModelHub.Update(portal);
            ServicePortalUpdated?.Invoke(this, portal);
        }

        /// <summary>
        /// Removes a portal.
        /// </summary>
        /// <param name="id">The identifier.</param>
        public void Remove(Guid id)
        {
            if (GetServicePortal(id) is { } portal)
            {
                ModelHub.Remove(portal);
                ServicePortalRemoved?.Invoke(this, portal);
            }
        }

        /// <summary>
        /// Releases the manager; it holds nothing.
        /// <inheritdoc/>
        public void RecordServiceRequest(System.Guid objectId, Model.Entities.Template template)
        {
            System.ArgumentNullException.ThrowIfNull(template);

            ModelHub.Add(new Model.Entities.ObjectServiceRequest { ObjectId = objectId, TemplateId = template.Id, Name = template.Name });
        }

        /// <inheritdoc/>
        public Model.Entities.ObjectServiceRequest GetServiceRequestOf(System.Guid objectId)
        {
            return ModelHub.GetObjectServiceRequest(objectId);
        }

        /// </summary>
        public void Dispose()
        {
        }

        private static bool IsAudience(ServicePortal portal, Guid identityId, Guid? tenantId, IReadOnlySet<Guid> groups)
        {
            if (identityId == Guid.Empty)
            {
                return portal.GroupIds.Contains(Group.AnonymousId) && portal.TenantIds.Count == 0;
            }

            return (portal.TenantIds.Count == 0 || (tenantId is { } tenant && portal.TenantIds.Contains(tenant)))
                && (portal.GroupIds.Count == 0 || portal.GroupIds.Any(groups.Contains));
        }
    }
}
