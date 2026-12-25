using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Knows whether notifications can be sent by mail and hands them to the plugin that does.
    /// </summary>
    public interface INotificationMailManager : IComponentManager
    {
        /// <summary>
        /// Gets whether a plugin is active whose mail server is configured.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Hands a mail to the first available sender; without one nothing happens.
        /// </summary>
        /// <param name="key">Identifies the mail, so that it is sent once.</param>
        /// <param name="recipient">The address.</param>
        /// <param name="subject">The subject.</param>
        /// <param name="body">The text.</param>
        void Send(string key, string recipient, string subject, string body);

        /// <summary>
        /// Adds a sender that is no discovered type.
        /// </summary>
        /// <param name="sender">The sender.</param>
        void Register(INotificationMailSender sender);

        /// <summary>
        /// Removes a sender.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <returns><see langword="true"/> when it was known.</returns>
        bool Unregister(INotificationMailSender sender);
    }
}
