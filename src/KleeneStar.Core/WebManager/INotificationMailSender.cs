namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// A way to deliver notifications by mail, contributed by a plugin as a <b>public sealed</b>
    /// class with a public parameterless constructor. The core sends no notification mail
    /// itself.
    /// </summary>
    public interface INotificationMailSender
    {
        /// <summary>
        /// Gets whether a mail can be delivered now, that is, whether the server is configured.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Takes a plain text mail for delivery.
        /// </summary>
        /// <param name="key">Identifies the mail, so that it is sent once.</param>
        /// <param name="recipient">The address.</param>
        /// <param name="subject">The subject.</param>
        /// <param name="body">The text.</param>
        void Send(string key, string recipient, string subject, string body);
    }
}
