using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebDashboard;
using KleeneStar.Core.WebExpression;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebInsight;
using KleeneStar.Core.WebReport;
using KleeneStar.Core.WebWorkflow;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests that the core's kinds, renderers, authentication sources and insight tab types are
    /// findable: the managers collect them through WebExpress's plugin type catalog, which finds
    /// only public sealed types with a public parameterless constructor - an item that is not one
    /// is silently missing in a running host.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestCoreExtensionItems
    {
        /// <summary>
        /// Every item the core ships follows the convention.
        /// </summary>
        [Fact]
        public void EveryShippedItemIsFindable()
        {
            var contracts = new[] { typeof(IObjectKind), typeof(IObjectRenderer), typeof(IAuthenticationSource), typeof(IInsightViewType), typeof(IObjectExportFormat), typeof(IHierarchyRule), typeof(IDashboardWidget), typeof(IApproverSource), typeof(IFlowFunction), typeof(IWorkflowGuard), typeof(IWorkflowValidator), typeof(IWorkflowPostFunction), typeof(global::KleeneStar.Core.WebSeed.IDatabaseSeed), typeof(global::WebExpress.WebCore.WebElevation.IElevationVerifier) };
            var items = typeof(CoreHub).Assembly.GetTypes()
                .Where(x => x.IsClass && !x.IsAbstract && contracts.Any(c => c.IsAssignableFrom(x)))
                // a source per configuration entry is registered, not found
                .Where(x => x != typeof(OpenIdConnectAuthenticationSource))
                .ToList();

            Assert.Equal(58, items.Count);
            Assert.All(items, x =>
            {
                Assert.True(x.IsPublic && x.IsSealed, $"{x.FullName} must be public sealed, or no manager finds it.");
                Assert.NotNull(x.GetConstructor(Type.EmptyTypes));
            });
        }

        /// <summary>
        /// The managers know the core's own items without a host.
        /// </summary>
        [Fact]
        public void Managers_KnowTheCoreItems()
        {
            var kinds = CoreHub.ObjectKindManager.Kinds.Select(x => x.Key.ToLowerInvariant()).ToList();
            var renderers = CoreHub.ObjectRendererManager.Renderers.Select(x => x.Key.ToLowerInvariant()).ToList();

            Assert.Subset(kinds.ToHashSet(), new HashSet<string> { "document", "blog", "issue", "asset" });
            Assert.Subset(renderers.ToHashSet(), new HashSet<string> { "prose", "form", "spreadsheet" });
            Assert.IsType<LocalAuthenticationSource>(CoreHub.AuthenticationSourceManager.GetSource(null));
            Assert.Equal(7, CoreHub.InsightViewTypeManager.Types.Count(x => x.GetType().Assembly == typeof(CoreHub).Assembly));
            Assert.NotNull(CoreHub.InsightViewTypeManager.Get(global::KleeneStar.Core.WebManager.InsightViewTypeManager.Default));
            Assert.Subset(CoreHub.ObjectExportManager.Formats.Select(x => x.Key).ToHashSet(), new HashSet<string> { "pdf", "json", "csv" });
            Assert.Equal(["supervisor", "responsible"], CoreHub.ApproverSourceManager.Sources.Select(x => x.Key));
            Assert.Equal(["classstructure", "inheritance", "objecthierarchy", "objectlink"], CoreHub.HierarchyRuleManager.Rules.Select(x => x.Key));
            Assert.Equal(["kleenestar_objects", "kleenestar_count", "kleenestar_breakdown", "kleenestar_progress", "kleenestar_assigned", "kleenestar_reported", "kleenestar_watched", "kleenestar_approvals", "kleenestar_news", "kleenestar_object", "kleenestar_children", "kleenestar_related", "widget_kleenestar_note"], CoreHub.DashboardWidgetManager.Widgets.Select(x => x.Key));
        }
    }
}
