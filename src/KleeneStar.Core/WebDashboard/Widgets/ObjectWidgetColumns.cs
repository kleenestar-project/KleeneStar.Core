using System;
using System.Collections.Generic;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The columns a list of objects can show beside the title. The settings of a widget say
    /// which (<c>col_{key}</c>); key, state and last change are shown unless switched off.
    /// </summary>
    internal static class ObjectWidgetColumns
    {
        /// <summary>
        /// The columns in the order they stand, with whether a new widget shows them.
        /// </summary>
        private static readonly (string Key, bool Default)[] All =
        [
            ("key", true), ("class", false), ("workspace", false), ("assignee", false),
            ("creator", false), ("created", false), ("updated", true), ("state", true)
        ];

        /// <summary>
        /// Turns a list answer into a table of the chosen columns.
        /// </summary>
        /// <param name="data">The list, its items in the order of the objects.</param>
        /// <param name="objects">The objects listed.</param>
        /// <param name="context">The board and the settings.</param>
        public static void Apply(DashboardWidgetData data, IReadOnlyList<ObjectEntity> objects, DashboardWidgetContext context)
        {
            var chosen = All.Where(x => context.Flag("col_" + x.Key, x.Default)).Select(x => x.Key).ToList();
            var accounts = new Dictionary<Guid, string>();

            string Account(Guid? id)
            {
                if (id is not Guid value)
                {
                    return null;
                }

                if (!accounts.TryGetValue(value, out var name))
                {
                    var identity = CoreHub.IdentityManager.GetIdentity(value);
                    accounts[value] = name = identity?.Name ?? identity?.UserName;
                }

                return name;
            }

            data.Columns =
            [
                .. chosen.Select(x => new DashboardWidgetColumn
                {
                    Key = x,
                    Label = context.Translate("kleenestar.core:dashboard.widget.column." + x)
                })
            ];

            for (var index = 0; index < objects.Count; index++)
            {
                var @object = objects[index];
                var item = data.Items[index];

                item.Cells =
                [
                    .. chosen.Select(column => column switch
                    {
                        "key" => new DashboardWidgetCell { Text = @object.Key },
                        "class" => new DashboardWidgetCell { Text = CoreHub.ClassManager.GetClass(@object.ClassId)?.Name },
                        "workspace" => new DashboardWidgetCell { Text = context.Workspaces.FirstOrDefault(x => x.Id == @object.WorkspaceId)?.Name },
                        "assignee" => new DashboardWidgetCell { Text = Account(@object.AssigneeId) },
                        "creator" => new DashboardWidgetCell { Text = Account(@object.CreatorId) },
                        "created" => new DashboardWidgetCell { Date = @object.Created },
                        "updated" => new DashboardWidgetCell { Date = @object.Updated },
                        _ => new DashboardWidgetCell { Text = item.Badge, Tone = item.Badge is null ? null : item.Tone ?? "secondary" }
                    })
                ];
            }
        }
    }
}
