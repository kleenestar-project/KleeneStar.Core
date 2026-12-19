using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebPermission;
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

namespace KleeneStar.Core.WWW.Api._1_.HierarchyPaths
{
    /// <summary>
    /// The hierarchy paths users define for the tables of a view (<c>kleenestar.hierarchyview.md</c>).
    /// </summary>
    /// <remarks>
    /// The path dialog loads, creates and changes a path here and removes one. The view and its
    /// context travel as the query parameters <c>view</c> and <c>context</c>, which the dialog was
    /// opened with. A path belongs to the account that defined it. The accounts and groups it is
    /// shared with for editing read it for editing and change its name and levels as well; those
    /// it is shared with for viewing see it in the chip only. Removing it and changing its share
    /// lists stay the owner's. Nobody signed in defines nothing.
    /// </remarks>
    [Title("kleenestar.core:hierarchypath.api.title")]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Returns the record the dialog loads: the caller's path the <c>id</c> names, or the
        /// starting point of a new path.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The record, 404 for a path that is not the caller's.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var id = request?.GetParameter("id")?.Value;

            if (string.IsNullOrWhiteSpace(id) || id == "null")
            {
                // a new path starts with one level nesting by parent, the familiar tree
                return JsonApi.Json(new
                {
                    name = string.Empty,
                    levels = HierarchyPathPresets.Get(HierarchyPathPresets.Parent).Definition.ToJson(),
                    sharedWith = string.Empty,
                    sharedEditWith = string.Empty
                });
            }

            var path = Editable(id, request);

            if (path is null)
            {
                return new ResponseNotFound();
            }

            // a delete dialog shows the prolog alone and hides its fields: it asks in the
            // framework's general words, without naming the path
            if (string.Equals(request.GetParameter("mode")?.Value, "delete", StringComparison.OrdinalIgnoreCase))
            {
                return JsonApi.Json(new
                {
                    prolog = I18N.Translate(request, "webexpress.webui:delete.description")
                });
            }

