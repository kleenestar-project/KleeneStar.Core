using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// One field of the portal form of a service request.
    /// </summary>
    /// <param name="Field">The field of the class.</param>
    /// <param name="Mode">How the form treats it (<see cref="PortalFieldSetting"/>).</param>
    /// <param name="Value">The preset value, or null.</param>
    public sealed record RequestField(Field Field, string Mode, string Value);

    /// <summary>
    /// What the portal form of a request shows and accepts beside its title.
    /// </summary>
    public sealed class RequestFormDefinition
    {
        /// <summary>Gets or sets how the description is treated.</summary>
        public string DescriptionMode { get; set; } = PortalFieldSetting.Optional;

        /// <summary>Gets or sets how the urgency is treated.</summary>
        public string PriorityMode { get; set; } = PortalFieldSetting.Optional;

        /// <summary>Gets or sets the further fields, hidden ones included.</summary>
        public IReadOnlyList<RequestField> Fields { get; set; } = [];

        /// <summary>Gets or sets the workspace of the request type.</summary>
        public Guid? WorkspaceId { get; set; }
    }
}
