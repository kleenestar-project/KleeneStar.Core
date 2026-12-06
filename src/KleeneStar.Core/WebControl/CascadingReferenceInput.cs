using KleeneStar.Model.Entities;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Renders the field configuration editor or the object picker for a cascading reference.
    /// </summary>
    internal sealed class CascadingReferenceInput : ControlFormItemInputText
    {
        private const string TextPrefix = "kleenestar.core:field.referencelevels.";
        private readonly Field _field;
        private readonly string _configuration;

        /// <summary>
        /// Initializes the configuration editor with the current wizard answer.
        /// </summary>
        /// <param name="configuration">The draft or stored level configuration.</param>
        internal CascadingReferenceInput(string configuration)
        {
            _configuration = configuration;
            Name = _ => nameof(Field.ReferenceLevels);
        }

        /// <summary>
        /// Initializes an object picker from the effective field definition.
        /// </summary>
        /// <param name="field">The field defining the selectable levels.</param>
        internal CascadingReferenceInput(Field field)
        {
            _field = field;
            Name = _ => field.Name;
            Label = _ => field.DisplayName ?? field.Name;
            Help = _ => field.HelpText;
            Required = _ => field.Required;
        }

        /// <summary>
        /// Renders the editor host and its canonical form input.
        /// </summary>
        /// <param name="renderContext">The context containing the current form value.</param>
        /// <param name="visualTree">The visual tree used to render the control.</param>
        /// <returns>The host and its data for the client controller.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var host = new HtmlElementTextContentDiv
            {
                Id = Id,
                Class = _field is null ? "wx-kleenestar-reference-levels" : "wx-kleenestar-cascading-reference"
            };
            host.Add(new HtmlElementFieldInput
            {
                Name = Name?.Invoke(renderContext),
                Type = "hidden",
                Value = _field is null ? _configuration ?? "[]" : renderContext.GetValue<ControlFormInputValueString>(this)?.Text
            });

            if (_field is not null)
            {
                var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.References>()?
                    .Add(new UriQuery("field", _field.Id.ToString()));
                return host.AddUserAttribute("data-uri", uri?.ToString())
                    .AddUserAttribute("data-levels", JsonSerializer.Serialize(CascadingReference.Read(_field.ReferenceLevels)
                        .Select(level => new { name = level.Name, source = level.Source })))
                    .AddUserAttribute("data-reference-label", I18N.Translate(renderContext, TextPrefix + "reference"))
                    .AddUserAttribute("data-required", Required?.Invoke(renderContext) == true ? "true" : null)
                    .AddUserAttribute("data-disabled", Disabled?.Invoke(renderContext) == true ? "true" : null)
                    .AddUserAttribute("data-search-label", I18N.Translate(renderContext, TextPrefix + "search"))
                    .AddUserAttribute("data-select-label", I18N.Translate(renderContext, TextPrefix + "select"))
                    .AddUserAttribute("data-more-label", I18N.Translate(renderContext, TextPrefix + "more"))
                    .AddUserAttribute("data-unavailable-label", I18N.Translate(renderContext, TextPrefix + "unavailable"))
                    .AddUserAttribute("data-invalid-path", I18N.Translate(renderContext, TextPrefix + "path.invalid"))
                    .AddUserAttribute("data-load-error", I18N.Translate(renderContext, TextPrefix + "loaderror"));
            }

            return host.AddUserAttribute("data-name-label", I18N.Translate(renderContext, TextPrefix + "name"))
                .AddUserAttribute("data-filter-label", I18N.Translate(renderContext, TextPrefix + "filter"))
                .AddUserAttribute("data-source-label", I18N.Translate(renderContext, TextPrefix + "source"))
                .AddUserAttribute("data-children-label", I18N.Translate(renderContext, TextPrefix + "children"))
                .AddUserAttribute("data-derived-classes-label", I18N.Translate(renderContext, TextPrefix + "derivedclasses"))
                .AddUserAttribute("data-reference-label", I18N.Translate(renderContext, TextPrefix + "reference"))
                .AddUserAttribute("data-add-label", I18N.Translate(renderContext, TextPrefix + "add"))
                .AddUserAttribute("data-delete-label", I18N.Translate(renderContext, TextPrefix + "delete"));
        }
    }
}
