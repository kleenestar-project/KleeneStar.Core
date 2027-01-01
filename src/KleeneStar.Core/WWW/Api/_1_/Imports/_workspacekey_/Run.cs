using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// Queues a run of an import.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [Cache]
    public sealed class Run : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Run()
        {
        }

        /// <summary>
        /// Answers the load of the confirmation form.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            return JsonApi.Authorize(request, out _) ?? JsonApi.EmptyForm();
        }

        /// <summary>
        /// Queues a run of an import.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Execute(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            var id = JsonApi.ParseId(JsonApi.Read<JsonApi.IdPayload>(request)?.Id);
            var definition = id is { } known ? CoreHub.ImportManager.GetImport(known) : null;

            if (definition is null || definition.WorkspaceId != workspace.Id)
            {
                return new ResponseNotFound();
            }

            ImportNotices.Started(definition, CoreHub.ImportManager.Queue(definition.Id, false, request), request);

            return JsonApi.Json(new { id = definition.Id, uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>(request.GetParameter<WorkspaceKeyParameter>(), definition.Id)?.ToString() });
        }
    }
}
