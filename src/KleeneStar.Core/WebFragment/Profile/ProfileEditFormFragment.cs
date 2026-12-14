using System.Globalization;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Edits the caller's contact details and regional preferences in a single form.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Index>]
    [Cache]
    public sealed class ProfileEditFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Gets the input control for the profile picture.
        /// </summary>
        public ControlFormItemInputAvatar Avatar { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Avatar),
            Label = _ => "kleenestar.core:profile.field.avatar.label",
            Help = _ => "kleenestar.core:profile.field.avatar.help"
        };

        /// <summary>
        /// Gets the input control for the display name.
        /// </summary>
        public ControlFormItemInputText DisplayName { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Name),
            Label = _ => "kleenestar.core:profile.field.displayname.label",
            Help = _ => "kleenestar.core:profile.field.displayname.placeholder",
            Required = _ => true
        };

        /// <summary>
        /// Gets the input control for the self-description.
        /// </summary>
        public ControlFormItemInputText Bio { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Bio),
            Label = _ => "kleenestar.core:profile.field.bio.label",
            Help = _ => "kleenestar.core:profile.field.bio.placeholder",
            Format = _ => TypeEditTextFormat.Multiline,
            Rows = _ => 3,
            Required = _ => false
        };

        /// <summary>
        /// Gets the combined country selector and national phone number input.
        /// </summary>
        public ControlFormItemInputPhone Phone { get; } = new()
        {
            Name = _ => global::KleeneStar.Core.WWW.Api._1_.Profile.Index.PhoneNumberField,
            Label = _ => "kleenestar.core:profile.field.phone.label",
            Help = _ => "kleenestar.core:profile.field.phone.placeholder",
            Country = context => context?.Request?.Culture is { IsNeutralCulture: true } culture
                ? CultureInfo.CreateSpecificCulture(culture.Name).Name.Split('-')[^1]
                : null,
            Placeholder = _ => "151 23456789",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input control for the personal web site.
        /// </summary>
        public ControlFormItemInputText Website { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Website),
            Label = _ => "kleenestar.core:profile.field.website.label",
            Help = _ => "kleenestar.core:profile.field.website.placeholder",
            Placeholder = _ => "example.com",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input control for the location.
        /// </summary>
        public ControlFormItemInputText Location { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Location),
            Label = _ => "kleenestar.core:profile.field.location.label",
            Help = _ => "kleenestar.core:profile.field.location.placeholder",
            Required = _ => false
        };

        /// <summary>
        /// Gets the input control for the job title.
        /// </summary>
        public ControlFormItemInputText Position { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Position),
            Label = _ => "kleenestar.core:profile.field.position.label",
            Help = _ => "kleenestar.core:profile.field.position.placeholder",
            Required = _ => false
        };

        /// <summary>
        /// Gets the read-only control showing the login e-mail address.
        /// </summary>
        public ControlFormItemInputText Email { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Email),
            Label = _ => "kleenestar.core:profile.account.email.label",
            Help = _ => "kleenestar.core:profile.account.email.help",
            Disabled = _ => true
        };

        /// <summary>
        /// Gets the read-only control showing the user name.
        /// </summary>
        public ControlFormItemInputText UserName { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.UserName),
            Label = _ => "kleenestar.core:profile.account.username.label",
            Help = _ => "kleenestar.core:profile.account.username.help",
            Disabled = _ => true
        };

        /// <summary>
        /// Gets the interface languages with translations available in the application.
        /// </summary>
        public ControlFormItemInputCombo Language { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.Language),
            Label = _ => "kleenestar.core:profile.account.language.label",
            Help = _ => "kleenestar.core:profile.account.language.help"
        };

        /// <summary>
        /// Gets the selection control for the time zone.
        /// </summary>
        public ControlFormItemInputCombo TimeZone { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.TimeZone),
            Label = _ => "kleenestar.core:profile.account.timezone.label",
            Help = _ => "kleenestar.core:profile.account.timezone.help"
        };

        /// <summary>
        /// Gets the selection control for the date format.
        /// </summary>
        public ControlFormItemInputCombo DateFormat { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.DateFormat),
            Label = _ => "kleenestar.core:profile.account.dateformat.label",
            Help = _ => "kleenestar.core:profile.account.dateformat.help"
        };

        /// <summary>
        /// Gets the selection control for the first day of the week.
        /// </summary>
        public ControlDataFormItemInputSelection WeekStart { get; } = new()
        {
            Name = _ => nameof(Model.Entities.Identity.WeekStart),
            Label = _ => "kleenestar.core:profile.account.weekstart.label",
            Help = _ => "kleenestar.core:profile.account.weekstart.help",
            StickySelection = _ => true,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Profile.Weekstart>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ProfileEditFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Language.Add(new ControlFormItemInputComboItem
            {
                Value = _ => ProfileRegionalFormats.Automatic,
                Text = _ => "kleenestar.core:profile.account.language.automatic"
            });
            foreach (var language in ProfileRegionalFormats.Languages)
            {
                Language.Add(new ControlFormItemInputComboItem
                {
                    Value = _ => language.Country,
                    Text = _ => language.Label
                });
            }

            DateFormat.Add(new ControlFormItemInputComboItem
            {
                Value = _ => ProfileRegionalFormats.Automatic,
                Text = _ => "kleenestar.core:profile.account.dateformat.automatic"
            });

            TimeZone.Add(new ControlFormItemInputComboItem()
            {
                Value = _ => ProfileRegionalFormats.Automatic,
                Text = context => I18N.Translate(context.Request, "kleenestar.core:profile.account.timezone.automatic",
                    ProfileRegionalFormats.DescribeAutomaticTimeZone())
            });

            foreach (var (id, label) in ProfileRegionalFormats.TimeZones)
            {
                TimeZone.Add(new ControlFormItemInputComboItem()
                {
                    Value = _ => id,
                    Text = _ => label
                });
            }

            foreach (var pattern in ProfileRegionalFormats.DatePatterns)
            {
                DateFormat.Add(new ControlFormItemInputComboItem()
                {
                    Value = _ => pattern,
                    Text = context => ProfileRegionalFormats.DescribeDatePattern(pattern, context.Request.Culture)
                });
            }

            Add(new ControlFormItemStaticText("profile-account")
            {
                Text = _ => "kleenestar.core:profile.account.header",
                Role = _ => "heading",
                Classes = ["h5", "mt-2"]
            });
            Add(UserName, Email);

            Add(new ControlFormItemStaticText("profile-details")
            {
                Text = _ => "kleenestar.core:profile.header",
                Role = _ => "heading",
                Classes = ["h5", "mt-4"]
            });
            Add(Avatar, DisplayName, Bio, Phone, Website, Location, Position);
            Add(Language, TimeZone, DateFormat, WeekStart);

            SuccessAction = _ => TypeRestFormSuccess.Reload;
            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Profile.Index>();

            ItemId = renderContext => CoreHub.SessionManager
                .GetCurrentIdentityId(renderContext?.Request)
                .ToString();
        }
    }
}
