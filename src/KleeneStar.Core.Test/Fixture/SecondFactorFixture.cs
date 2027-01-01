using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebElevation;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebIdentity;
using WebExpress.WebCore.WebMessage;
using Identity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.Test
{
    /// <summary>
    /// What the tests of the second factor share: a clock that can be moved, an authenticator
    /// app, accounts, and stand-ins for the framework that count the credentials it is asked to
    /// issue and the confirmations it is asked to demand.
    /// </summary>
    internal sealed class SecondFactorFixture : IDisposable
    {
        /// <summary>
        /// The password of every account.
        /// </summary>
        public const string Password = "correct horse battery";

        private readonly IComponentHub _previousCoreHub = CoreHub.ComponentHub;
        private readonly object _previousFrameworkHub = _frameworkHub.GetValue(null);
        private readonly SecondFactorSettings _previousSettings = CoreHub.SecondFactorSettings;
        private readonly DatabaseSettings _previousDatabase = ModelHub.DatabaseSettings;
        private readonly DirectoryInfo _directory;

        private static readonly FieldInfo _frameworkHub = typeof(WebEx).GetField("_componentHub", BindingFlags.NonPublic | BindingFlags.Static);

        /// <summary>
        /// Gets the clock the codes are checked against.
        /// </summary>
        public MovableClock Clock { get; } = new();

        /// <summary>
        /// Gets the accounts the framework issued credentials for.
        /// </summary>
        public List<Guid> Issued { get; } = [];

        /// <summary>
        /// Gets the confirmations that were demanded and not given.
        /// </summary>
        public List<(Type Action, string Subject)> Demanded { get; } = [];

        /// <summary>
        /// Gets or sets whether a demanded confirmation counts as given.
        /// </summary>
        public bool Confirmed { get; set; }

        /// <summary>
        /// Gets or sets the account the requests are signed in with.
        /// </summary>
        public Identity Caller { get; set; }

        /// <summary>
        /// Creates the fixture.
        /// </summary>
        /// <param name="name">A name no other test uses.</param>
        /// <param name="sqlite">Whether a real database file is used, where concurrent writes and
        /// cascades behave as in production.</param>
        public SecondFactorFixture(string name, bool sqlite = false)
        {
            CoreHubFixture.Initialize("second-factor-" + name + sqlite);

            if (sqlite)
            {
                _directory = Directory.CreateTempSubdirectory("kleenestar-second-factor-");
                ModelHub.DatabaseSettings = new DatabaseSettings
                {
                    Assembly = "KleeneStar.Model.Sqlite",
                    ConnectionString = $"Data Source={Path.Combine(_directory.FullName, "test.db")};Pooling=False"
                };

                using var db = ModelHub.CreateDbContext();
                db.Database.Migrate();
            }

            UseKey(RandomNumberGenerator.GetBytes(32));
            typeof(SecondFactorManager).GetProperty("Clock", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(CoreHub.SecondFactorManager, Clock);

            var identities = Stub<WebExpress.WebCore.WebIdentity.IIdentityManager>((method, args) =>
            {
                switch (method.Name)
                {
                    case nameof(WebExpress.WebCore.WebIdentity.IIdentityManager.Login):
                        Issued.Add(((IIdentity)args[0]).Id);
                        return new IdentityTokenPair();
                    case nameof(WebExpress.WebCore.WebIdentity.IIdentityManager.GetCurrentIdentity):
                        return Caller;
                    default:
                        return null;
                }
            });
            var elevation = Stub<IElevationManager>((method, args) =>
            {
                if (method.Name == nameof(IElevationManager.Demand) && !Confirmed)
                {
                    Demanded.Add((method.GetGenericArguments()[0], (string)args[1]));
                    throw new ConfirmationMissingException();
                }

                return null;
            });
            // answers the key, as the core does without a host
            var texts = Stub<WebExpress.WebCore.Internationalization.IInternationalizationManager>((method, args) =>
                method.ReturnType == typeof(string) ? args[Array.FindIndex(method.GetParameters(), x => x.Name == "key")] : null);
            // knows no address, so a notification carries none
            var sitemap = Stub<WebExpress.WebCore.WebSitemap.ISitemapManager>((_, _) => null);
            var hub = Stub<IComponentHub>((method, _) => method.Name switch
            {
                "get_" + nameof(IComponentHub.SitemapManager) => sitemap,
                "get_" + nameof(IComponentHub.InternationalizationManager) => texts,
                "get_" + nameof(IComponentHub.IdentityManager) => identities,
                "get_" + nameof(IComponentHub.ElevationManager) => elevation,
                _ => null
            });

            _frameworkHub.SetValue(null, hub);
            SetHub(hub);

            // the session manager reads the caller through the hub it was created with
            typeof(CoreHub).GetField("_sessionManager", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, Activator.CreateInstance
            (
                typeof(SessionManager), BindingFlags.NonPublic | BindingFlags.Instance, null, [hub, null], null
            ));
        }

        /// <summary>
        /// Exchanges the key of the installation.
        /// </summary>
        /// <param name="key">The key, or null for none.</param>
        public static void UseKey(byte[] key)
        {
            SetSettings(new SecondFactorSettings { SecretKey = key is null ? null : Convert.ToBase64String(key) });
        }

        /// <summary>
        /// Adds an active account.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <param name="source">The authentication source, or null for an internal account.</param>
        /// <returns>The stored account.</returns>
        public static Identity Add(string userName, string source = null)
        {
            var identity = new Identity
            {
                Name = userName,
                UserName = userName,
                Email = $"{userName}@kleenestar.test",
                State = IdentityState.Active,
                AuthenticationSource = source
            };

            CoreHub.IdentityManager.Add(identity);
            ModelHub.SetPasswordHash(identity.Id, IdentityPassword.Hash(identity, Password), DateTime.UtcNow);

            return CoreHub.IdentityManager.GetIdentity(identity.Id);
        }

        /// <summary>
        /// Sets a second factor up and moves the clock past the code that confirmed it.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns>The authenticator app and the recovery codes.</returns>
        public (App App, IReadOnlyList<string> RecoveryCodes) Protect(Identity account)
        {
            var setup = CoreHub.SecondFactorManager.Begin(account.Id);
            var app = new App(setup.Secret, Clock);
            var result = CoreHub.SecondFactorManager.Confirm(account.Id, setup.Id, app.Code());

            Assert.True(result.Succeeded);
            Clock.Advance(TimeSpan.FromMinutes(5));

            return (app, result.RecoveryCodes);
        }

        /// <summary>
        /// Signs in at the endpoint.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <param name="code">The code, or null for none.</param>
        /// <param name="password">The password.</param>
        /// <param name="setup">The setup the code belongs to, or null for none.</param>
        /// <returns>The status and the answer.</returns>
        public static (int Status, JsonElement Body) SignIn(Identity account, string code = null, string password = Password, string setup = null)
        {
            return Read(new global::KleeneStar.Core.WWW.Api._1_.Session().Authenticate(Post(new
            {
                username = account.UserName,
                password,
                rememberMe = true,
                code,
                setup
            })));
        }

        /// <summary>
        /// Reads an answer.
        /// </summary>
        /// <param name="response">The response.</param>
        /// <returns>The status and the answer.</returns>
        public static (int Status, JsonElement Body) Read(IResponse response)
        {
            var content = response.Content switch
            {
                byte[] bytes => Encoding.UTF8.GetString(bytes),
                string text => text,
                _ => null
            };

            return (response.Status, string.IsNullOrWhiteSpace(content) || !content.TrimStart().StartsWith('{')
                ? default
                : JsonSerializer.Deserialize<JsonElement>(content));
        }

        /// <summary>
        /// Builds a request that carries a JSON body.
        /// </summary>
        /// <param name="body">The body.</param>
        /// <param name="method">The method.</param>
        /// <param name="bearer">The personal access token it is sent with, or null for a sign-in.</param>
        /// <param name="grant">The grant of the session it is sent from, or null for none.</param>
        /// <returns>The request.</returns>
        public static IRequest Post(object body, string method = "POST", string bearer = null, string grant = null)
        {
            var headers = new HeaderDictionary { ["Host"] = "localhost", ["Content-Type"] = "application/json" };

            if (bearer is not null)
            {
                headers["Authorization"] = "Bearer " + bearer;
            }

            if (grant is not null)
            {
                headers["Cookie"] = "__Host-wx-access=" + Unsigned(new { grant, exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() });
            }

            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = method,
                Protocol = "HTTP/1.1",
                Scheme = "https",
                RawTarget = "/api/1/session",
                QueryString = string.Empty,
                Headers = headers
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature
            {
                LocalIpAddress = System.Net.IPAddress.Loopback,
                RemoteIpAddress = System.Net.IPAddress.Loopback
            });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature { TraceIdentifier = Guid.NewGuid().ToString("N") });

            var request = new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;
            typeof(Request).GetProperty(nameof(Request.Content)).SetValue(request, JsonSerializer.SerializeToUtf8Bytes(body));

            // the scope of an endpoint already refuses the token where these tests look, so the
            // request names one the token covers: what refuses it then is the endpoint itself
            if (bearer is not null)
            {
                Attribute[] attributes = [new WriteScopeAttribute(AccessTokenScope.WriteTickets)];
                var endpoint = Stub<IEndpointContext>((x, _) => x.Name == "get_" + nameof(IEndpointContext.Attributes) ? attributes : null);

                typeof(RequestBase).GetProperty(nameof(RequestBase.EndpointContext)).SetValue(request, endpoint);
            }

            return request;
        }

        /// <summary>
        /// Adds a personal access token that may write.
        /// </summary>
        /// <param name="account">The owner.</param>
        /// <returns>The token as a client sends it. Nothing here checks its signature.</returns>
        public static string AddToken(Identity account)
        {
            var id = Guid.NewGuid().ToString("N");

            ModelHub.Add(new AccessToken
            {
                OwnerId = account.Id,
                Name = "Existing",
                Prefix = "…" + id[^4..],
                TokenId = id,
                TokenHash = id,
                Scopes = AccessTokenScope.WriteTickets,
                Created = DateTime.UtcNow,
                Expires = DateTime.UtcNow.AddDays(1)
            });

            return Unsigned(new { jti = id, sub = account.Id, token_use = "pat", exp = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds() });
        }

        /// <summary>
        /// Writes a token without a signature.
        /// </summary>
        /// <param name="claims">The claims.</param>
        /// <returns>The token.</returns>
        private static string Unsigned(object claims)
        {
            static string Encode(object value) => Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(JsonSerializer.Serialize(value));

            return $"{Encode(new { alg = "none", typ = "JWT" })}.{Encode(claims)}.";
        }

        /// <summary>
        /// Returns the actions the audit log recorded about an account.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns>The actions, oldest first.</returns>
        public static AuditAction[] Audited(Identity account)
        {
            using var db = ModelHub.CreateDbContext();

            return [.. db.AuditEvents.Where(x => x.TargetId == account.Id).OrderBy(x => x.Sequence).Select(x => x.Action)];
        }

        /// <summary>
        /// Restores what the fixture replaced.
        /// </summary>
        public void Dispose()
        {
            _frameworkHub.SetValue(null, _previousFrameworkHub);
            SetHub(_previousCoreHub);
            SetSettings(_previousSettings);
            ModelHub.DatabaseSettings = _previousDatabase;
            _directory?.Delete(true);
        }

        /// <summary>
        /// Creates a stand-in for an interface whose members the handler answers.
        /// </summary>
        /// <typeparam name="T">The interface.</typeparam>
        /// <param name="handler">Answers a call; null stands for the default of the return type.</param>
        /// <returns>The stand-in.</returns>
        private static T Stub<T>(Func<MethodInfo, object[], object> handler) where T : class
        {
            var proxy = DispatchProxy.Create<T, StubProxy>();
            ((StubProxy)(object)proxy).Handler = handler;

            return proxy;
        }

        /// <summary>
        /// Exchanges the hub of the core.
        /// </summary>
        /// <param name="hub">The hub.</param>
        private static void SetHub(IComponentHub hub)
        {
            typeof(CoreHub).GetProperty(nameof(CoreHub.ComponentHub)).SetValue(null, hub);
        }

        /// <summary>
        /// Exchanges the settings of the second factor.
        /// </summary>
        /// <param name="settings">The settings.</param>
        private static void SetSettings(SecondFactorSettings settings)
        {
            typeof(CoreHub).GetProperty(nameof(CoreHub.SecondFactorSettings)).SetValue(null, settings);
        }

        /// <summary>
        /// Stands for the framework's challenge.
        /// </summary>
        public sealed class ConfirmationMissingException : Exception
        {
        }

        /// <summary>
        /// Forwards the calls of a stand-in to its handler.
        /// </summary>
        public class StubProxy : DispatchProxy
        {
            /// <summary>
            /// Gets or sets the handler that answers the calls.
            /// </summary>
            public Func<MethodInfo, object[], object> Handler { get; set; }

            /// <summary>
            /// Answers a call through the handler.
            /// </summary>
            /// <param name="targetMethod">The member called.</param>
            /// <param name="args">The arguments.</param>
            /// <returns>The answer, or the default of the return type.</returns>
            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                var type = targetMethod.ReturnType;

                return Handler?.Invoke(targetMethod, args)
                    ?? (type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null);
            }
        }

        /// <summary>
        /// A clock that stands still until it is moved.
        /// </summary>
        internal sealed class MovableClock : TimeProvider
        {
            private DateTimeOffset _now = DateTimeOffset.UtcNow;

            /// <summary>
            /// Returns the time.
            /// </summary>
            /// <returns>The time.</returns>
            public override DateTimeOffset GetUtcNow() => _now;

            /// <summary>
            /// Moves the clock.
            /// </summary>
            /// <param name="span">How far.</param>
            public void Advance(TimeSpan span) => _now += span;
        }

        /// <summary>
        /// An authenticator app that was given a secret as text, as a person would type it in.
        /// </summary>
        internal sealed class App(string secret, TimeProvider clock)
        {
            /// <summary>
            /// Gets the secret the app holds.
            /// </summary>
            public byte[] Secret { get; } = FromBase32(secret);

            /// <summary>
            /// Returns the code the app shows.
            /// </summary>
            /// <param name="offset">How many codes later (or, negative, earlier).</param>
            /// <returns>The code.</returns>
            public string Code(int offset = 0) => TimeBasedCode.Compute(Secret, TimeBasedCode.StepOf(clock.GetUtcNow()) + offset);

            /// <summary>
            /// Returns a code the app shows at no time near now.
            /// </summary>
            /// <returns>The wrong code.</returns>
            public string WrongCode()
            {
                var near = Enumerable.Range(-3, 7).Select(Code).ToHashSet();

                return Enumerable.Range(0, 10).Select(x => x.ToString("D6")).First(x => !near.Contains(x));
            }

            /// <summary>
            /// Reads Base32.
            /// </summary>
            /// <param name="text">The text.</param>
            /// <returns>The bytes.</returns>
            private static byte[] FromBase32(string text)
            {
                var bits = string.Concat(text.Select(x => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(x), 2).PadLeft(5, '0')));

                return [.. Enumerable.Range(0, bits.Length / 8).Select(x => Convert.ToByte(bits.Substring(x * 8, 8), 2))];
            }
        }
    }
}
