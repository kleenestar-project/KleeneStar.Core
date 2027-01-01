using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages the service portals of the customer portal and answers who sees them.
    /// </summary>
    public interface IServicePortalManager : IComponentManager
    {
        /// <summary>Raised after a portal was added.</summary>
        event EventHandler<ServicePortal> ServicePortalAdded;

        /// <summary>Raised after a portal was changed.</summary>
        event EventHandler<ServicePortal> ServicePortalUpdated;

        /// <summary>Raised after a portal was removed.</summary>
        event EventHandler<ServicePortal> ServicePortalRemoved;

        /// <summary>
        /// Returns all portals.
        /// </summary>
        /// <returns>The portals, ordered by name.</returns>
        IReadOnlyList<ServicePortal> GetServicePortals();

        /// <summary>
        /// Returns a portal.
        /// </summary>
        /// <param name="id">The identifier.</param>
        /// <returns>The portal, or null.</returns>
        ServicePortal GetServicePortal(Guid id);

        /// <summary>
        /// Returns the active portals an account sees.
        /// </summary>
        /// <param name="identityId">The account, <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The portals, ordered by name.</returns>
        IReadOnlyList<ServicePortal> GetVisibleServicePortals(Guid identityId);

        /// <summary>
        /// Adds a portal.
        /// </summary>
        /// <param name="portal">The portal.</param>
        void Add(ServicePortal portal);

        /// <summary>
        /// Updates a portal.
        /// </summary>
        /// <param name="portal">The portal.</param>
        void Update(ServicePortal portal);

        /// <summary>
        /// Removes a portal.
        /// </summary>
        /// <param name="id">The identifier.</param>
        void Remove(Guid id);
    
        /// <summary>Tells whether the account manages portals and service requests.</summary>
        bool MayManage(Guid callerId);

        /// <summary>Creates or changes a portal.</summary>
        ServicePortal SavePortal(Guid callerId, ServicePortal portal, string icon, string background = null);

        /// <summary>Deletes a portal no service request belongs to.</summary>
        bool DeletePortal(Guid callerId, Guid id);

        /// <summary>Returns the classes a service request can belong to.</summary>
        IReadOnlyList<Class> GetServiceRequestClasses(Guid callerId);

        /// <summary>
        /// Returns the classes whose articles can form the knowledge base of a portal.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <returns>The document classes; none for a caller who does not manage.</returns>
        IReadOnlyList<Class> GetKnowledgeClasses(Guid callerId);

        /// <summary>
        /// Returns the classes that form the knowledge base of a portal at the moment. A class
        /// that was archived, deleted or turned into something else since it was chosen is left
        /// out.
        /// </summary>
        /// <param name="portal">The portal.</param>
        /// <returns>The classes, ordered by name; none for a portal without a knowledge base.</returns>
        IReadOnlyList<Class> GetKnowledgeClasses(ServicePortal portal);

        /// <summary>Returns the service requests.</summary>
        IReadOnlyList<ServiceRequest> GetServiceRequests(Guid callerId);

        /// <summary>Returns a service request, or null.</summary>
        ServiceRequest GetServiceRequest(Guid callerId, Guid id);

        /// <summary>Creates or changes a service request.</summary>
        ServiceRequest SaveServiceRequest(Guid callerId, ServiceRequest request);

        /// <summary>Deletes a service request.</summary>
        bool DeleteServiceRequest(Guid callerId, Guid id);

        /// <summary>Returns the form of a service request for its configuration.</summary>
        RequestFormDefinition GetServiceRequestForm(Guid callerId, Guid id);

        /// <summary>Stores the field settings of a service request.</summary>
        bool SaveServiceRequestForm(Guid callerId, Guid id, string descriptionMode, string priorityMode, IReadOnlyList<(Guid Id, string Mode, string Value)> fields);

        /// <summary>Returns every field a request form of a class can ask for.</summary>
        RequestFormDefinition GetRequestFormCatalog(Guid callerId, Guid classId, Guid? id);

        /// <summary>
        /// Remembers the service request an object was ordered with.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <param name="template">The template of the service request.</param>
        void RecordServiceRequest(System.Guid objectId, Model.Entities.Template template);

        /// <summary>
        /// Returns the service request an object was ordered with.
        /// </summary>
        /// <param name="objectId">The object.</param>
        /// <returns>The record, or null.</returns>
        Model.Entities.ObjectServiceRequest GetServiceRequestOf(System.Guid objectId);
    }
}
