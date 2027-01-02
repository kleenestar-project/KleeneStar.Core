using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebManager
{
    using TemplateEntity = KleeneStar.Model.Entities.Template;

    /// <summary>
    /// The administration of the portals and their service requests.
    /// </summary>
    public sealed partial class ServicePortalManager
    {
        private const int MaxNameLength = 64;

        private static readonly string[] _inputModes =
            [PortalFieldSetting.Hidden, PortalFieldSetting.ReadOnly, PortalFieldSetting.Optional, PortalFieldSetting.Required];

        /// <summary>
        /// Returns the form of a name an address carries.
        /// </summary>
        /// <param name="value">The name.</param>
        /// <returns>Lower case letters and digits joined by dashes.</returns>
        public static string Slug(string value)
        {
            var chars = new System.Text.StringBuilder();

            foreach (var c in (value ?? string.Empty).Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c))
                {
                    chars.Append(c);
                }
                else if (chars.Length > 0 && chars[^1] != '-')
                {
                    chars.Append('-');
                }
            }

            return chars.ToString().TrimEnd('-');
        }

        /// <summary>
        /// Tells whether the account manages portals and service requests.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <returns><see langword="true"/> for an administrator of the installation.</returns>
        public bool MayManage(Guid callerId)
        {
            return callerId != Guid.Empty && AccountAuthorization.IsAdministrator(callerId);
        }

        /// <summary>
        /// Creates or changes a portal. The key it is addressed by follows the name when it
        /// is created and stays afterwards.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="portal">The values; an empty identifier creates a portal.</param>
        /// <param name="icon">An uploaded picture as data address, or null to keep the icon.</param>
        /// <returns>The stored portal.</returns>
        public ServicePortal SavePortal(Guid callerId, ServicePortal portal, string icon, string background = null)
        {
            ArgumentNullException.ThrowIfNull(portal);

            if (!MayManage(callerId))
            {
                throw new ServicePortalRefusal("kleenestar.core:serviceportal.refused", true);
            }

            var all = GetServicePortals();
            var existing = all.FirstOrDefault(x => x.Id == portal.Id);
            var name = portal.Name?.Trim();

            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || Slug(name).Length == 0)
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.name");
            }

            if (all.Any(x => x.Id != existing?.Id && (string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)
                || (existing is null && x.Key == Slug(name)))))
            {
                throw new ServicePortalRefusal("kleenestar.core:serviceportal.refused.duplicate");
            }

            // a class that is no candidate any more stays named, so that saving something else does
            // not take the knowledge base away from a workspace that is archived for a while
            var knowledge = (portal.KnowledgeClassIds ?? []).Distinct().ToList();

            if (knowledge.Except(existing?.KnowledgeClassIds ?? []).Except(GetKnowledgeClasses(callerId).Select(x => x.Id)).Any())
            {
                throw new ServicePortalRefusal("kleenestar.core:serviceportal.refused.knowledge");
            }

            var entity = existing ?? new ServicePortal { Key = Slug(name) };

            entity.Name = name;
            entity.Description = ProseText.ForStorage(portal.Description ?? string.Empty);
            entity.Active = portal.Active;
            entity.TenantIds = [.. portal.TenantIds.Distinct()];
            entity.GroupIds = [.. portal.GroupIds.Distinct()];
            entity.KnowledgeClassIds = knowledge;
            entity.Icon = StoreIcon(entity.Id, icon) ?? entity.Icon;

            // an empty value removes the picture, the address it already has keeps it
            if (background is { Length: 0 })
            {
                CoreHub.RemoveStoredIcons(BackgroundOwner(entity.Id));
                entity.Background = null;
            }
            else
            {
                entity.Background = StoreIcon(BackgroundOwner(entity.Id), background) ?? entity.Background;
            }

            if (existing is null)
            {
                Add(entity);
            }
            else
            {
                Update(entity);
            }

            return entity;
        }

        /// <summary>
        /// Deletes a portal no service request belongs to.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="id">The portal.</param>
        /// <returns><see langword="true"/> when it was deleted.</returns>
        public bool DeletePortal(Guid callerId, Guid id)
        {
            if (!MayManage(callerId) || GetServicePortal(id) is null)
            {
                return false;
            }

            if (CoreHub.TemplateManager.GetTemplates(new Query<TemplateEntity>().Where(x => x.ServiceRequest)).Any(x => x.PortalIds.Contains(id)))
            {
                throw new ServicePortalRefusal("kleenestar.core:serviceportal.refused.used");
            }

            Remove(id);

            return true;
        }

        /// <summary>
        /// Returns the classes a service request can belong to.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <returns>The portal-visible classes; none for a caller who does not manage.</returns>
        public IReadOnlyList<Class> GetServiceRequestClasses(Guid callerId)
        {
            return !MayManage(callerId)
                ? []
                : [.. CoreHub.ClassManager
                    .GetClasses(new Query<Class>().Where(x => x.PortalVisible))
                    .Where(x => x.State == ClassState.Active && !x.IsAbstract)
                    .Where(x => CoreHub.WorkspaceManager.GetWorkspace(x.WorkspaceId)?.Abstract != true)
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the priorities a request of a class can have.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The active priorities in their order.</returns>
        public static IReadOnlyList<Priority> GetPriorities(Guid classId)
        {
            return [.. CoreHub.PriorityManager
                .GetPriorities(new ClassIdParameter(classId))
                .Where(p => p.State == PriorityState.Active)
                .OrderBy(p => p.Order)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the service requests.
        /// </summary>
        public IReadOnlyList<ServiceRequest> GetServiceRequests(Guid callerId)
        {
            var classes = GetServiceRequestClasses(callerId).ToDictionary(x => x.Id);

            return [.. CoreHub.TemplateManager
                .GetTemplates(new Query<TemplateEntity>().Where(x => x.ServiceRequest))
                .Where(x => classes.ContainsKey(x.ClassId))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(x => ToServiceRequest(x, classes[x.ClassId]))];
        }

        /// <summary>
        /// Returns a service request, or null.
        /// </summary>
        public ServiceRequest GetServiceRequest(Guid callerId, Guid id)
        {
            return GetServiceRequests(callerId).FirstOrDefault(x => x.Id == id);
        }

        /// <summary>
        /// Creates or changes a service request.
        /// </summary>
        public ServiceRequest SaveServiceRequest(Guid callerId, ServiceRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var classes = GetServiceRequestClasses(callerId);
            var cls = classes.FirstOrDefault(x => x.Id == request.ClassId)
                ?? throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.class", true);

            var existing = request.Id == Guid.Empty ? null : CoreHub.TemplateManager.GetTemplate(request.Id);

            // only a service request is changed here, and only by somebody who administers
            // the class it belongs to now as well as the one it moves to
            if (request.Id != Guid.Empty
                && (existing is null || !existing.ServiceRequest || classes.All(x => x.Id != existing.ClassId)))
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.class", true);
            }

            var name = request.Name?.Trim();

            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.name");
            }

            // names are unique among all templates, and the portal addresses a template by the
            // slug of its name
            if (CoreHub.TemplateManager
                .GetTemplates(new Query<TemplateEntity>())
                .Any(x => x.Id != request.Id && string.Equals(Slug(x.Name), Slug(name), StringComparison.OrdinalIgnoreCase)))
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.duplicate");
            }

            // a copy starts from its source, which the caller has to maintain as well
            var source = existing is null && request.CopyOf is { } copyOf && GetServiceRequest(callerId, copyOf) is not null
                ? CoreHub.TemplateManager.GetTemplate(copyOf)
                : null;
            var presets = (existing ?? source) is not { } origin
                ? []
                : new Dictionary<string, string>(CoreHub.TemplateManager.GetStoredPresets(origin.Id), StringComparer.OrdinalIgnoreCase);

            Set(presets, "Summary", request.Summary?.Trim());
            Set(presets, "Priority", request.Priority);
            Set(presets, "Description", ProseText.IsEmpty(request.Details) ? null : ProseText.ForStorage(request.Details));

            if ((request.PortalIds ?? []).Any(x => GetServicePortal(x) is null))
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.portal");
            }

            var now = DateTime.UtcNow;
            var entity = existing ?? new TemplateEntity
            {
                Category = source?.Category,
                Icon = source?.Icon ?? cls.Icon,
                PortalFields = source?.PortalFields,
                Created = now,
                ServiceRequest = true
            };

            entity.Name = name;
            entity.Description = ProseText.ForStorage(request.Description ?? string.Empty);
            entity.ClassId = cls.Id;
            entity.Class = null;
            entity.PortalIds = [.. (request.PortalIds ?? []).Distinct()];
            entity.Icon = StoreIcon(entity.Id, request.Icon) ?? entity.Icon;
            entity.State = request.Active ? TemplateState.Active : TemplateState.Archived;
            entity.Presets = presets.Count == 0 ? null : JsonSerializer.Serialize(presets);
            entity.Updated = now;

            if (existing is null)
            {
                CoreHub.TemplateManager.AddTemplate(entity);
            }
            else
            {
                CoreHub.TemplateManager.UpdateTemplate(entity);
            }

            return ToServiceRequest(entity, cls);
        }

        /// <summary>
        /// Deletes a service request no work structure uses.
        /// </summary>
        public bool DeleteServiceRequest(Guid callerId, Guid id)
        {
            if (GetServiceRequest(callerId, id) is null)
            {
                return false;
            }

            if (CoreHub.TemplateHierarchyManager?.GetHierarchyIdsUsing(id).Any() == true)
            {
                throw new ServicePortalRefusal("kleenestar.core:servicerequest.refused.hierarchy");
            }

            CoreHub.TemplateManager.RemoveTemplate(CoreHub.TemplateManager.GetTemplate(id));

            return true;
        }

        /// <summary>
        /// Tells whether a field can be offered on a portal form. Fields that reach into the
        /// installation (accounts, workflow, files, secrets) are not, and a reference only with a
        /// filter that says what it offers.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        public static bool IsPortalField(Field field)
        {
            return field is { Deprecated: false, State: FieldState.Active }
                && (field.FieldType is FieldType.Text or FieldType.Multiline or FieldType.RichText or FieldType.Number
                    or FieldType.Date or FieldType.Boolean or FieldType.Selection or FieldType.Radio or FieldType.Choice
                    or FieldType.Tag

                    // the filter says which objects are released for requesters, who may not read
                    // them otherwise; without one a reference would offer everything
                    || (field.FieldType == FieldType.Reference && !string.IsNullOrWhiteSpace(field.Wql)))
                && !new[] { "title", "summary", "description", "priority", "audience", "choice" }
                    .Contains(field.Name, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the form of a service request for its configuration.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="id">The service request.</param>
        /// <returns>The definition, or null when the caller does not maintain it.</returns>
        public RequestFormDefinition GetServiceRequestForm(Guid callerId, Guid id)
        {
            if (GetServiceRequest(callerId, id) is not { } item)
            {
                return null;
            }

            var cls = GetServiceRequestClasses(callerId).FirstOrDefault(x => x.Id == item.ClassId);

            return cls is null ? null : FormOf(cls, CoreHub.TemplateManager.GetTemplate(id));
        }

        /// <summary>
        /// Stores which fields the portal form of a service request shows and accepts, and
        /// their preset values. Fields that are not named keep their settings.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="id">The service request.</param>
        /// <param name="descriptionMode">The mode of the description.</param>
        /// <param name="priorityMode">The mode of the urgency.</param>
        /// <param name="fields">Mode and preset value per field identifier.</param>
        /// <summary>
        /// Returns every field a request form of a class can ask for, with the settings of a
        /// service request where one is given. The listed fields come first, in their order.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="classId">The class.</param>
        /// <param name="id">The service request, or null for a new one.</param>
        /// <returns>The definition, or null for a caller who does not manage.</returns>
        public RequestFormDefinition GetRequestFormCatalog(Guid callerId, Guid classId, Guid? id)
        {
            var cls = GetServiceRequestClasses(callerId).FirstOrDefault(x => x.Id == classId);

            if (cls is null)
            {
                return null;
            }

            var template = id is { } known && GetServiceRequest(callerId, known) is not null
                ? CoreHub.TemplateManager.GetTemplate(known)
                : new TemplateEntity { ClassId = classId };

            return FormOf(cls, template);
        }

        /// <summary>
        /// Stores what the request form of a service request asks for.
        /// </summary>
        /// <param name="callerId">The account.</param>
        /// <param name="id">The service request.</param>
        /// <param name="descriptionMode">The mode of the text.</param>
        /// <param name="priorityMode">The mode of the urgency.</param>
        /// <param name="fields">The fields of the form in their order; a field not listed is hidden
        /// and loses its default value. Null leaves the fields as they are.</param>
        /// <returns><see langword="false"/> when the service request is not to be seen.</returns>
        public bool SaveServiceRequestForm(Guid callerId, Guid id, string descriptionMode, string priorityMode, IReadOnlyList<(Guid Id, string Mode, string Value)> fields)
        {
            if (GetServiceRequestForm(callerId, id) is not { } definition)
            {
                return false;
            }

            var entity = CoreHub.TemplateManager.GetTemplate(id);
            var presets = new Dictionary<string, string>(CoreHub.TemplateManager.GetStoredPresets(id), StringComparer.OrdinalIgnoreCase);
            var settings = new List<PortalFieldSetting>
            {
                new() { Field = "Description", Mode = Mode(descriptionMode, definition.DescriptionMode) },
                new() { Field = "Priority", Mode = Mode(priorityMode, definition.PriorityMode) }
            };
            var known = definition.Fields.ToDictionary(x => x.Field.Id);
            var listed = fields ?? [.. definition.Fields.Where(x => x.Mode != PortalFieldSetting.Hidden).Select(x => (x.Field.Id, x.Mode, x.Value))];

            foreach (var (fieldId, mode, value) in listed.DistinctBy(x => x.Id))
            {
                if (known.TryGetValue(fieldId, out var field))
                {
                    settings.Add(new() { Field = field.Field.Name, Mode = Mode(mode, field.Mode) });
                    Set(presets, field.Field.Name, Normalize(field.Field, value));
                }
            }

            var names = settings.Select(x => x.Field).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var field in definition.Fields.Where(x => !names.Contains(x.Field.Name)))
            {
                presets.Remove(field.Field.Name);
            }

            entity.Class = null;
            entity.PortalFields = JsonSerializer.Serialize(settings);
            entity.Presets = presets.Count == 0 ? null : JsonSerializer.Serialize(presets);
            entity.Updated = DateTime.UtcNow;
            CoreHub.TemplateManager.UpdateTemplate(entity);

            return true;
        }

        /// <returns><see langword="true"/> when the settings were stored.</returns>
        public bool SaveServiceRequestForm(Guid callerId, Guid id, string descriptionMode, string priorityMode, IReadOnlyDictionary<Guid, (string Mode, string Value)> fields)
        {
            if (GetServiceRequestForm(callerId, id) is not { } definition)
            {
                return false;
            }

            var entity = CoreHub.TemplateManager.GetTemplate(id);
            var presets = new Dictionary<string, string>(CoreHub.TemplateManager.GetStoredPresets(id), StringComparer.OrdinalIgnoreCase);
            var settings = new List<PortalFieldSetting>
            {
                new() { Field = "Description", Mode = Mode(descriptionMode, definition.DescriptionMode) },
                new() { Field = "Priority", Mode = Mode(priorityMode, definition.PriorityMode) }
            };

            foreach (var field in definition.Fields)
            {
                var (mode, value) = fields?.TryGetValue(field.Field.Id, out var given) == true
                    ? given
                    : (field.Mode, field.Value);

                settings.Add(new() { Field = field.Field.Name, Mode = Mode(mode, field.Mode) });
                Set(presets, field.Field.Name, Normalize(field.Field, value));
            }

            entity.Class = null;
            entity.PortalFields = JsonSerializer.Serialize(settings);
            entity.Presets = presets.Count == 0 ? null : JsonSerializer.Serialize(presets);
            entity.Updated = DateTime.UtcNow;
            CoreHub.TemplateManager.UpdateTemplate(entity);

            return true;
        }

        private static string Mode(string mode, string fallback)
        {
            return _inputModes.FirstOrDefault(x => string.Equals(x, mode, StringComparison.OrdinalIgnoreCase)) ?? fallback;
        }

        /// <summary>
        /// Returns what the portal form of a class and service request shows.
        /// </summary>
        /// <param name="cls">The class of the request type.</param>
        /// <param name="serviceRequest">The service request, or null for a blank request.</param>
        /// <returns>The definition.</returns>
        public static RequestFormDefinition FormOf(Class cls, TemplateEntity serviceRequest)
        {
            var definition = new RequestFormDefinition { WorkspaceId = cls.WorkspaceId };

            if (serviceRequest is null)
            {
                return definition;
            }

            var settings = string.IsNullOrWhiteSpace(serviceRequest.PortalFields)
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : (JsonSerializer.Deserialize<List<PortalFieldSetting>>(serviceRequest.PortalFields) ?? [])
                    .GroupBy(x => x.Field, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(x => x.Key, x => x.Last().Mode, StringComparer.OrdinalIgnoreCase);
            var order = settings.Keys.Select((name, index) => (name, index))
                .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);
            var presets = CoreHub.TemplateManager.GetPresets(serviceRequest.Id);

            definition.DescriptionMode = Mode(settings.GetValueOrDefault("Description"), PortalFieldSetting.Optional);
            definition.PriorityMode = Mode(settings.GetValueOrDefault("Priority"), PortalFieldSetting.Optional);
            definition.Fields = [.. CoreHub.FieldManager
                .GetFields(new ClassIdParameter(cls.Id))
                .Where(IsPortalField)
                .OrderBy(x => order.GetValueOrDefault(x.Name, int.MaxValue))
                .Select(x => new RequestField
                (
                    x,
                    Mode(settings.GetValueOrDefault(x.Name), PortalFieldSetting.Hidden),
                    presets.TryGetValue(x.Name, out var value) ? value : null
                ))];

            return definition;
        }

        /// <summary>
        /// Brings an entered value into the form a field stores.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="value">The entered value.</param>
        /// <returns>The stored value, or null.</returns>
        public static string Normalize(Field field, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return field.FieldType switch
            {
                FieldType.Boolean => FieldValueForm.StoreBoolean(value),
                FieldType.Date => FieldValueForm.StoreDate(value, null, System.Globalization.CultureInfo.CurrentCulture),
                FieldType.RichText => ProseText.IsEmpty(value) ? null : ProseText.ForStorage(value),
                FieldType.Reference => ObjectFieldAttributes.ReferencedIds(value) is { Count: > 0 } ids
                    ? string.Join(";", field.Cardinality == FieldCardinality.Multiple ? ids : ids.Take(1))
                    : null,
                _ => value
            };
        }

        /// <summary>
        /// Projects a template entry onto a service request.
        /// </summary>
        /// <param name="template">The template.</param>
        /// <param name="cls">Its class.</param>
        /// <returns>The service request.</returns>
        private static ServiceRequest ToServiceRequest(TemplateEntity template, Class cls)
        {
            var presets = CoreHub.TemplateManager.GetStoredPresets(template.Id);

            return new ServiceRequest
            {
                Id = template.Id,
                ClassId = cls.Id,
                PortalIds = [.. template.PortalIds],
                Icon = template.Icon?.Uri?.ToString(),
                RequestTypeName = cls.Name,
                Name = template.Name,
                Description = template.Description,
                Summary = presets.GetValueOrDefault("Summary"),
                Details = presets.GetValueOrDefault("Description"),
                Priority = presets.GetValueOrDefault("Priority"),
                Active = template.State == TemplateState.Active
            };
        }

        /// <summary>
        /// Stores a preset, or removes it when it is blank.
        /// </summary>
        /// <param name="presets">The presets.</param>
        /// <param name="name">The name.</param>
        /// <param name="value">The value.</param>
        private static void Set(Dictionary<string, string> presets, string name, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                presets.Remove(name);
            }
            else
            {
                presets[name] = value;
            }
        }

        /// <summary>
        /// Returns the owner the background of a portal is stored under.
        /// </summary>
        /// <param name="portalId">The portal.</param>
        /// <returns>The owner.</returns>
        private static Guid BackgroundOwner(Guid portalId)
        {
            // stored pictures are kept one per owner, so the background needs an owner of its own
            var bytes = portalId.ToByteArray();
            bytes[0] ^= 0xFF;

            return new Guid(bytes);
        }

        /// <summary>
        /// Stores a picture the form sends inline.
        /// </summary>
        /// <param name="ownerId">The owner of the file.</param>
        /// <param name="address">The value of the form.</param>
        /// <returns>The stored picture, or null when the value is no new picture.</returns>
        private static ImageIcon StoreIcon(Guid ownerId, string address)
        {
            if (address?.StartsWith("data:", StringComparison.OrdinalIgnoreCase) != true)
            {
                return null;
            }

            var picture = new RestApiCrudFormData { ["Icon"] = address }
                .DetachAvatar("Icon", AvatarStorage.Options, new RestApiValidationResult());

            return picture.State == RestApiFormFieldState.Valid ? CoreHub.StoreIcon(ownerId, picture.Value) : null;
        }
    }
}
