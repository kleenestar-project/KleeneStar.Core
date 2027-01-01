using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_
{
    /// <summary>
    /// Takes a CSV file into the import directory of the workspace. With <c>id</c> the import
    /// reads that file from now on.
    /// </summary>
    [Title("kleenestar.core:import.manage.title")]
    [Cache]
    public sealed class Upload : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Upload()
        {
        }

        /// <summary>
        /// Stores the posted file.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The name of the stored file.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Create(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            var id = request.GetParameter("id")?.Value;
            var definition = JsonApi.ParseId(id) is Guid guid ? CoreHub.ImportManager.GetImport(guid) : null;

            if (!string.IsNullOrEmpty(id) && (definition?.WorkspaceId != workspace.Id || definition.SourceType != ImportUpload.SourceType))
            {
                return new ResponseNotFound();
            }

            var file = (request as Request)?.Parameters.OfType<ParameterFile>().FirstOrDefault();

            try
            {
                var name = ImportUpload.Save
                (
                    ImportManager.DirectoryOf(workspace),
                    file?.Value,
                    file?.Data,
                    CoreHub.ImportOptions.MaxSizeMegabytes
                );

                if (definition is not null)
                {
                    var settings = new Dictionary<string, string>(ImportManager.ReadMap(definition.Settings)) { ["location"] = name };

                    definition.Settings = JsonSerializer.Serialize(settings);
                    // a run acts for whoever changed the import last
                    definition.CreatorId = CoreHub.SessionManager.GetCurrentIdentityId(request);
                    CoreHub.ImportManager.UpdateImport(definition);
                }

                return JsonApi.Json(new { file = name });
            }
            catch (ImportException ex)
            {
                return JsonApi.Refuse(ex.Problem.Text(key => I18N.Translate(request, key)));
            }
        }
    }
}
