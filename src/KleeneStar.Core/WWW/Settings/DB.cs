using KleeneStar.Core.WebMaintenance;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSettingPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings
{
    /// <summary>
    /// The database settings page: the database in use, its schema, its largest tables and the
    /// backups, with a button that takes one now.
    /// </summary>
    /// <remarks>
    /// The database is configured in the settings file or by environment variables, so the page
    /// shows the configuration rather than editing it.
    /// </remarks>
    [Title("kleenestar.core:setting.database.title")]
    [WebIcon<IconDatabase>]
    [SettingGroup<SettingGroupSystemGeneral>()]
    [SettingSection(SettingSection.Secondary)]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class DB : ISettingPage<VisualTreeWebAppSetting>, IScopeAdmin
    {
        /// <summary>
        /// How many tables and backups the page lists.
        /// </summary>
        private const int Listed = 10;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public DB()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebAppSetting visualTree)
        {
            var settings = ModelHub.DatabaseSettings;
            var diagnostics = ModelHub.Diagnose();
            var panel = visualTree.Content.MainPanel;
            string T(string key) => I18N.Translate(renderContext, "kleenestar.core:setting.database." + key);
            ControlText Header(string key) => new()
            {
                Text = _ => T(key),
                TextColor = _ => new PropertyColorText(TypeColorText.Info),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            };

            // the connection
            panel.AddPrimary(Header("connection.header"));

            var connection = Properties();
            connection.AddRow(Label(T("status.label")), new ControlTableCellPanel().Add(new ControlBadge()
            {
                Value = _ => T(diagnostics.Connected ? "status.connected" : "status.failed"),
                BackgroundColor = _ => new PropertyColorBackgroundBadge(diagnostics.Connected
                    ? TypeColorBackgroundBadge.Success
                    : TypeColorBackgroundBadge.Danger)
            }));
            AddValue(connection, T("error.label"), diagnostics.Error);
            AddValue(connection, T("provider.label"), settings.Provider);
            AddValue(connection, T("version.label"), diagnostics.ServerVersion);
            AddValue(connection, T("datasource.label"), ModelHub.MaskConnectionString(settings.ConnectionString));
            AddValue(connection, T("file.label"), diagnostics.File);
            AddValue(connection, T("size.label"), diagnostics.Size is long size ? FormatSize(size) : null);
            panel.AddPrimary(connection);

            if (!diagnostics.Connected)
            {
                return;
            }

            // the schema
            panel.AddPrimary(Header("schema.header"));

            var schema = Properties();
            schema.AddRow(Label(T("schema.label")), new ControlTableCellPanel().Add(new ControlBadge()
            {
                Value = _ => diagnostics.PendingMigrations.Count == 0
                    ? T("schema.current")
                    : string.Format(CultureInfo.CurrentCulture, T("schema.pending"), diagnostics.PendingMigrations.Count),
                BackgroundColor = _ => new PropertyColorBackgroundBadge(diagnostics.PendingMigrations.Count == 0
                    ? TypeColorBackgroundBadge.Success
                    : TypeColorBackgroundBadge.Warning)
            }));
            AddValue(schema, T("schema.applied"), diagnostics.AppliedMigrations.Count.ToString(CultureInfo.CurrentCulture));
            AddValue(schema, T("schema.last"), diagnostics.AppliedMigrations.LastOrDefault());
            panel.AddPrimary(schema);

            // the largest tables
            panel.AddPrimary(Header("tables.header"));
            panel.AddPrimary(new ControlText()
            {
                Text = _ => string.Format(CultureInfo.CurrentCulture, T("tables.total"),
                    diagnostics.Tables.Count, diagnostics.Tables.Sum(x => x.Rows).ToString("N0", CultureInfo.CurrentCulture)),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            var tables = new ControlTable() { Striped = _ => TypeStripedTable.Row }
                .AddColumns(TableTemplates.PageColumn(T("tables.name")), TableTemplates.PageColumn(T("tables.rows")));

            foreach (var table in diagnostics.Tables.Take(Listed))
            {
                tables.AddRow(Label(table.Name), Label(table.Rows.ToString("N0", CultureInfo.CurrentCulture)));
            }

            panel.AddPrimary(tables);

            // the backups
            panel.AddPrimary(Header("backup.header"));

            if (!ModelHub.IsSqlite)
            {
                panel.AddPrimary(new ControlText()
                {
                    Text = _ => T("backup.external"),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
                });

                return;
            }

            var backups = DatabaseBackups.List();

            var backup = Properties();
            AddValue(backup, T("backup.directory"), DatabaseBackups.Directory);
            AddValue(backup, T("backup.schedule"), settings.BackupIntervalHours > 0
                ? string.Format(CultureInfo.CurrentCulture, T("backup.every"), settings.BackupIntervalHours, Math.Max(1, settings.BackupKeep))
                : T("backup.off"));
            panel.AddPrimary(backup);

            if (backups.Count == 0)
            {
                panel.AddPrimary(new ControlText()
                {
                    Text = _ => T("backup.none"),
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
                });
            }
            else
            {
                var list = new ControlTable() { Striped = _ => TypeStripedTable.Row }
                    .AddColumns
                    (
                        TableTemplates.PageColumn(T("backup.file")),
                        TableTemplates.PageColumn(T("backup.created"), TableTemplates.PageMoments(renderContext.Request)),
                        TableTemplates.PageColumn(T("size.label"))
                    );

                foreach (var entry in backups.Take(Listed))
                {
                    list.AddRow(Label(entry.File), Label(TableTemplates.Moment(entry.Created)), Label(FormatSize(entry.Size)));
                }

                panel.AddPrimary(list);
            }

            var form = new ControlDataForm("kleenestar-database-backup-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Maintenance.Backups>()?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:setting.database.backup.create",
                Icon = _ => new IconDatabase(),
                Color = _ => new PropertyColorButton(TypeColorButton.Primary)
            });
            panel.AddPrimary(form);
        }

        /// <summary>
        /// Writes a number of bytes in the largest unit that keeps it readable.
        /// </summary>
        /// <param name="bytes">The bytes.</param>
        /// <returns>The text, in the current culture.</returns>
        internal static string FormatSize(long bytes)
        {
            string[] units = ["B", "KB", "MB", "GB", "TB"];
            var value = (double)bytes;
            var unit = 0;

            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return value.ToString(unit == 0 ? "0" : "0.0", CultureInfo.CurrentCulture) + " " + units[unit];
        }

        /// <summary>
        /// Creates a two column table of names and values.
        /// </summary>
        /// <returns>The table.</returns>
        private static IControlTable Properties()
        {
            return new ControlTable()
            {
                Striped = _ => TypeStripedTable.Row,
                SuppressHeaders = _ => true
            }
                .AddColumn("")
                .AddColumn("");
        }

        /// <summary>
        /// Creates a cell of plain text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The cell.</returns>
        private static ControlTableCell Label(string text)
        {
            return new ControlTableCell() { Text = _ => text };
        }

        /// <summary>
        /// Adds a named value, unless there is none.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="name">The translated name.</param>
        /// <param name="value">The value.</param>
        private static void AddValue(IControlTable table, string name, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            table.AddRow(Label(name), new ControlTableCellPanel().Add(new ControlText()
            {
                Text = _ => value,
                Format = _ => TypeFormatText.Code
            }));
        }
    }
}