            return JsonApi.Json(HierarchyPathSupport.Read(path));
        }

        /// <summary>
        /// Stores a new path for the view the dialog was opened for.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The stored path, 400 with the reason when it is refused, 403 for nobody.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Create(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var view = request?.GetParameter("view")?.Value;

            if (string.IsNullOrWhiteSpace(view))
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:hierarchypath.error.view"));
            }

            var context = request.GetParameter("context")?.Value;
            var now = DateTime.UtcNow;

            // the managing dialog creates a path the moment it is asked for one: a placeholder
            // name the list can show, nested by parent, shared with nobody
            if (string.Equals(request.GetParameter("placeholder")?.Value, "true", StringComparison.OrdinalIgnoreCase))
            {
                var contextKey = string.IsNullOrWhiteSpace(context) || context == "null" ? null : context.Trim();
                var taken = CoreHub.HierarchyPathManager.GetVisibleHierarchyPaths(view.Trim(), contextKey, identityId)
                    .Where(x => x.OwnerId == identityId)
                    .Select(x => x.Name);
                var placeholder = new HierarchyPath(Guid.NewGuid())
                {
                    Name = HierarchyPathSupport.PlaceholderName(I18N.Translate(request, "kleenestar.core:hierarchypath.placeholder.name"), taken),
                    Levels = HierarchyPathPresets.Get(HierarchyPathPresets.Parent).Definition.ToJson(),
                    ViewKey = view.Trim(),
                    ContextKey = contextKey,
                    OwnerId = identityId,
                    SharedWith = [],
                    SharedEditWith = [],
                    Created = now,
                    Updated = now
                };

                CoreHub.HierarchyPathManager.Add(placeholder);

                return Answer(placeholder, "kleenestar.core:notification.hierarchypath.created", request);
            }

            var payload = Payload.From(request);
            var refusal = Check(payload, request);

            if (refusal is not null)
            {
                return refusal;
            }

            var (viewers, editors) = ShareRecipients.Split(payload.SharedWith, payload.SharedEditWith, identityId);
            var path = new HierarchyPath(Guid.NewGuid())
            {
                Name = payload.Name.Trim(),
                Levels = payload.Definition.ToJson(),
                ViewKey = view.Trim(),
                ContextKey = string.IsNullOrWhiteSpace(context) || context == "null" ? null : context.Trim(),
                OwnerId = identityId,
                SharedWith = viewers,
                SharedEditWith = editors,
                Created = now,
                Updated = now
            };

            CoreHub.HierarchyPathManager.Add(path);

            return Answer(path, "kleenestar.core:notification.hierarchypath.created", request);
        }

        /// <summary>
        /// Changes the path the <c>id</c> names, once the caller owns it or it is shared with them
        /// for editing. The view, context and owner stay as they are, so an edit cannot move a
        /// path into another table or hand it to somebody else; the share lists change only when
        /// the owner saves.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The changed path, 400 with the reason when it is refused, 404 for a path the caller may not change.</returns>
        [Method(RequestMethod.PUT)]
        public IResponse Update(IRequest request)
        {
            var path = Editable(request?.GetParameter("id")?.Value, request);

            if (path is null)
            {
                return new ResponseNotFound();
            }

            var payload = Payload.From(request);
            var refusal = Check(payload, request);

            if (refusal is not null)
            {
                return refusal;
            }

            path.Name = payload.Name.Trim();
            path.Levels = payload.Definition.ToJson();

            if (path.OwnerId == CoreHub.SessionManager.GetCurrentIdentityId(request))
            {
                (path.SharedWith, path.SharedEditWith) = ShareRecipients.Split(payload.SharedWith, payload.SharedEditWith, path.OwnerId);
            }

            path.Updated = DateTime.UtcNow;

            CoreHub.HierarchyPathManager.Update(path);

            return Answer(path, "kleenestar.core:notification.hierarchypath.updated", request);
        }

        /// <summary>
        /// Removes the caller's path the <c>id</c> names.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>
        /// The removed path's id once removed - the confirmation closes on an answer without a
        /// message, and the managing dialog learns which path went - 404 for a path that is not
        /// the caller's.
        /// </returns>
        [Method(RequestMethod.DELETE)]
        public IResponse Delete(IRequest request)
        {
            var path = Own(request?.GetParameter("id")?.Value, request);

            if (path is null)
            {
                return new ResponseNotFound();
            }

            CoreHub.HierarchyPathManager.Remove(path.Id);

            return JsonApi.Json(new
            {
                data = new { id = path.OptionId },
                id = path.OptionId
            });
        }

        /// <summary>
        /// Returns the stored path an id names, provided the caller owns it.
        /// </summary>
        /// <param name="id">The option id or the bare id.</param>
        /// <param name="request">The request.</param>
        /// <returns>The path, or null.</returns>
        private static HierarchyPath Own(string id, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var path = HierarchyPathSupport.Find(id, null);

            return path?.OwnerId == identityId ? path : null;
        }

        /// <summary>
        /// Returns the stored path an id names, provided the caller may change it: its owner, or
        /// somebody it is shared with for editing.
        /// </summary>
        /// <param name="id">The option id or the bare id.</param>
        /// <param name="request">The request.</param>
        /// <returns>The path, or null.</returns>
        private static HierarchyPath Editable(string id, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var path = HierarchyPathSupport.Find(id, null);

            return HierarchyPathSupport.IsEditableBy(path, identityId) ? path : null;
        }

        /// <summary>
        /// Checks a payload and answers the first reason it is refused for.
        /// </summary>
        /// <param name="payload">The payload.</param>
        /// <param name="request">The request.</param>
        /// <returns>The refusal, or null when the payload may be stored.</returns>
        private static IResponse Check(Payload payload, IRequest request)
        {
            var errors = HierarchyPathSupport.Validate(payload.Name, payload.Definition);

            return errors.Count == 0
                ? null
                : JsonApi.Refuse(string.Join(" ", errors.Select(x => I18N.Translate(request, x))));
        }

        /// <summary>
        /// Answers a stored path with the option id the chip activates it by.
        /// </summary>
        /// <remarks>
        /// The answer carries a message: a form shows it rather than closing its dialog, so the
        /// dialog managing the paths stays open on the path just saved.
        /// </remarks>
        /// <param name="path">The path.</param>
        /// <param name="message">The key of the message.</param>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        private static IResponse Answer(HierarchyPath path, string message, IRequest request)
        {
            var text = I18N.Translate(request, message);

            return JsonApi.Json(new
            {
                data = new { id = path.OptionId, name = path.Name, message = text },
                id = path.OptionId,
                message = text
            });
        }

        /// <summary>
        /// What the dialog sends: a JSON body or form fields, with the levels as the JSON the
        /// editor keeps in its hidden input.
        /// </summary>
        private sealed class Payload
        {
            /// <summary>
            /// Gets the name.
            /// </summary>
            public string Name { get; private init; }

            /// <summary>
            /// Gets the levels.
            /// </summary>
            public HierarchyPathDefinition Definition { get; private init; }

            /// <summary>
            /// Gets the accounts and groups the path is shared with for viewing.
            /// </summary>
            public List<Guid> SharedWith { get; private init; } = [];

            /// <summary>
            /// Gets the accounts and groups the path is shared with for editing.
            /// </summary>
            public List<Guid> SharedEditWith { get; private init; } = [];

            /// <summary>
            /// Reads the payload of a request.
            /// </summary>
            /// <param name="request">The request.</param>
            /// <returns>The payload; empty fields when the body carries none.</returns>
            public static Payload From(IRequest request)
            {
                var fields = JsonApi.Read<Dictionary<string, JsonElement>>(request) ?? [];
                var values = new Dictionary<string, JsonElement>(fields, StringComparer.OrdinalIgnoreCase);

                return new Payload
                {
                    Name = Text(values, "name"),
                    Definition = Levels(values),
                    SharedWith = Ids(values, "sharedWith"),
                    SharedEditWith = Ids(values, "sharedEditWith")
                };
            }

            /// <summary>
            /// Reads a text field.
            /// </summary>
            private static string Text(Dictionary<string, JsonElement> values, string name)
            {
                return values.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            }

            /// <summary>
            /// Reads the levels, which arrive as the editor's JSON text or as a JSON value.
            /// </summary>
            private static HierarchyPathDefinition Levels(Dictionary<string, JsonElement> values)
            {
                if (!values.TryGetValue("levels", out var value))
                {
                    return new HierarchyPathDefinition();
                }

                return HierarchyPathDefinition.Parse(value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText());
            }

            /// <summary>
            /// Reads a list of ids, which a multi-select submits joined by semicolons and a JSON
            /// body may send as an array.
            /// </summary>
            private static List<Guid> Ids(Dictionary<string, JsonElement> values, string name)
            {
                if (!values.TryGetValue(name, out var value))
                {
                    return [];
                }

                object raw = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Array => value.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()).ToList(),
                    _ => null
                };

                return new Model.Converters.GuidListConverter().FromRaw(raw, typeof(List<Guid>)) as List<Guid> ?? [];
            }
        }
    }
}
