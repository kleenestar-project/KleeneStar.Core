using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// Loads and saves the imports of a workspace, for its administrators.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [WorkspaceKeySegment]
    [Cache]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Answers the form of an import, or the imports of the workspace.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            if (!JsonApi.IsFormLoad(request))
            {
                return JsonApi.Json(CoreHub.ImportManager.GetImports(workspace.Id).Select(x => new { id = x.Id, name = x.Name, sourceType = x.SourceType }));
            }

            var definition = JsonApi.ParseId(request.GetParameter("id")?.Value) is Guid id ? CoreHub.ImportManager.GetImport(id) : null;

            if (definition is null)
            {
                return JsonApi.EmptyForm();
            }

            return definition.WorkspaceId == workspace.Id
                ? JsonApi.Json(new { data = ImportForm.Of(definition) })
                : new ResponseNotFound();
        }

        /// <summary>
        /// Creates or changes an import.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            var content = JsonApi.Read<Dictionary<string, JsonElement>>(request);
            var payload = content is null ? null : ImportForm.Values(content);

            if (payload is null)
            {
                return JsonApi.Refuse(I18N.Translate(request, ImportMessage.Problem("body").Key));
            }

            var id = JsonApi.ParseId(payload.GetValueOrDefault("id"));
            var existing = id is Guid known ? CoreHub.ImportManager.GetImport(known) : null;

            if (id is not null && (existing is null || existing.WorkspaceId != workspace.Id))
            {
                return new ResponseNotFound();
            }

            var definition = existing ?? new ImportDefinition
            {
                WorkspaceId = workspace.Id,
                ClassId = JsonApi.ParseId(payload.GetValueOrDefault("classId")) ?? Guid.Empty,
                SourceType = payload.GetValueOrDefault("sourceType"),
                TimeOfDay = "02:00"
            };

            ImportForm.Apply(definition, payload, workspace);

            // an import runs on behalf of whoever saved it last, never of an account named by
            // the payload
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);

            definition.CreatorId = caller == Guid.Empty ? null : caller;

            var problems = CoreHub.ImportManager.Validate(definition);

            if (problems.Count > 0)
            {
                return JsonApi.Refuse(string.Join(" ", problems.Select(x => x.Text(key => I18N.Translate(request, key)))));
            }

            if (existing is null)
            {
                CoreHub.ImportManager.AddImport(definition);
            }
            else
            {
                CoreHub.ImportManager.UpdateImport(definition);
            }

            return JsonApi.Json(new
            {
                id = definition.Id,
                uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>(request.GetParameter<WorkspaceKeyParameter>(), definition.Id)?.ToString()
            });
        }
    }
}
