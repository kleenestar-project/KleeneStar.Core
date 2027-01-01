using System;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// A change of the portal administration that is refused; the message is a resource key.
    /// </summary>
    public sealed class ServicePortalRefusal : Exception
    {
        /// <summary>
        /// Gets whether the caller lacks the right to make the change.
        /// </summary>
        public bool Forbidden { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="message">The resource key of the reason.</param>
        /// <param name="forbidden">Whether the right is missing.</param>
        public ServicePortalRefusal(string message, bool forbidden = false)
            : base(message)
        {
            Forbidden = forbidden;
        }
    }
}
