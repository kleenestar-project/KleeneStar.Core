using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebPlugin;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The mail senders of the active plugins, collected by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>. A plugin that leaves takes its sender with it.
    /// </summary>
    public sealed class NotificationMailManager : INotificationMailManager
    {
        private readonly PluginTypeCatalog<INotificationMailSender> _catalog = new(x => x.GetType().FullName);

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private NotificationMailManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
        }

        /// <summary>
        /// Creates a manager outside a host, for <see cref="CoreHub"/> before or without one.
        /// </summary>
        /// <returns>A manager without senders.</returns>
        internal static NotificationMailManager CreateDetached()
        {
            return new NotificationMailManager(null, null);
        }

        /// <summary>
        /// Gets whether a plugin is active whose mail server is configured.
        /// </summary>
        public bool IsAvailable => _catalog.Items.Any(x => x.IsAvailable);

        /// <summary>
        /// Hands a mail to the first available sender; without one nothing happens.
        /// </summary>
        /// <param name="key">Identifies the mail, so that it is sent once.</param>
        /// <param name="recipient">The address.</param>
        /// <param name="subject">The subject.</param>
        /// <param name="body">The text.</param>
        public void Send(string key, string recipient, string subject, string body)
        {
            _catalog.Items.FirstOrDefault(x => x.IsAvailable)?.Send(key, recipient, subject, body);
        }

        /// <summary>
        /// Adds a sender that is no discovered type.
        /// </summary>
        /// <param name="sender">The sender.</param>
        public void Register(INotificationMailSender sender)
        {
            ArgumentNullException.ThrowIfNull(sender);

            _catalog.Register(sender);
        }

        /// <summary>
        /// Removes a sender.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <returns><see langword="true"/> when it was known.</returns>
        public bool Unregister(INotificationMailSender sender)
        {
            return sender is not null && _catalog.Unregister(sender.GetType().FullName);
        }

        /// <summary>
        /// Stops following the plugins.
        /// </summary>
        public void Dispose()
        {
            _catalog.Dispose();
        }
    }
}
