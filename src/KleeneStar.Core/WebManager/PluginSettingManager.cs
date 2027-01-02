using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The settings plugins keep in the database, for the whole installation or for one workspace.
    /// </summary>
    public sealed class PluginSettingManager : IPluginSettingManager
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// Raised after a setting was saved.
        /// </summary>
        public event EventHandler<PluginSetting> SettingUpdated;

        /// <summary>
        /// Raised after a setting was removed.
        /// </summary>
        public event EventHandler<PluginSetting> SettingRemoved;

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The HTTP server context.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private PluginSettingManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns a setting with the account that saved it and when.
        /// </summary>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns>The setting, or <see langword="null"/>.</returns>
        public PluginSetting GetSetting(string pluginId, string name, Guid? workspaceId = null)
        {
            return ModelHub.GetPluginSetting(Required(pluginId, nameof(pluginId)), workspaceId, Required(name, nameof(name)));
        }

        /// <summary>
        /// Returns the settings of one name over all workspaces.
        /// </summary>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <returns>The settings.</returns>
        public IReadOnlyList<PluginSetting> GetSettings(string pluginId, string name)
        {
            return ModelHub.GetPluginSettings(Required(pluginId, nameof(pluginId)), Required(name, nameof(name)));
        }

        /// <summary>
        /// Returns the value of a setting.
        /// </summary>
        /// <typeparam name="T">The type the JSON document is read as.</typeparam>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns>The value, or <see langword="null"/> when there is none or it does not read.</returns>
        public T Get<T>(string pluginId, string name, Guid? workspaceId = null)
            where T : class
        {
            var value = GetSetting(pluginId, name, workspaceId)?.Value;

            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<T>(value, JsonOptions);
            }
            catch (JsonException ex)
            {
                _httpServerContext?.Log?.Exception(ex);

                return null;
            }
        }

        /// <summary>
        /// Saves a setting.
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="value">The value, written as JSON.</param>
        /// <param name="identityId">The account that saves it, or <see cref="Guid.Empty"/>.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns>The stored setting.</returns>
        public PluginSetting Set<T>(string pluginId, string name, T value, Guid identityId, Guid? workspaceId = null)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(value);

            var setting = ModelHub.SetPluginSetting
            (
                Required(pluginId, nameof(pluginId)),
                workspaceId,
                Required(name, nameof(name)),
                JsonSerializer.Serialize(value, JsonOptions),
                identityId == Guid.Empty ? null : identityId
            );

            SettingUpdated?.Invoke(this, setting);

            return setting;
        }

        /// <summary>
        /// Removes a setting.
        /// </summary>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns><see langword="true"/> when there was one.</returns>
        public bool Remove(string pluginId, string name, Guid? workspaceId = null)
        {
            var setting = ModelHub.RemovePluginSetting(Required(pluginId, nameof(pluginId)), workspaceId, Required(name, nameof(name)));

            if (setting is null)
            {
                return false;
            }

            SettingRemoved?.Invoke(this, setting);

            return true;
        }

        /// <summary>
        /// Returns a name in the spelling it is stored under.
        /// </summary>
        /// <param name="text">The name.</param>
        /// <param name="parameter">The parameter it was passed as.</param>
        /// <returns>The name, trimmed and in lower case.</returns>
        private static string Required(string text, string parameter)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text, parameter);

            return text.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Releases the resources of the manager.
        /// </summary>
        public void Dispose()
        {
        }
    }
}
