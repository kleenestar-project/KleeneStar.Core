using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebIdentity;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using System.Reflection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebIdentity;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Tests that a personal access token writes only through the endpoints of the area its scope
    /// names, asked of every writing endpoint of the core.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestAccessTokenWriteScope
    {
        /// <summary>
        /// The endpoints each scope opens for writing, below <c>WWW.Api._1_</c>. Every other
        /// endpoint refuses the writes of a token; an endpoint is added here on purpose only.
        /// </summary>
        private static readonly Dictionary<string, string[]> _open = new()
        {
            [AccessTokenScope.WriteTickets] =
            [
                "Approvals.Cancel", "Approvals.Decide", "Approvals.Index",
                "Assets._workspacekey_.Kanban",
                "Assignee._objectkey_.Index",
                "Attachments._objectkey_.Index",
                "Comments._objectkey_.Index",
                "Drafts._objectkey_.Index",
                "Editor.Media",
                "Exports._objectkey_.Index",
                "Hierarchy._objectkey_.Index",
                "History._objectkey_.Index",
                "Insights._insightid_.Calendar", "Insights._insightid_.Gantt", "Insights._insightid_.Kanban",
                "Insights._insightid_.ScrumBacklog", "Insights._insightid_.ScrumBoard",
                "Objects._workspacekey_.Gantt", "Objects._workspacekey_.Kanban", "Objects._workspacekey_.Scheduler",
                "Objects._workspacekey_.ScrumBacklog", "Objects._workspacekey_.ScrumSprintKanban",
                "Objects.Form", "Objects.Index", "Objects.Like", "Objects.Move", "Objects.Transition",
                "Operations._workspacekey_.Index",
                "Organize._workspacekey_.Index",
                "Prose.Index",
                "Relations._objectkey_.Index",
                "Shares.Index",
                "Tags._objectkey_.Index",
                "Transfers.Form", "Transfers.Index",
                "UserField._objectkey_.Index",
                "Watchers._objectkey_.Index"
            ],
            [AccessTokenScope.WriteWorkflows] = ["Statuses.Index", "Workflows.Index", "Workflows.WorkflowEditor", "Workflows.WorkflowEditorDraft"],
            [AccessTokenScope.WriteForms] = ["Forms.FormEditor", "Forms.FormEditorDraft", "Forms.Index"],
            [AccessTokenScope.AdminTenant] = ["Tenants.Index"]
        };

        /// <summary>
        /// Gets the scopes that open something for writing.
        /// </summary>
        public static TheoryData<string> WritingScopes => [.. _open.Keys];

        /// <summary>
        /// A token with the scope of one area writes through the endpoints of that area and
        /// through no other endpoint of the core, whatever the method.
        /// </summary>
        /// <param name="scope">The only writing scope of the token.</param>
        [Theory]
        [MemberData(nameof(WritingScopes))]
        public void ATokenWritesInTheAreaOfItsScopeOnly(string scope)
        {
            CoreHubFixture.Initialize(nameof(ATokenWritesInTheAreaOfItsScopeOnly) + scope);

            var credential = Token($"read:tickets read:workflows read:forms read:structure {scope}");

            Assert.Equal(_open[scope].Order(StringComparer.Ordinal), Writable(credential));
        }

        /// <summary>
        /// The areas do not overlap: no endpoint is opened by two scopes.
        /// </summary>
        [Fact]
        public void NoEndpointBelongsToTwoAreas()
        {
            var endpoints = _open.Values.SelectMany(x => x).ToList();

            Assert.Equal(endpoints.Count, endpoints.Distinct().Count());
        }

        /// <summary>
        /// A token with every scope there is opens the areas and nothing else; above all it
        /// cannot change what it may do itself, a password, an account or a grant.
        /// </summary>
        [Fact]
        public void AnEndpointWithoutAScopeRefusesEveryToken()
        {
            CoreHubFixture.Initialize(nameof(AnEndpointWithoutAScopeRefusesEveryToken));

            var writable = Writable(Token(string.Join(' ', AccessTokenScope.All.Select(x => x.Name))));

            Assert.Equal(_open.Values.SelectMany(x => x).Order(StringComparer.Ordinal), writable);

            string[] closed =
            [
                "Profile.Tokens.Index", "Profile.Index", "Profile.Password", "Profile.SecondFactor", "Password.Reset",
                "Identities.Index", "Identities.PasswordResets", "Identities.SecondFactors", "Groups.Index", "SignInPolicy.Index",
                "Workspaces.Index", "Workspaces._workspacekey_.Permission", "Class._classid_.Permission", "Classes.Index", "Fields.Index"
            ];
            var known = Endpoints().Select(Name).ToHashSet();

            Assert.All(closed, x => Assert.Contains(x, known));
            Assert.All(closed, x => Assert.DoesNotContain(x, writable));
        }

        /// <summary>
        /// A scope counts by its whole name: neither a reading token nor one with a scope that
        /// merely begins like a writing one changes anything.
        /// </summary>
        /// <param name="scopes">The scopes of the token.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("read:tickets read:workflows read:forms read:structure")]
        [InlineData("write: write:* write:structure write:ticketsx")]
        public void WithoutTheVeryScopeNothingIsWritten(string scopes)
        {
            CoreHubFixture.Initialize(nameof(WithoutTheVeryScopeNothingIsWritten) + scopes?.Length);

            Assert.Empty(Writable(Token(scopes)));
        }

        /// <summary>
        /// Reading asks for no writing scope, wherever it happens.
        /// </summary>
        [Fact]
        public void ReadingNeedsNoWritingScope()
        {
            CoreHubFixture.Initialize(nameof(ReadingNeedsNoWritingScope));

            var credential = Token("read:tickets");

            Assert.All(Endpoints(), x => Assert.True(CoreHub.AccessTokenManager.Accepts(credential, Request(RequestMethod.GET, Context(x))), x.FullName));
        }

        /// <summary>
        /// A write whose endpoint is not known is refused; an endpoint that judges the scopes
        /// itself is asked.
        /// </summary>
        [Fact]
        public void AnUnknownEndpointRefusesAndAJudgingOneIsAsked()
        {
            CoreHubFixture.Initialize(nameof(AnUnknownEndpointRefusesAndAJudgingOneIsAsked));

            var all = Token(string.Join(' ', AccessTokenScope.All.Select(x => x.Name)));

            Assert.False(CoreHub.AccessTokenManager.Accepts(all, Request(RequestMethod.POST, null)));
            Assert.False(CoreHub.AccessTokenManager.Accepts(all, Request(RequestMethod.POST, Stub<IEndpointContext>(_ => null))));
            Assert.True(CoreHub.AccessTokenManager.Accepts(all, Request(RequestMethod.POST, Context(typeof(JudgingEndpoint)))));
        }

        /// <summary>
        /// Returns the endpoints a token may write through. One that accepts some of its writing
        /// methods only is marked, because no expectation names it that way.
        /// </summary>
        /// <param name="credential">The token.</param>
        /// <returns>The names in order.</returns>
        private static IEnumerable<string> Writable(SessionCredential credential)
        {
            return [.. Endpoints()
                .Select(x => (Name: Name(x), Answers: Methods(x).Select(m => CoreHub.AccessTokenManager.Accepts(credential, Request(m, Context(x)))).Distinct().ToList()))
                .Where(x => x.Answers.Contains(true))
                .Select(x => x.Answers.Count == 1 ? x.Name : x.Name + " (partly)")
                .Order(StringComparer.Ordinal)];
        }

        /// <summary>
        /// Returns the endpoints of the core that offer a writing method, found the way the
        /// framework finds them.
        /// </summary>
        /// <returns>The types.</returns>
        private static List<Type> Endpoints()
        {
            var endpoints = typeof(CoreHub).Assembly.GetTypes()
                .Where(x => x.IsClass && x.IsSealed && x.IsPublic && typeof(IRestApi).IsAssignableFrom(x))
                .Where(x => Methods(x).Any())
                .ToList();

            Assert.True(endpoints.Count > 150, $"only {endpoints.Count} writing endpoints were found");

            return endpoints;
        }

        /// <summary>
        /// Returns the writing methods an endpoint offers, inherited ones included.
        /// </summary>
        /// <param name="type">The endpoint.</param>
        /// <returns>The methods.</returns>
        private static IEnumerable<RequestMethod> Methods(Type type)
        {
            return type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(x => x.GetCustomAttributes<MethodAttribute>(false))
                .Select(x => x.RequestMethod)
                .Where(x => x is not (RequestMethod.GET or RequestMethod.HEAD))
                .Distinct();
        }

        /// <summary>
        /// Returns the name of an endpoint below <c>WWW.Api._1_</c>.
        /// </summary>
        /// <param name="type">The endpoint.</param>
        /// <returns>The name.</returns>
        private static string Name(Type type)
        {
            return type.FullName.Replace("KleeneStar.Core.WWW.Api._1_.", string.Empty);
        }

        /// <summary>
        /// Creates an account with a token.
        /// </summary>
        /// <param name="scopes">The scopes of the token.</param>
        /// <returns>The verified token, as the framework hands it over.</returns>
        private static SessionCredential Token(string scopes)
        {
            var account = new Model.Entities.Identity { Name = "Ci", UserName = "ci", Email = "ci@example.com", State = IdentityState.Active };

            CoreHub.IdentityManager.Add(account);
            ModelHub.Add(new AccessToken { OwnerId = account.Id, Name = "ci", Prefix = "eyJ", TokenId = "jti-" + account.Id, Scopes = scopes, Expires = DateTime.UtcNow.AddDays(30) });

            return SessionCredential.From(new IdentityValidationContext
            {
                Identity = CoreHub.IdentityManager.GetIdentity(account.Id),
                TokenUse = "pat",
                TokenId = "jti-" + account.Id,
                IssuedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(30)
            });
        }

        /// <summary>
        /// Creates the context of an endpoint with the attributes the framework reads from it.
        /// </summary>
        /// <param name="type">The endpoint.</param>
        /// <returns>The context.</returns>
        private static IEndpointContext Context(Type type)
        {
            var attributes = EndpointManager.GetAttributeInstances(type.CustomAttributes
                .Where(x => !typeof(IEndpointAttribute).IsAssignableFrom(x.AttributeType))).ToList();

            return Stub<IEndpointContext>(x => x == "get_" + nameof(IEndpointContext.Attributes) ? attributes : null);
        }

        /// <summary>
        /// Creates a request to an endpoint.
        /// </summary>
        /// <param name="method">The method.</param>
        /// <param name="context">The endpoint, or <see langword="null"/>.</param>
        /// <returns>The request.</returns>
        private static IRequest Request(RequestMethod method, IEndpointContext context)
        {
            var features = new FeatureCollection();
            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = method.ToString(),
                Protocol = "HTTP/1.1",
                Scheme = "https",
                RawTarget = "/",
                QueryString = string.Empty,
                Headers = new HeaderDictionary { ["Host"] = "localhost" }
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature
            {
                LocalIpAddress = System.Net.IPAddress.Loopback,
                RemoteIpAddress = System.Net.IPAddress.Loopback
            });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature
            {
                TraceIdentifier = nameof(UnitTestAccessTokenWriteScope)
            });

            var request = new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;

            // the server sets the endpoint once the sitemap answered; nobody else can
            typeof(RequestBase).GetProperty(nameof(RequestBase.EndpointContext)).SetValue(request, context);

            Assert.Equal(method, request.Method);

            return request;
        }

        /// <summary>
        /// Creates a stand-in for an interface.
        /// </summary>
        /// <typeparam name="T">The interface.</typeparam>
        /// <param name="answer">Answers a call by the name of its member; <see langword="null"/>
        /// stands for the default of the return type.</param>
        /// <returns>The stand-in.</returns>
        private static T Stub<T>(Func<string, object> answer) where T : class
        {
            var proxy = DispatchProxy.Create<T, StubProxy>();
            ((StubProxy)(object)proxy).Answer = answer;

            return proxy;
        }

        /// <summary>
        /// Forwards the calls of a stand-in to its answer.
        /// </summary>
        public class StubProxy : DispatchProxy
        {
            /// <summary>
            /// Gets or sets what answers a call.
            /// </summary>
            public Func<string, object> Answer { get; set; }

            /// <summary>
            /// Answers a call.
            /// </summary>
            /// <param name="targetMethod">The member called.</param>
            /// <param name="args">The arguments.</param>
            /// <returns>The answer, or the default of the return type.</returns>
            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                var type = targetMethod.ReturnType;

                return Answer?.Invoke(targetMethod.Name)
                    ?? (type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null);
            }
        }

        /// <summary>
        /// Stands for an endpoint that judges the scopes itself.
        /// </summary>
        [TokenScoped]
        private sealed class JudgingEndpoint
        {
        }
    }
}
