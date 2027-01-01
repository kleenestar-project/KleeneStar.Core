using KleeneStar.Core.WebFragment.Profile;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebLog;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;
using ProfileEndpoint = global::KleeneStar.Core.WWW.Api._1_.Profile.Index;
using ProfileExport = global::KleeneStar.Core.WWW.Api._1_.Profile.Export;
using TokenEndpoint = global::KleeneStar.Core.WWW.Api._1_.Profile.Tokens.Index;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the personal settings shared by the profile forms and their endpoints.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestProfileSettings
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>
        /// Verifies that the account comes first and the profile includes the regional controls on the same form.
        /// </summary>
        [Fact]
        public void AccountPrecedesProfileAndRegion()
        {
            // arrange
            var form = new ProfileEditFormFragment(null);

            // act
            var items = form.Items.ToList();
            var headings = items.OfType<ControlFormItemStaticText>().ToList();

            // validation
            Assert.Equal(2, headings.Count);
            Assert.Equal("kleenestar.core:profile.account.header", headings[0].Text(null));
            Assert.Equal("kleenestar.core:profile.header", headings[1].Text(null));
            Assert.Equal([headings[0], form.UserName, form.Email], items.Take(3));
            Assert.Same(headings[1], items[3]);
            Assert.Contains(form.Phone, items);
            Assert.Equal([form.Language, form.TimeZone, form.DateFormat, form.WeekStart], items.TakeLast(4));
        }

        /// <summary>
        /// Verifies that only the caller can download the selected profile fields.
        /// </summary>
        [Fact]
        public void ExportExcludesCredentials()
        {
            // arrange
            var owner = Seed();
            var endpoint = new ProfileExport();

            // act
            var anonymous = endpoint.Get(null);
            using var acting = CoreHub.SessionManager.BeginIdentity(owner.Id);
            var response = endpoint.Get(null);
            using var document = JsonDocument.Parse(Assert.IsType<byte[]>(response.Content));

            // validation
            Assert.IsType<ResponseForbidden>(anonymous);
            Assert.Equal("no-store", response.Header.CacheControl);
            Assert.Equal(owner.Email, document.RootElement.GetProperty("Email").GetString());
            Assert.False(document.RootElement.TryGetProperty("PasswordHash", out _));
            Assert.DoesNotContain(owner.PasswordHash, document.RootElement.GetRawText());
        }

        /// <summary>
        /// Verifies that delivery changes affect only the caller and leave the profile intact.
        /// </summary>
        [Fact]
        public void NotificationPreferenceIsPersonalAndReversible()
        {
            // arrange
            var owner = Seed();
            var endpoint = new ProfileEndpoint();
            var update = typeof(ProfileEndpoint).GetMethod("Update", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);
            var retrieve = typeof(ProfileEndpoint).GetMethod("RetrieveForUpdate", Instance, [typeof(IRequest), typeof(Identity)]);

            string ReadMode(Identity account)
            {
                var response = (IRestApiCrudResultRetrieve)retrieve.Invoke(endpoint, [null, account]);
                return (string)Assert.IsAssignableFrom<IDictionary<string, object>>(response.Data)["NotificationMode"];
            }

            // act
            update.Invoke(endpoint, [owner, new RestApiCrudFormData { ["NotificationMode"] = "center" }, null]);
            var saved = ReadMode(owner);
            var other = ReadMode(new Identity { Id = Guid.NewGuid() });
            update.Invoke(endpoint, [owner, new RestApiCrudFormData { ["NotificationMode"] = "all" }, null]);

            // validation
            Assert.Equal("center", saved);
            Assert.Equal("all", other);
            Assert.Equal("all", ReadMode(owner));
            Assert.Equal(owner.Name, CoreHub.IdentityManager.GetIdentity(owner.Id).Name);
        }

        /// <summary>
        /// Verifies that a request with no recognized profile fields cannot report a successful save.
        /// </summary>
        [Fact]
        public void UnrecognizedFormIsRejected()
        {
            // arrange
            var owner = Seed();
            var payload = new RestApiCrudFormData { ["id"] = owner.Id.ToString() };
            var validate = typeof(ProfileEndpoint).GetMethod("Validate", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);

            // act
            var result = (IRestApiValidationResult)validate.Invoke(new ProfileEndpoint(), [owner, payload, CreateRequest()]);

            // validation
            Assert.NotEmpty(result.Errors);
        }

        /// <summary>
        /// Verifies that a partial profile update controls each delivery channel independently.
        /// </summary>
        /// <param name="inApp">Whether the recipient selected the notification center.</param>
        /// <param name="email">Whether the recipient selected email.</param>
        /// <param name="enabled">Whether the server supports email.</param>
        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, true)]
        [InlineData(false, true, true)]
        [InlineData(false, false, true)]
        [InlineData(true, true, false)]
        public void NotificationChannelsAreIndependent(bool inApp, bool email, bool enabled)
        {
            // arrange
            var owner = Seed();
            using var acting = CoreHub.SessionManager.BeginIdentity(owner.Id);
            var hub = DispatchProxy.Create<IComponentHub, SilentHub>();
            var services = new RecordingSender { IsAvailable = enabled };
            CoreHub.NotificationMailManager.Register(services);
            using var manager = (NotificationCenterManager)Activator.CreateInstance(typeof(NotificationCenterManager),
                Instance, null, [hub, null], null);
            var endpoint = new ProfileEndpoint();
            var update = typeof(ProfileEndpoint).GetMethod("Update", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);
            var retrieve = typeof(ProfileEndpoint).GetMethod("RetrieveForUpdate", Instance, [typeof(IRequest), typeof(Identity)]);
            CoreHub.SessionManager.SetValue(owner.Id, "profile.notifications", "NotificationMode", "center");

            // act
            update.Invoke(endpoint, [owner, new RestApiCrudFormData { ["EmailApprovalRequests"] = email }, null]);
            update.Invoke(endpoint, [owner, new RestApiCrudFormData { ["InAppApprovalRequests"] = inApp }, null]);
            var saved = (IRestApiCrudResultRetrieve)retrieve.Invoke(endpoint, [null, owner]);
            var request = manager.Record("kleenestar.core:approval.notification.title", "kleenestar.core:approval.notification.pending", "Request A");
            var result = manager.Record("kleenestar.core:approval.notification.title", "kleenestar.core:approval.notification.approved", "Request B");

            // validation
            var fields = Assert.IsAssignableFrom<IDictionary<string, object>>(saved.Data);
            Assert.Equal("center", fields["NotificationMode"]);
            Assert.Equal(email, fields["EmailApprovalRequests"]);
            Assert.Equal(inApp, fields["InAppApprovalRequests"]);
            Assert.Equal(false, fields["EmailApprovalResults"]);
            Assert.Equal(inApp, request is not null);
            Assert.NotNull(result);
            Assert.Equal(inApp ? 2 : 1, manager.GetUnreadCount(null));
            if (email && enabled)
            {
                var sent = Assert.Single(services.Sent);
                Assert.Equal(owner.Email, sent.Recipient);
                Assert.Contains("Request A", sent.Body);
                Assert.DoesNotContain("Request B", sent.Body);
                Assert.DoesNotContain(owner.PasswordHash, sent.Body);
            }
            else
            {
                Assert.Empty(services.Sent);
            }

            CoreHub.NotificationMailManager.Unregister(services);
        }

        /// <summary>
        /// Stands in for a component hub that answers nothing.
        /// </summary>
        public class SilentHub : DispatchProxy
        {
            /// <summary>
            /// Answers every call with nothing.
            /// </summary>
            /// <param name="targetMethod">The requested method.</param>
            /// <param name="args">Its arguments.</param>
            /// <returns>Null.</returns>
            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                return null;
            }
        }

        /// <summary>
        /// Records the mails instead of contacting a server.
        /// </summary>
        public sealed class RecordingSender : INotificationMailSender
        {
            /// <summary>
            /// Gets or sets whether the server is configured.
            /// </summary>
            public bool IsAvailable { get; set; }

            /// <summary>
            /// Gets the mails taken.
            /// </summary>
            public List<(string Recipient, string Body)> Sent { get; } = [];

            /// <summary>
            /// Records a mail.
            /// </summary>
            /// <param name="key">The key of the mail.</param>
            /// <param name="recipient">The address.</param>
            /// <param name="subject">The subject.</param>
            /// <param name="body">The text.</param>
            public void Send(string key, string recipient, string subject, string body)
            {
                Sent.Add((recipient, body));
            }
        }

        /// <summary>
        /// Verifies that WebExpress applies preferences to the current request alone.
        /// </summary>
        [Fact]
        public void RegionalPreferencesAreRequestScoped()
        {
            // arrange
            var request = CreateRequest();
            var browser = CreateRequest();
            var owner = new Identity { Language = "de", WeekStart = WeekStart.Saturday, DateFormat = "dd/MM/yyyy" };
            var formats = typeof(ProfileEndpoint).Assembly.GetType("KleeneStar.Core.WebFragment.Profile.ProfileRegionalFormats");

            // act
            formats.GetMethod("Apply").Invoke(null, [request, owner]);

            // validation
            Assert.Equal("de", request.Culture.TwoLetterISOLanguageName);
            Assert.Equal("21/05/2026", new DateTime(2026, 5, 21).ToString("d", request.Culture));
            Assert.Equal("dd/MM/yyyy", request.Culture.DateTimeFormat.ShortDatePattern);
            Assert.Equal(DayOfWeek.Saturday, request.Culture.DateTimeFormat.FirstDayOfWeek);
            Assert.Equal("en", browser.Culture.TwoLetterISOLanguageName);
        }

        /// <summary>
        /// Verifies that a stored setting the form does not offer survives a save, while the
        /// automatic entry resets it.
        /// </summary>
        [Fact]
        public void UnofferedSettingsAreKept()
        {
            // arrange
            var owner = Seed();
            var payload = new RestApiCrudFormData
            {
                ["Name"] = "Owner",
                ["Language"] = "",
                ["TimeZone"] = "",
                ["DateFormat"] = "auto"
            };
            var validate = typeof(ProfileEndpoint).GetMethod("Validate", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);

            // act
            var result = (IRestApiValidationResult)validate.Invoke(new ProfileEndpoint(), [owner, payload, CreateRequest()]);

            // validation
            Assert.Empty(result.Errors);
            Assert.False(payload.ContainsKey("Language"));
            Assert.False(payload.ContainsKey("TimeZone"));
            Assert.True(payload.ContainsKey("DateFormat"));
            Assert.Null(payload["DateFormat"]);
        }

        /// <summary>
        /// Verifies that invalid selections and self delegation are rejected before saving.
        /// </summary>
        [Fact]
        public void InvalidChoicesAreRejected()
        {
            // arrange
            var owner = Seed();
            var payload = new RestApiCrudFormData
            {
                ["DateFormat"] = "dd.mm.yyyy",
                ["TimeZone"] = "unknown",
                ["WeekStart"] = "unknown",
                ["Language"] = "unknown",
                ["NotificationMode"] = "unknown",
                ["EmailComments"] = "invalid",
                ["InAppApprovalRequests"] = "",
                ["DeputyId"] = owner.Id.ToString()
            };
            var validate = typeof(ProfileEndpoint).GetMethod("Validate", Instance, [typeof(Identity), typeof(RestApiCrudFormData), typeof(IRequest)]);

            // act
            var result = (IRestApiValidationResult)validate.Invoke(new ProfileEndpoint(), [owner, payload, CreateRequest()]);

            // validation
            foreach (var key in payload.Keys)
            {
                Assert.Contains(result.Errors, error => string.Equals(key, error.Field, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Verifies that a token ends in the future and within the lifetime the server allows, and
        /// that a maximum of a hundred years or more is none.
        /// </summary>
        /// <param name="maximum">The configured maximum, or null when the setting is missing.</param>
        /// <param name="limit">The days the tokens are held to, or null for any number.</param>
        [Theory]
        [InlineData(null, 90)]
        [InlineData("30.00:00:00", 30)]
        [InlineData("36500.00:00:00", null)]
        [InlineData("99999.00:00:00", null)]
        public void TokenExpiryStaysWithinTheLimit(string maximum, int? limit)
        {
            // arrange
            Seed();
            var server = CoreHub.HttpServerContext;

            try
            {
                SetServer(CreateServer(new Dictionary<string, string>
                {
                    ["WebExpress:Authentication:MaximumPersonalAccessTokenLifetime"] = maximum
                }));

                // act
                var blank = ValidateToken(null);
                var past = ValidateToken(DateTime.UtcNow.AddDays(-1));
                var within = ValidateToken(DateTime.UtcNow.AddDays((limit ?? 1000) - 1));
                var beyond = ValidateToken(DateTime.UtcNow.AddDays((limit ?? 1000) + 2));

                // validation
                Assert.Equal(limit, CoreHub.AccessTokenManager.MaximumLifetime?.TotalDays);
                Assert.Empty(blank.Errors);
                Assert.Empty(within.Errors);
                Assert.Contains(past.Errors, error => error.Field == nameof(AccessToken.Expires));
                Assert.Equal(limit is null, beyond.IsValid);
            }
            finally
            {
                SetServer(server);
            }
        }

        /// <summary>
        /// Verifies that a stored token cannot be changed.
        /// </summary>
        [Fact]
        public void TokenIsNeverChanged()
        {
            // act
            var response = new TokenEndpoint().Update(CreateRequest());

            // validation
            Assert.Equal(403, response.Status);
        }

        /// <summary>
        /// Validates the form of a new token.
        /// </summary>
        /// <param name="expires">The chosen date, or null for none.</param>
        /// <returns>The result.</returns>
        private static IRestApiValidationResult ValidateToken(DateTime? expires)
        {
            var payload = new RestApiCrudFormData { ["name"] = "Example", ["expires"] = expires?.ToString("yyyy-MM-dd") ?? "" };
            var validate = typeof(TokenEndpoint).GetMethod("Validate", Instance, [typeof(AccessToken), typeof(RestApiCrudFormData), typeof(IRequest)]);

            return (IRestApiValidationResult)validate.Invoke(new TokenEndpoint(), [null, payload, CreateRequest()]);
        }

        /// <summary>
        /// Creates the context of a server with the given settings.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <returns>The context.</returns>
        private static HttpServerContext CreateServer(Dictionary<string, string> settings)
        {
            var directory = Path.Combine(AppContext.BaseDirectory, nameof(UnitTestProfileSettings));

            return new HttpServerContext(new RouteEndpoint("server"), [], directory, directory, directory, directory,
                new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), CultureInfo.GetCultureInfo("en"),
                new Log { LogMode = LogMode.Off }, null);
        }

        /// <summary>
        /// Exchanges the server the core reads its settings from.
        /// </summary>
        /// <param name="server">The context of the server, or null for none.</param>
        private static void SetServer(IHttpServerContext server)
        {
            typeof(CoreHub).GetProperty(nameof(CoreHub.HttpServerContext)).SetValue(null, server);
        }

        /// <summary>
        /// Creates an isolated profile for a single test.
        /// </summary>
        /// <returns>The stored account.</returns>
        private static Identity Seed()
        {
            var database = nameof(UnitTestProfileSettings) + Guid.NewGuid();
            CoreHubFixture.Initialize(database);
            using var db = CoreHubFixture.CreateDbContext(database);
            var owner = new Identity
            {
                Id = Guid.NewGuid(),
                Name = "Owner",
                Email = "owner@kleenestar.test",
                PasswordHash = "$seed$v1$test",
                State = IdentityState.Active
            };
            db.Identities.Add(owner);
            db.SaveChanges();

            return owner;
        }

        /// <summary>
        /// Creates a request with an English browser preference.
        /// </summary>
        /// <returns>The profile request.</returns>
        private static IRequest CreateRequest()
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "PATCH",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/kleenestar/api/1/profile",
                QueryString = string.Empty,
                Headers = new HeaderDictionary { ["Host"] = "localhost", ["Accept-Language"] = "en" }
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature
            {
                LocalIpAddress = System.Net.IPAddress.Loopback,
                RemoteIpAddress = System.Net.IPAddress.Loopback
            });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature
            {
                TraceIdentifier = nameof(UnitTestProfileSettings)
            });

            return new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;
        }
    }
}
