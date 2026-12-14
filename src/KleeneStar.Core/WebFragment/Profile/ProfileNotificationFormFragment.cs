using KleeneStar.Core.WebManager;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Lets the caller choose the delivery channels for each notification topic.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Notifications>]
    [Cache]
    public sealed class ProfileNotificationFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Builds the delivery choices for the signed in account.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ProfileNotificationFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            var mode = new ControlFormItemInputCombo
            {
                Name = _ => NotificationPreferences.Field,
                Label = _ => "kleenestar.core:profile.notifications.mode"
            };
            mode.Add(new ControlFormItemInputComboItem
            {
                Value = _ => NotificationPreferences.All,
                Text = _ => "kleenestar.core:profile.notifications.all"
            }, new ControlFormItemInputComboItem
            {
                Value = _ => NotificationPreferences.Center,
                Text = _ => "kleenestar.core:profile.notifications.center"
            });
            Add(mode);
            Add(new ControlFormItemStaticText("notification-email-status")
            {
                Text = context => !NotificationPreferences.EmailAvailable(CoreHub.ComponentHub?.EmailManager)
                    ? "kleenestar.core:profile.notifications.disabled"
                    : string.IsNullOrWhiteSpace(CoreHub.IdentityManager.GetCurrentIdentity(context.Request)?.Email)
                        ? "kleenestar.core:profile.notifications.noaddress"
                        : "kleenestar.core:profile.notifications.address",
                Classes = ["small", "text-body-secondary", "mb-2"]
            });

            foreach (var topic in NotificationPreferences.Topics)
            {
                var row = new ControlFormItemPanel("notification-" + topic)
                {
                    Classes = ["ks-notification-preference", "border-bottom", "py-2"]
                };
                row.Add(new ControlFormItemStaticText
                {
                    Text = _ => "kleenestar.core:profile.notifications.topic." + topic.ToLowerInvariant(),
                    Classes = ["mb-0"]
                });
                row.Add(Channel("InApp" + topic, "kleenestar.core:profile.notifications.inapp"));
                row.Add(Channel("Email" + topic, "kleenestar.core:profile.notifications.email"));
                Add(row);
            }

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Profile.Index>();
            ItemId = context => CoreHub.SessionManager.GetCurrentIdentityId(context.Request).ToString();
            SuccessAction = _ => TypeRestFormSuccess.Reload;
        }

        /// <summary>
        /// Creates a named switch with a unique label target for one topic.
        /// </summary>
        /// <param name="field">The preference field for the topic and channel.</param>
        /// <param name="description">The translation key of the channel name.</param>
        /// <returns>The switch bound to the profile endpoint.</returns>
        private static ControlFormItemInputCheck Channel(string field, string description)
        {
            return new ControlFormItemInputCheck("notification-" + field)
            {
                Name = _ => field,
                Description = _ => description,
                Layout = _ => TypeLayoutCheck.Switch,
                Classes = ["mb-0"]
            };
        }
    }
}
