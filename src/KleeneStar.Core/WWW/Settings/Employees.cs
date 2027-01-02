using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebSettingPage;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSettingPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings
{
    /// <summary>
    /// The setting page of the employee directory: which class holds the employees, and which of
    /// its fields name the account and the line manager (<see cref="EmployeeDirectory"/>).
    /// </summary>
    [Title("kleenestar.core:setting.employees.title")]
    [WebIcon<IconIdBadge>]
    [SettingGroup<SettingGroupIdentityGeneral>()]
    [SettingSection(SettingSection.Primary)]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class Employees : ISettingPage<VisualTreeWebAppSetting>, IScopeAdmin
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Employees()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebAppSetting visualTree)
        {
            if (!AccountAuthorization.IsAdministrator(renderContext.Request))
            {
                throw PageAuthorization.Refuse();
            }

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:setting.employees.description"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            if (EmployeeDirectory.Settings is not null)
            {
                var accounts = CoreHub.IdentityManager.GetIdentities(new Query<Model.Entities.Identity>()).Where(x => x.State == IdentityState.Active).ToList();
                var linked = EmployeeDirectory.CountLinked(accounts);

                visualTree.Content.MainPanel.AddPrimary(new ControlText()
                {
                    Text = _ => I18N.Translate
                    (
                        renderContext.Request,
                        "kleenestar.core:setting.employees.state.linked",
                        linked.ToString(CultureInfo.InvariantCulture),
                        accounts.Count.ToString(CultureInfo.InvariantCulture)
                    ),
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
                });
            }

            visualTree.Content.MainPanel.AddPrimary(CreateForm());
        }

        /// <summary>
        /// Creates the form that names the class and its fields.
        /// </summary>
        /// <returns>The form.</returns>
        private static ControlDataForm CreateForm()
        {
            var form = new ControlDataForm("setting-employees-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Employees.Index>()?.ToString()),
                Method = _ => RequestMethod.PUT,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };
            var @class = new ControlFormItemInputSelection("setting-employees-class")
            {
                Name = _ => "classId",
                Label = _ => "kleenestar.core:setting.employees.class.label",
                Help = _ => "kleenestar.core:setting.employees.class.help",
                Placeholder = _ => "kleenestar.core:setting.employees.class.placeholder"
            };

            ControlFormItemInputSelection People(string id, string name, string label, string help)
            {
                return new ControlFormItemInputSelection(id)
                {
                    Name = _ => name,
                    Label = _ => label,
                    Help = _ => help,
                    DependsOn = _ => "classId"
                };
            }

            var account = People("setting-employees-account", "accountFieldId", "kleenestar.core:setting.employees.account.label", "kleenestar.core:setting.employees.account.help");
            var manager = People("setting-employees-manager", "managerFieldId", "kleenestar.core:setting.employees.manager.label", null);

            foreach (var item in CoreHub.ClassManager.GetClasses(new Query<Model.Entities.Class>()).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var fields = EmployeeDirectory.PersonFields(item.Id);

                if (fields.Count < 2)
                {
                    continue;
                }

                var classId = item.Id.ToString();
                var workspace = CoreHub.WorkspaceManager.GetWorkspace(item.WorkspaceId);
                var text = workspace is null ? item.Name : $"{item.Name} · {workspace.Name}";
                var image = item.Icon?.Uri;

                @class.Add(new ControlFormItemInputSelectionItem(classId)
                {
                    Text = _ => text,
                    Image = _ => image,
                    Icon = _ => image is null ? new IconIdBadge() : null
                });

                foreach (var field in fields)
                {
                    var name = field.DisplayName ?? field.Name;

                    foreach (var selection in new[] { account, manager })
                    {
                        selection.Add(new ControlFormItemInputSelectionItem(field.Id.ToString())
                        {
                            Text = _ => name,
                            Icon = _ => new IconUser(),
                            Requires = _ => [classId]
                        });
                    }
                }
            }

            form.Add(@class);
            form.Add(account);
            form.Add(manager);

            return form;
        }
    }
}
