using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebControl;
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

namespace KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// REST endpoint over the approval policies of a workspace: <c>GET</c> lists them,
    /// <c>POST</c> adds one or - with an <c>id</c> - changes one. The URL is
    /// <c>/api/1/approvalpolicies/{workspacekey}</c>.
    /// </summary>
    /// <remarks>
    /// Who approves what is workspace administration. A policy is validated in full - every
    /// step, approver and condition, every state against the class's workflow - and refused
    /// with the problems, told in the caller's language. The steps come as text (<c>steps</c>) or
    /// as the tree of the graphical editor (<c>flow</c>). On a change, steps and states the body
    /// leaves out stay as they are; an empty state clears it.
    /// </remarks>
    [Title("kleenestar.core:approval.api.policies.title")]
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
        /// Handles <c>GET</c>: the policies of the workspace, or - for the wizard, with
        /// <c>?mode</c> - the policy it changes (<c>?id</c>) or starts from (<c>?template</c>).
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The policies as JSON.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            if (JsonApi.IsFormLoad(request))
            {
                if (JsonApi.ParseId(request.GetParameter("id")?.Value) is Guid policyId)
                {
                    var policy = CoreHub.ApprovalManager.GetPolicy(policyId);

                    return policy is null || policy.WorkspaceId != workspace.Id
                        ? new ResponseNotFound()
                        : JsonApi.Json(ToForm(policy, null, null));
                }

                var template = ApprovalTemplates.Get(request.GetParameter("template")?.Value);

                return JsonApi.Json(ToForm(null, template?.Steps, template is null ? null : I18N.Translate(request, template.Label)));
            }

            return JsonApi.Json(CoreHub.ApprovalManager.GetPolicies(workspace.Id).Select(x => ToDto(x)));
        }

        /// <summary>
        /// Handles <c>POST</c>: adds a policy, or changes the one the body names.
        /// </summary>
        /// <param name="request">The request carrying the policy.</param>
        /// <returns>The stored policy, or the problems that kept it from being stored.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            var refusal = JsonApi.Authorize(request, out var workspace);

            if (refusal is not null)
            {
                return refusal;
            }

            // the problems are checked in English and told in the reader's language
            IResponse Refuse(params IEnumerable<string> problems) => JsonApi.Refuse(string.Join(" ", problems.Select(x => ApprovalProblemText.Translate(x, key => I18N.Translate(request, key)))));

            var payload = JsonApi.Read<PolicyPayload>(request);

            if (payload is null)
            {
                return Refuse("The request body must describe an approval policy.");
            }

            var id = JsonApi.ParseId(payload.Id);
            var existing = id is { } policyId ? CoreHub.ApprovalManager.GetPolicy(policyId) : null;

            if (id is not null && (existing is null || existing.WorkspaceId != workspace.Id))
            {
                return new ResponseNotFound();
            }

            var callerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var policy = existing ?? new ApprovalPolicy
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspace.Id,
                CreatedById = callerId == Guid.Empty ? null : callerId
            };

            policy.Name = payload.Name?.Trim();
            policy.Description = ProseText.IsEmpty(payload.Description) ? null : ProseText.ForStorage(payload.Description.Trim());
            var classId = JsonApi.ParseId(payload.ClassId) ?? Guid.Empty;

            // the states belong to a class: with another one, what the body leaves out is gone
            var keep = existing is not null && existing.ClassId == classId;

            policy.ClassId = classId;
            policy.State = string.Equals(payload.State, "disabled", StringComparison.OrdinalIgnoreCase)
                ? ApprovalPolicyState.Disabled
                : ApprovalPolicyState.Active;

            if (!string.IsNullOrWhiteSpace(payload.AccessModifier))
            {
                if (!Enum.TryParse<WorkspaceAccessModifier>(payload.AccessModifier, true, out var modifier) || !Enum.IsDefined(modifier))
                {
                    return Refuse($"Unknown access modifier '{payload.AccessModifier}'.");
                }

                policy.AccessModifier = modifier;
            }

            policy.AllowSelfApproval = IsTrue(payload.AllowSelfApproval);
            policy.RequestStatusId = keep && payload.RequestStatusId is null ? policy.RequestStatusId : JsonApi.ParseId(payload.RequestStatusId);
            policy.ApprovedStatusId = keep && payload.ApprovedStatusId is null ? policy.ApprovedStatusId : JsonApi.ParseId(payload.ApprovedStatusId);
            policy.RejectedStatusId = keep && payload.RejectedStatusId is null ? policy.RejectedStatusId : JsonApi.ParseId(payload.RejectedStatusId);
            policy.DecisiveFieldIds = keep && payload.DecisiveFieldIds is null
                ? policy.DecisiveFieldIds ?? []
                : [.. (payload.DecisiveFieldIds ?? string.Empty)
                    .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(JsonApi.ParseId)
                    .Where(x => x is not null)
                    .Select(x => x.Value)
                    .Distinct()];

            // the graphical editor sends its tree of steps, which is written as text; the
            // problems of the text then name the step they are about, not a line nobody saw
            ApprovalBlockSteps written = null;

            if (payload.Flow is not null)
            {
                written = ApprovalBlocks.ToSteps(payload.Flow);

                if (written.Problems.Count > 0)
                {
                    return Refuse(written.Problems);
                }

                policy.Steps = written.Text;
            }
            else if (payload.Steps is not null || existing is null)
            {
                policy.Steps = payload.Steps?.Replace("\r\n", "\n");
            }

            var problems = CoreHub.ApprovalManager.Validate(policy);

            if (problems.Count > 0)
            {
                return Refuse(written?.Explain(problems) ?? problems);
            }

            if (existing is null)
            {
                CoreHub.ApprovalManager.AddPolicy(policy);
            }
            else
            {
                CoreHub.ApprovalManager.UpdatePolicy(policy);
            }

            // the wizard follows the answer: back to where it was opened, or to the overview
            var uri = ApprovalView.Back(request, CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(new WorkspaceKeyParameter(workspace.Key)));

            return JsonApi.Json(ToDto(CoreHub.ApprovalManager.GetPolicy(policy.Id), uri?.ToString()));
        }

        /// <summary>
        /// Reads a flag as it arrives: a boolean from the wizard, a text from a posted form.
        /// </summary>
        /// <param name="value">The value, or <see langword="null"/> when it was left out.</param>
        /// <returns>The flag.</returns>
        internal static bool IsTrue(JsonElement? value)
        {
            return value?.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.String => value.Value.GetString()?.Trim().ToLowerInvariant() is "true" or "on" or "1",
                _ => false
            };
        }

        /// <summary>
        /// Projects a policy onto its wire shape.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <param name="uri">Where the wizard goes on, or <see langword="null"/>.</param>
        /// <returns>The DTO.</returns>
        internal static object ToDto(ApprovalPolicy policy, string uri = null)
        {
            return new
            {
                id = policy.Id,
                name = policy.Name,
                description = policy.Description,
                classId = policy.ClassId,
                steps = policy.Steps,
                state = policy.State.ToString().ToLowerInvariant(),
                accessModifier = policy.AccessModifier.ToString().ToLowerInvariant(),
                allowSelfApproval = policy.AllowSelfApproval,
                requestStatusId = policy.RequestStatusId,
                approvedStatusId = policy.ApprovedStatusId,
                rejectedStatusId = policy.RejectedStatusId,
                decisiveFieldIds = policy.DecisiveFieldIds ?? [],
                updated = policy.Updated,
                uri
            };
        }

        /// <summary>
        /// Projects a policy onto the fields of the wizard; a new one is active and starts with
        /// what its template says.
        /// </summary>
        /// <param name="policy">The policy, or <see langword="null"/> for a new one.</param>
        /// <param name="steps">The steps of a new policy, or <see langword="null"/>.</param>
        /// <param name="name">The name of a new policy, or <see langword="null"/>.</param>
        /// <returns>The answer to the load of the form.</returns>
        private static object ToForm(ApprovalPolicy policy, string steps, string name)
        {
            return new
            {
                data = new
                {
                    id = policy?.Id.ToString() ?? string.Empty,
                    name = policy?.Name ?? name ?? string.Empty,
                    description = ProseText.ToDocument(policy?.Description) ?? string.Empty,
                    classId = policy?.ClassId.ToString() ?? string.Empty,
                    state = policy?.State == ApprovalPolicyState.Disabled ? "disabled" : "active",
                    accessModifier = (policy?.AccessModifier ?? WorkspaceAccessModifier.Private).ToString().ToLowerInvariant(),
                    flow = ApprovalBlocks.ToTree(policy?.Steps ?? steps),
                    allowSelfApproval = policy?.AllowSelfApproval ?? false,
                    requestStatusId = policy?.RequestStatusId?.ToString() ?? string.Empty,
                    approvedStatusId = policy?.ApprovedStatusId?.ToString() ?? string.Empty,
                    rejectedStatusId = policy?.RejectedStatusId?.ToString() ?? string.Empty,
                    decisiveFieldIds = string.Join(";", policy?.DecisiveFieldIds ?? [])
                }
            };
        }

        /// <summary>
        /// The body of a policy written through the page or a client. The values are strings,
        /// except for the switch, which the wizard sends as a boolean and a posted form as text.
        /// </summary>
        internal sealed class PolicyPayload
        {
            /// <summary>Gets or sets the id of the policy to change, or empty for a new one.</summary>
            public string Id { get; set; }

            /// <summary>Gets or sets the name.</summary>
            public string Name { get; set; }

            /// <summary>Gets or sets the description.</summary>
            public string Description { get; set; }

            /// <summary>Gets or sets the class.</summary>
            public string ClassId { get; set; }

            /// <summary>Gets or sets the steps, one per line.</summary>
            public string Steps { get; set; }

            /// <summary>Gets or sets the steps as the tree of the graphical editor, in place of the text.</summary>
            public string Flow { get; set; }

            /// <summary>Gets or sets the state, <c>active</c> or <c>disabled</c>.</summary>
            public string State { get; set; }

            /// <summary>Gets or sets how far the policy is inherited (<c>private</c>, <c>protected</c>, <c>internal</c>, <c>public</c>); left out it stays.</summary>
            public string AccessModifier { get; set; }

            /// <summary>Gets or sets whether the requester may decide too, as a boolean or as text (<see cref="IsTrue"/>).</summary>
            public JsonElement? AllowSelfApproval { get; set; }

            /// <summary>Gets or sets the state whose reaching requests the approval.</summary>
            public string RequestStatusId { get; set; }

            /// <summary>Gets or sets the state an approved object moves to.</summary>
            public string ApprovedStatusId { get; set; }

            /// <summary>Gets or sets the state a rejected object moves to.</summary>
            public string RejectedStatusId { get; set; }

            /// <summary>Gets or sets the fields whose change requests the approval again, separated by semicolons; left out they stay.</summary>
            public string DecisiveFieldIds { get; set; }
        }
    }
}
