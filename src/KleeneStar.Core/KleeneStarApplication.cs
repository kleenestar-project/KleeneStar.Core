using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebTheme;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebApplication;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core
{
    /// <summary>
    /// Represents a the KleeneStar application with a specific name, description,
    /// icon, and context path.
    /// </summary>
    [Name("kleenestar.core:app.name")]
    [Description("kleenestar.core:app.description")]
    [Icon("/assets/img/kleenestar.svg")]
    [Theme<LightTheme>]
    [ContextPath("/kleenestar")]
    public sealed class KleeneStarApplication : IApplication
    {
        /// <summary>
        /// The worker running the core's background work, started with the application. The
        /// automation queue is the automation plugin's and has a worker of its own.
        /// </summary>
        private WebMaintenance.BackgroundWorker _backgroundWorker;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="applicationContext">The application context.</param>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        public KleeneStarApplication(IApplicationContext applicationContext, IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            CoreHub.HttpServerContext = httpServerContext;
            ModelHub.HttpServerContext = httpServerContext;
            CoreHub.ComponentHub = componentHub;
            ModelHub.ComponentHub = componentHub;
            CoreHub.ApplicationContext = applicationContext;
            ModelHub.ApplicationContext = applicationContext;

            // the provider registry moved out of the identity manager with the token-based
            // authentication: a provider is now owned by the plugin that brought it, and is
            // dropped again when that plugin goes
            CoreHub.ComponentHub.IdentityProviderManager.Register(new WebIdentity.IdentityProvider(), applicationContext);

            // the database settings are the plugin's own section of the settings directory
            // (settings/kleenestar.core.settings.json, overridable from webexpress.settings.json
            // or the environment); a section that is missing, or silent about a value, keeps
            // the built-in sqlite defaults
            ModelHub.DatabaseSettings = DatabaseSettings.From(applicationContext.PluginContext?.Settings);

            // the limits of the object hierarchy (Hierarchy:MaxDepth), from the same section
            CoreHub.HierarchySettings = WebManager.HierarchySettings.From(applicationContext.PluginContext?.Settings);

            // the administrator account (Administrator:InitialPassword, RequirePasswordChange,
            // RecoverAccess), from the same section
            CoreHub.AdministratorSettings = AdministratorSettings.From(applicationContext.PluginContext?.Settings);

            // the key the second factors are encrypted with (SecondFactor:SecretKey), from
            // the same section; without one the key that signs the sign-ins
            CoreHub.SecondFactorSettings = WebManager.SecondFactorSettings.From(applicationContext.PluginContext?.Settings, CoreHub.HttpServerContext?.Configuration);

            // whether the accounts sign in at an identity provider only
            // (Authentication:RequireIdentityProvider), from the same section
            CoreHub.AuthenticationSettings = WebManager.AuthenticationSettings.From(applicationContext.PluginContext?.Settings);

            // what the imports of the workspaces may read (Import), from the same section
            CoreHub.ImportOptions = WebDataImport.ImportOptions.From(applicationContext.PluginContext?.Settings);

            // the theme, mode and adjustments each reader picked on the appearance page
            WebTheme.AppearanceRegistration.Register<WWW.Api._1_.Appearance.Theme, WWW.Api._1_.Appearance.Scheme>(applicationContext);

            // a failure here is left to escape: WebExpress logs it, records the application in
            // IApplicationManager.FailedApplications and answers /health and /health/live with
            // 503 until a restart retries the migration and the seed
            using var db = ModelHub.CreateDbContext();

            // migrate and seed under a lock, since replicas sharing the database start at once
            DatabaseStartup.Run(db, componentHub?.ClusterManager, componentHub?.LogManager?.DefaultLog, CoreHub.AdministratorSettings);
        }

        /// <summary>
        /// Called when the application starts working. The call is concurrent.
        /// </summary>
        /// <remarks>
        /// The identity the installation chose is pushed into the application context here, after
        /// the database is migrated and seeded. It cannot happen in the constructor: the
        /// application is not registered with the application manager until the constructor
        /// returns, so there would be no context to rebrand yet.
        /// </remarks>
        public void Run()
        {
            RegisterSignInSources();

            RunPluginSeeds();

            CoreHub.BrandingManager.Apply();

            PublishRelationTypes();

            RegisterWqlPredicates();

            RecordStartup();

            RecoverInterruptedCreations();

            VerifyHierarchy();

            AssignHierarchyPathsToTabs();

            EnsureWorkspaceHomes();

            ConnectBlueprints();

            StartAutomation();

            RecoverAdministratorAccess();
        }

        /// <summary>
        /// Registers the external sources an administrator configured
        /// (<c>Authentication:OpenIdConnect</c> in the settings of the core). A source that cannot
        /// be built is logged and skipped, and its accounts cannot sign in until it is fixed.
        /// </summary>
        /// <remarks>
        /// Runs here and not in the constructor: WebExpress offers a plugin's managers only after
        /// its application was constructed, so a source registered there reaches a registry nobody
        /// asks later on, and its accounts could not sign in. It runs before the seeds, which take
        /// a while on a new database.
        /// </remarks>
        private static void RegisterSignInSources()
        {
            try
            {
                var registered = WebIdentity.OpenIdConnectAuthenticationSource.RegisterConfigured(CoreHub.ApplicationContext?.PluginContext?.Settings, CoreHub.ApplicationContext, CoreHub.ComponentHub);

                // the setting is not taken back for it: passwords an administrator closed do not
                // open again because of a mistake in another entry
                if (CoreHub.AuthenticationSettings.RequireIdentityProvider && registered.Count == 0)
                {
                    CoreHub.ComponentHub?.LogManager?.DefaultLog?.Warning
                    (
                        "Authentication:RequireIdentityProvider is set, but no OpenID Connect source is registered. Only the administrator account can sign in."
                    );
                }
            }
            catch (Exception ex)
            {
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
            }
        }

        /// <summary>
        /// Restores the access to the administrator account and prints a one-time reset link on
        /// the console, while <c>Administrator:RecoverAccess</c> is set
        /// (<see cref="WebIdentity.AdministratorRecovery"/>).
        /// </summary>
        /// <remarks>
        /// Runs last: the audit log is connected by then, so the issued link is recorded, and the
        /// sitemap the link is built on has had the longest time to come up. A failure is logged
        /// and the start continues.
        /// </remarks>
        private static void RecoverAdministratorAccess()
        {
            try
            {
                WebIdentity.AdministratorRecovery.Run(CoreHub.AdministratorSettings, CoreHub.ComponentHub?.LogManager?.DefaultLog);
            }
            catch (Exception ex)
            {
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
            }
        }

        /// <summary>
        /// Runs the database seeds the plugins contribute (<see cref="WebSeed.IDatabaseSeed"/>,
        /// <see cref="DatabaseStartup.RunSeeds"/>).
        /// </summary>
        /// <remarks>
        /// Runs here and not in the constructor: the constructor is called while the core plugin is
        /// registered, before the other plugins are; <see cref="Run"/> is called once all plugins
        /// are registered. It runs first, so the hierarchy verifier, the path index rebuild and the
        /// home page check see the seeded objects. A failure is logged and the start continues.
        /// </remarks>
        private static void RunPluginSeeds()
        {
            try
            {
                using var db = ModelHub.CreateDbContext();

                DatabaseStartup.RunSeeds
                (
                    db,
                    CoreHub.DatabaseSeedManager.Seeds,
                    CoreHub.ComponentHub?.ClusterManager,
                    CoreHub.ComponentHub?.LogManager?.DefaultLog
                );
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Assigns the hierarchy paths stored for a workspace or an insight alone to the first
        /// tab of it that offers paths (<see cref="WebManager.IHierarchyPathManager.AssignToTabs"/>).
        /// </summary>
        /// <remarks>
        /// A path belongs to the tab it was defined in; one written before the tabs had paths of
        /// their own would otherwise be offered in no tab. A failure is logged and the start
        /// continues.
        /// </remarks>
        private static void AssignHierarchyPathsToTabs()
        {
            try
            {
                CoreHub.HierarchyPathManager.AssignToTabs();
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Subscribes the automation platform to the events its triggers are raised from and
        /// starts the worker that runs its queue.
        /// </summary>
        /// <remarks>
        /// The queue is in the database, so the jobs an earlier run left - pending, or held by a
        /// worker that died with it - are picked up as soon as the worker starts.
        /// </remarks>
        private void StartAutomation()
        {
            try
            {
                CoreHub.ApprovalManager.Connect();

                _backgroundWorker = new WebMaintenance.BackgroundWorker();
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Subscribes the blueprints to the structure managers and brings every follower in step.
        /// </summary>
        /// <remarks>
        /// A synchronization converges, so running it at start heals whatever a crash or a
        /// failed earlier run left behind. A failure must not keep the application from
        /// starting; it is logged and the next change of the blueprint tries again.
        /// </remarks>
        private static void ConnectBlueprints()
        {
            try
            {
                CoreHub.BlueprintManager.Connect();

                foreach (var blueprint in CoreHub.ClassManager.GetClasses(new WebExpress.WebIndex.Queries.Query<Class>()).Where(x => x.IsBlueprint))
                {
                    CoreHub.BlueprintManager.SynchronizeFollowers(blueprint.Id);
                }
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Takes back the object creations a crash interrupted and forgets the completed ones a
        /// retry can no longer refer to.
        /// </summary>
        /// <remarks>
        /// A work structure is written step by step, so a host that died half-way through one
        /// left a fragment and a running record naming it. Nothing that ran it survives a
        /// restart, so the record is abandoned and its objects are removed before anybody can
        /// submit again (<see cref="ObjectCreationRun.RecoverAbandoned"/>). A failure here must
        /// not keep the application from starting; it is logged.
        /// </remarks>
        private void RecoverInterruptedCreations()
        {
            try
            {
                ObjectCreationRun.RecoverAbandoned();
                ModelHub.PruneObjectCreations(DateTime.UtcNow.AddDays(-7));
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Calls <see cref="WebManager.IWorkspaceManager.EnsureHome"/> for every workspace, so a
        /// workspace without a valid home page receives one. A workspace with a valid home page
        /// costs one lookup.
        /// </summary>
        /// <remarks>
        /// Runs after the hierarchy verifier, because the home page is written through the object
        /// manager and its path depends on the repaired tree. A failure is logged per workspace
        /// and does not stop the remaining workspaces.
        /// </remarks>
        private static void EnsureWorkspaceHomes()
        {
            IReadOnlyList<Guid> workspaces;

            try
            {
                workspaces = [.. CoreHub.WorkspaceManager
                    .GetWorkspaces(new WebExpress.WebIndex.Queries.Query<Workspace>())
                    .Select(x => x.Id)];
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);

                return;
            }

            foreach (var workspaceId in workspaces)
            {
                try
                {
                    CoreHub.WorkspaceManager.EnsureHome(workspaceId);
                }
                catch (Exception ex)
                {
                    CoreHub.HttpServerContext?.Log?.Exception(ex);
                }
            }
        }

        /// <summary>
        /// Checks the object hierarchy and breaks parent cycles older data may carry
        /// (<see cref="WebMaintenance.HierarchyVerifier"/>).
        /// </summary>
        /// <remarks>
        /// It runs after the interrupted creations were taken back, so it does not judge objects
        /// that are about to disappear. A failure here must not keep the application from
        /// starting; it is logged.
        /// </remarks>
        private static void VerifyHierarchy()
        {
            try
            {
                WebMaintenance.HierarchyVerifier.Run(CoreHub.HttpServerContext?.Log);
            }
            catch (Exception ex)
            {
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }

            // after the verifier broke any cycle: fill and verify the path index (phase 3) and
            // turn it on; a failure leaves it off and every reader walks the parent relation
            try
            {
                WebManager.ObjectPathIndex.Rebuild(CoreHub.HttpServerContext?.Log);
            }
            catch (Exception ex)
            {
                WebManager.ObjectPathIndex.Disable();
                CoreHub.HttpServerContext?.Log?.Exception(ex);
            }
        }

        /// <summary>
        /// Called when the host shuts down. The application holds no resources of its own;
        /// the database contexts are created and disposed per use.
        /// </summary>
        public void Dispose()
        {
            _backgroundWorker?.Dispose();

            WebTheme.AppearanceRegistration.Remove(CoreHub.ApplicationContext);
        }

        /// <summary>
        /// Lays the administered relation catalog over the framework defaults, so every link
        /// surface, the add dialog and the validation read what this installation defined
        /// rather than what WebExpress ships.
        /// </summary>
        /// <remarks>
        /// This cannot happen in the constructor, for the same reason the audit subscription
        /// cannot: the manager is resolved through the component hub, which hands out no
        /// manager until the application is registered. The registry keeps the framework
        /// defaults until this runs, so a request arriving in between is answered with a
        /// smaller catalog rather than with none.
        /// </remarks>
        private static void PublishRelationTypes()
        {
            try
            {
                CoreHub.ObjectRelationTypeManager.Publish();
            }
            catch (Exception ex)
            {
                // an installation whose relation catalog cannot be read still starts; the
                // surfaces then offer the framework defaults, which is a smaller catalog
                // rather than a broken page
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
            }
        }

        /// <summary>
        /// Registers the WQL predicates, functions and attributes of KleeneStar with the index
        /// manager (<see cref="WebQuickfilter.WqlWithin.Register"/>,
        /// <see cref="WebQuickfilter.WqlApproval.Register"/>,
        /// <see cref="WebQuickfilter.WqlSla.Register"/>,
        /// <see cref="WebQuickfilter.WqlRelation.Register"/>,
        /// <see cref="WebQuickfilter.WqlLabel.Register"/>,
        /// <see cref="WebQuickfilter.WqlState.Register"/>,
        /// <see cref="WebQuickfilter.WqlFulltext.Register"/>,
        /// <see cref="WebQuickfilter.WqlObjectHistory.Register"/>,
        /// <see cref="WebQuickfilter.WqlIdentityFunctions.Register"/>,
        /// <see cref="WebQuickfilter.ObjectFieldAttributes.Register"/>), so the REST endpoints and
        /// the WQL prompts know <c>within("KEY")</c>, <c>approvalPending()</c>, <c>slaBreached()</c>, <c>linkedTo("KEY")</c> and their siblings, <c>hasLabel("text")</c>, <c>isOpen()</c>, <c>isDone()</c>, <c>~ "text"</c>, <c>order by relevance</c>, <c>currentUser()</c>, <c>currentGroups()</c>
        /// and the fields of the classes. A failure is logged and the start
        /// continues; the KleeneStar surfaces parse through
        /// <see cref="WebQuickfilter.WqlWithin.CreateParser{TIndexItem}"/>, which knows the
        /// predicates and the functions in any case.
        /// </summary>
        private static void RegisterWqlPredicates()
        {
            try
            {
                WebQuickfilter.WqlWithin.Register();
                WebQuickfilter.WqlApproval.Register();
                WebQuickfilter.WqlSla.Register();
                WebQuickfilter.WqlRelation.Register();
                WebQuickfilter.WqlLabel.Register();
                WebQuickfilter.WqlState.Register();
                WebQuickfilter.WqlFulltext.Register();
                WebQuickfilter.WqlObjectHistory.Register();
                WebQuickfilter.WqlIdentityFunctions.Register();
                WebQuickfilter.ObjectFieldAttributes.Register();
            }
            catch (Exception ex)
            {
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
            }
        }

        /// <summary>
        /// Subscribes the audit log to the managers it records, and writes the first event of
        /// this run.
        /// </summary>
        /// <remarks>
        /// This cannot happen in the constructor. The audit manager is resolved through the
        /// component hub, which does not hand out managers until the application it belongs to
        /// is registered - and that only happens once the constructor returns. Recording the
        /// startup here also means the event is written after the migration and the seed, so an
        /// installation that failed to come up leaves no entry claiming it did.
        /// <para>
        /// The startup event is what turns a gap in the log into a readable fact. Without it a
        /// restart is indistinguishable from a quiet night, and the sequence numbers on either
        /// side of it say nothing about why nothing happened in between.
        /// </para>
        /// </remarks>
        private static void RecordStartup()
        {
            try
            {
                var audit = CoreHub.AuditManager;

                audit.Connect();

                using var activity = audit.BeginActivity(AuditOrigin.System, Guid.Empty, "kleenestar.host");

                audit.Record
                (
                    AuditCategory.Lifecycle,
                    AuditAction.Started,
                    AuditTarget.Installation,
                    [
                        AuditDelta.Added("provider", ModelHub.DatabaseSettings?.Provider, AuditValueKind.Text),
                        AuditDelta.Added("assembly", ModelHub.DatabaseSettings?.Assembly, AuditValueKind.Text),
                        AuditDelta.Added
                        (
                            "version",
                            typeof(KleeneStarApplication).Assembly.GetName().Version?.ToString(),
                            AuditValueKind.Text
                        )
                    ],
                    AuditOutcome.Succeeded,
                    AuditSeverity.Notice
                );
            }
            catch (Exception ex)
            {
                // an installation that cannot audit its own startup still has to start; the
                // missing entry is visible as a run with no Started event preceding its changes
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
            }
        }
    }
}
