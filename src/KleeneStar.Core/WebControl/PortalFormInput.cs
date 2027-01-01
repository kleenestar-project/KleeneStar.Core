using KleeneStar.Model.Entities;
using System;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The slim form editor of a service request as an input of its dialog.
    /// </summary>
    public sealed class PortalFormInput : ControlFormItemInput<ControlFormInputValueString>
    {
        /// <summary>
        /// Gets or sets the address that answers the fields of a request type.
        /// </summary>
        public string Endpoint { get; set; }

        /// <summary>
        /// Gets or sets the service request whose settings are edited; null for a new one.
        /// </summary>
        public Guid? ServiceRequestId { get; set; }

        /// <summary>
        /// Gets or sets the request type chosen at first.
        /// </summary>
        public Guid ClassId { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public PortalFormInput(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Renders the host the script builds the editor in.
        /// </summary>
        /// <param name="renderContext">The context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The host element.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            string T(string key) => I18N.Translate(renderContext, "kleenestar.core:servicerequest." + key);

            var labels = new
            {
                title = T("name.title"),
                details = T("details"),
                priority = T("priority"),
                add = T("fields.add"),
                empty = T("fields.empty"),
                value = T("fields.value"),
                up = T("fields.up"),
                down = T("fields.down"),
                remove = T("fields.remove"),
                yes = T("fields.yes"),
                no = T("fields.no"),
                modes = new
                {
                    hidden = T("mode." + PortalFieldSetting.Hidden),
                    @readonly = T("mode." + PortalFieldSetting.ReadOnly),
                    optional = T("mode." + PortalFieldSetting.Optional),
                    required = T("mode." + PortalFieldSetting.Required)
                }
            };

            var host = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-kleenestar-portal-form", Classes)
            };

            return host
                .AddUserAttribute("name", Name?.Invoke(renderContext))
                .AddUserAttribute("data-endpoint", Endpoint)
                .AddUserAttribute("data-service-request", ServiceRequestId?.ToString())
                .AddUserAttribute("data-class-id", ClassId.ToString())
                .AddUserAttribute("data-labels", JsonSerializer.Serialize(labels));
        }

        /// <summary>
        /// Wraps the posted value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="renderContext">The context.</param>
        /// <returns>The form value.</returns>
        protected override ControlFormInputValueString CreateValue(string value, IRenderControlFormContext renderContext)
        {
            return new ControlFormInputValueString(value);
        }
    }
}
