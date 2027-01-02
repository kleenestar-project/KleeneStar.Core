using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The settings plugins keep in the database, for the whole installation or for one workspace.
    /// </summary>
    /// <remarks>
    /// An optional plugin has no table of its own: what it has to remember is one JSON document
    /// per name. Whoever writes a setting checks beforehand that the caller may; the manager does
    /// not ask. Secrets do not belong here, they come from the settings of the server.
    /// </remarks>
    public interface IPluginSettingManager : IComponentManager
    {
        /// <summary>
        /// Raised after a setting was saved.
        /// </summary>
        event EventHandler<PluginSetting> SettingUpdated;

        /// <summary>
        /// Raised after a setting was removed.
        /// </summary>
        event EventHandler<PluginSetting> SettingRemoved;

        /// <summary>
        /// Returns a setting with the account that saved it and when.
        /// </summary>
        /// <param name="pluginId">The id of the plugin, for example <c>kleenestar.core</c>.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns>The setting, or <see langword="null"/>.</returns>
        PluginSetting GetSetting(string pluginId, string name, Guid? workspaceId = null);

        /// <summary>
        /// Returns the settings of one name over all workspaces.
        /// </summary>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <returns>The settings.</returns>
        IReadOnlyList<PluginSetting> GetSettings(string pluginId, string name);

        /// <summary>
        /// Returns the value of a setting.
        /// </summary>
        /// <typeparam name="T">The type the JSON document is read as.</typeparam>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns>The value, or <see langword="null"/> when there is none or it does not read.</returns>
        T Get<T>(string pluginId, string name, Guid? workspaceId = null)
            where T : class;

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
        PluginSetting Set<T>(string pluginId, string name, T value, Guid identityId, Guid? workspaceId = null)
            where T : class;

        /// <summary>
        /// Removes a setting.
        /// </summary>
        /// <param name="pluginId">The id of the plugin.</param>
        /// <param name="name">The name of the setting.</param>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for the installation.</param>
        /// <returns><see langword="true"/> when there was one.</returns>
        bool Remove(string pluginId, string name, Guid? workspaceId = null);
    }
}
