using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.WebEmail;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Defines the delivery choices shared by the profile form and notification producers.
    /// </summary>
    internal sealed class NotificationPreferences
    {
        private const string Scope = "profile.notifications";
        public const string Field = "NotificationMode";
        public const string All = "all";
        public const string Center = "center";

        private Dictionary<string, bool> _values = [];

        /// <summary>
        /// Gets the topics in display order. Each topic has independent in-app and email settings.
        /// </summary>
        public static IReadOnlyList<string> Topics { get; } =
        [
            "ApprovalRequests", "ApprovalResults", "Comments", "Attachments", "Sharing",
            "NewObjects", "ObjectChanges", "Operations", "Watching", "Workspaces",
            "Workflows", "Searches", "Automation", "Accounts", "Access", "Administration", "Other"
        ];

        /// <summary>
        /// Gets the submitted field names with their default delivery choices.
        /// </summary>
        public static IReadOnlyDictionary<string, bool> Defaults { get; } = Topics
            .SelectMany(topic => new[] { "InApp" + topic, "Email" + topic })
            .ToDictionary(field => field, field => field.StartsWith("InApp", StringComparison.Ordinal));

        /// <summary>
        /// Checks whether the default email profile has a registered provider and valid configuration.
        /// </summary>
        /// <param name="mail">The email service of the application.</param>
        /// <returns>True when the default profile is available for delivery.</returns>
        public static bool EmailAvailable(IEmailManager mail)
        {
            try
            {
                var status = mail?.GetStatus();

                return status?.Enabled == true && status.Profiles?.Any(profile =>
                    profile.ConfigurationValid && profile.ProviderRegistered
                    && string.Equals(profile.Name, status.DefaultProfile, StringComparison.OrdinalIgnoreCase)) == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Gets or sets whether interactive feedback also appears as a popup.
        /// </summary>
        public bool Popups
        {
            get => _values.GetValueOrDefault(Field, true);
            set => _values[Field] = value;
        }

        /// <summary>
        /// Gets or sets the selection for one channel and topic.
        /// </summary>
        /// <param name="field">The channel field name.</param>
        /// <returns>The stored selection or the default for this channel.</returns>
        public bool this[string field]
        {
            get => _values.GetValueOrDefault(field, Defaults[field]);
            set => _values[field] = value;
        }

        /// <summary>
        /// Identifies a topic by its stable event keys before translation.
        /// </summary>
        /// <param name="title">The event title key.</param>
        /// <param name="message">The event message key or literal message.</param>
        /// <returns>The topic used for both delivery channels.</returns>
        public static string Topic(string title, string message)
        {
            if (title == "kleenestar.automation:automation.notification.title")
            {
                return "Automation";
            }

            const string prefix = "kleenestar.core:";
            if (!message.StartsWith(prefix, StringComparison.Ordinal))
            {
                return "Other";
            }

            return message[prefix.Length..].Split('.') switch
            {
                ["approval", "notification", "pending"] => "ApprovalRequests",
                ["approval", "notification", ..] => "ApprovalResults",
                ["operation", "notification", ..] => "Operations",
                ["object", "history", ..] => "ObjectChanges",
                ["profile", "security", ..] => "Access",
                ["notification", "comment", ..] => "Comments",
                ["notification", "attachment", ..] => "Attachments",
                ["notification", "share", ..] => "Sharing",
                ["notification", "watcher", ..] => "Watching",
                ["notification", _, "favorited" or "unfavorited"] => "Watching",
                ["notification", "object", "created"] => "NewObjects",
                ["notification", "object" or "tag", ..] => "ObjectChanges",
                ["notification", "workspace" or "sprint" or "calendar", ..] => "Workspaces",
                ["notification", "workflow" or "status" or "sla", ..] => "Workflows",
                ["notification", "insight" or "savedsearch" or "quickfilter" or "hierarchypath", ..] => "Searches",
                ["notification", "identity" or "group" or "tenant", ..] => "Accounts",
                ["notification", "session" or "token", ..] => "Access",
                ["notification", ..] => "Administration",
                _ => "Other"
            };
        }

        /// <summary>
        /// Reads the recipient's settings including the original popup preference.
        /// </summary>
        /// <param name="ownerId">The recipient identifier.</param>
        /// <returns>The stored settings or the original in-app defaults.</returns>
        public static NotificationPreferences Get(Guid ownerId)
        {
            var settings = new NotificationPreferences();
            var value = ownerId == Guid.Empty ? null : CoreHub.SessionManager?.GetValue(ownerId, Scope, Field);
            if (value == Center)
            {
                settings.Popups = false;
            }
            else if (!string.IsNullOrEmpty(value) && value != All)
            {
                try
                {
                    settings._values = JsonSerializer.Deserialize<Dictionary<string, bool>>(value) ?? [];
                }
                catch (JsonException)
                {
                    // original defaults without email consent
                }
            }

            return settings;
        }

        /// <summary>
        /// Persists all choices for one recipient in a single preference record.
        /// </summary>
        /// <param name="ownerId">The recipient identifier.</param>
        public void Save(Guid ownerId)
        {
            CoreHub.SessionManager.SetValue(ownerId, Scope, Field, JsonSerializer.Serialize(_values));
        }
    }
}
