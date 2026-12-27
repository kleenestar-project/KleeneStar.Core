using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using WebExpress.WebCore;
using WebExpress.WebUI.WebNotification;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// Tells whoever started a run by hand how it went: a pop-up, and an entry of the
    /// notification center, both leading to the import and its table of runs.
    /// </summary>
    internal static class ImportNotices
    {
        private const string Title = "kleenestar.core:import.notification.title";

        // the topic "operations" of the notification preferences goes by this start of the key
        private const string Message = "kleenestar.core:operation.notification.import.";

        /// <summary>
        /// Says that a run is on its way, or waiting already.
        /// </summary>
        public static void Started(ImportDefinition definition, bool queued, IRequest request)
        {
            Popup(request, $"{I18N.Translate(request, Message + (queued ? "started" : "busy"))} ({definition.Name})", PageUri(definition), 5000);
        }

        /// <summary>
        /// Records the outcome of a run for whoever asked for it.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <param name="run">The run, or null when the import was running already.</param>
        /// <param name="request">The request that asked.</param>
        public static void Finished(ImportDefinition definition, ImportRun run, IRequest request)
        {
            var requester = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (requester == Guid.Empty)
            {
                return;
            }

            var outcome = Message + run?.Status switch
            {
                null => "busy",
                ImportRunStatus.Succeeded => "succeeded",
                ImportRunStatus.PartiallyFailed => "partial",
                _ => "failed"
            };
            var subject = run is null ? definition.Name : $"{definition.Name}: {Figures(run, request)}";
            var target = PageUri(definition);
            var popup = false;

            using (CoreHub.SessionManager.BeginIdentity(requester))
            {
                (CoreHub.NotificationCenterManager as NotificationCenterManager)?.Record(Title, outcome, subject, target, null, out popup);
            }

            if (popup)
            {
                Popup(request, $"{I18N.Translate(request, outcome)} ({subject})", PageUri(definition), 15000);
            }
        }

        private static string Figures(ImportRun run, IRequest request)
        {
            return string.Format
            (
                CultureInfo.InvariantCulture,
                I18N.Translate(request, "kleenestar.core:import.run.figures"),
                run.Read, run.CreatedCount, run.UpdatedCount, run.Unchanged, run.Skipped, run.Failed
            );
        }

        // the page of the import, whose table of runs is the report
        private static string PageUri(ImportDefinition definition)
        {
            var key = CoreHub.WorkspaceManager.GetWorkspace(definition.WorkspaceId)?.Key;

            return ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>
            (
                new global::KleeneStar.Core.WebParameter.WorkspaceKeyParameter(key),
                definition.Id
            )?.ToString();
        }

        private static void Popup(IRequest request, string text, string link, int durability)
        {
            var application = WebEx.ComponentHub?.ApplicationManager?.GetApplication<KleeneStarApplication>();

            if (application is null || request is not Request session || session.Session is null)
            {
                return;
            }

            WebEx.ComponentHub.GetComponentManager<NotificationManager>()?.AddNotification
            (
                applicationContext: application,
                request: session,
                message: text,
                durability: durability,
                heading: I18N.Translate(request, Title),
                icon: CoreHub.ApplicationContext?.Icon?.ToUri()?.ToString(),
                link: link
            );
        }

    }
}
