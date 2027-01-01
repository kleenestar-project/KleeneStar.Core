using System;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// A service request as the portal maintains it: a template of an issue, offered to the
    /// customers under the request type of its class. It is stored as an operator-side template
    /// marked as service request, so the service team finds it in the object wizard too.
    /// </summary>
    public sealed class ServiceRequest
    {
        /// <summary>Gets or sets the id, <see cref="Guid.Empty"/> for one not yet stored.</summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Gets or sets the service request a new one is copied from: presets the portal does
        /// not edit, icon and category are taken over from it.
        /// </summary>
        public Guid? CopyOf { get; set; }

        /// <summary>Gets or sets the class whose request type offers it.</summary>
        public Guid ClassId { get; set; }

        /// <summary>
        /// Gets or sets the portals that offer the request; none offers it in every portal.
        /// </summary>
        public System.Collections.Generic.List<Guid> PortalIds { get; set; } = [];

        /// <summary>
        /// Gets or sets the address of its icon. A save also accepts an uploaded picture as
        /// data address.
        /// </summary>
        public string Icon { get; set; }

        /// <summary>Gets or sets the name of the request type, filled when read.</summary>
        public string RequestTypeName { get; set; }

        /// <summary>Gets or sets the name, unique among all templates.</summary>
        public string Name { get; set; }

        /// <summary>Gets or sets the description shown on the card, as plain text or editor document.</summary>
        public string Description { get; set; }

        /// <summary>Gets or sets the title a new issue starts with.</summary>
        public string Summary { get; set; }

        /// <summary>Gets or sets the details a new issue starts with.</summary>
        public string Details { get; set; }

        /// <summary>Gets or sets the name of the priority a new issue starts with.</summary>
        public string Priority { get; set; }

        /// <summary>Gets or sets whether customers are offered it.</summary>
        public bool Active { get; set; } = true;
    }
}
