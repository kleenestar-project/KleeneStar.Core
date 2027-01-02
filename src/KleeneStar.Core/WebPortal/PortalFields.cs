using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The inputs the portal's forms share: editor, icon and the fields a service request
    /// asks for.
    /// </summary>
    public static class PortalFields
    {
        /// <summary>
        /// Creates an editor for a description.
        /// </summary>
        /// <param name="id">The identifier of the control.</param>
        /// <param name="name">The name of the value.</param>
        /// <param name="label">The label.</param>
        /// <param name="required">Whether a value is required.</param>
        /// <returns>The input.</returns>
        public static ControlFormItemInputText Editor(string id, string name, string label, bool required = false)
        {
            return new ControlFormItemInputText(id)
            {
                Name = _ => name,
                Label = _ => label,
                Format = _ => TypeEditTextFormat.Wysiwyg,
                Required = _ => required
            };
        }

        /// <summary>
        /// Creates the choice between active and archived, with the icon and colour a state
        /// carries everywhere in KleeneStar.
        /// </summary>
        /// <param name="id">The identifier of the control.</param>
        /// <param name="active">Whether the record is active.</param>
        /// <returns>The selection, named <c>active</c>.</returns>
        public static PresetInputSelection State(string id, bool active)
        {
            var selection = new PresetInputSelection(id, active ? "active" : "archived")
            {
                Name = _ => "active",
                Label = _ => "kleenestar.core:servicerequest.state",
                Required = _ => true,
                StickySelection = _ => true
            };

            selection.Add
            (
                StateItem("active", TypeColorSelection.Success),
                StateItem("archived", TypeColorSelection.Danger)
            );

            return selection;
        }

        private static ControlFormItemInputSelectionItem StateItem(string state, TypeColorSelection color)
        {
            return new ControlFormItemInputSelectionItem(state)
            {
                Text = x => I18N.Translate(x, "kleenestar.core:servicerequest.state." + state),
                Icon = _ => ChoiceIcon.State(state),
                Color = _ => color
            };
        }

        /// <summary>
        /// Creates the upload of an icon.
        /// </summary>
        /// <param name="id">The identifier of the control.</param>
        /// <returns>The input, named <c>icon</c>.</returns>
        public static ControlFormItemInputAvatar Icon(string id)
        {
            return new ControlFormItemInputAvatar(id)
            {
                Name = _ => "icon",
                Label = _ => "kleenestar.core:serviceportal.icon"
            };
        }

        /// <summary>
        /// Creates the input of a field under a name of the form's choice.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="value">The value it starts with, or null.</param>
        /// <param name="workspaceId">The workspace of the request type.</param>
        /// <param name="name">The name of the value; null keeps the field's name.</param>
        /// <param name="required">Whether a value is required.</param>
        /// <param name="references">The address of the service that offers the objects of a
        /// reference field, or null for the one of the core, which answers who may read them.</param>
        /// <returns>The input.</returns>
        public static IControlFormItem Field(Field field, string value, Guid? workspaceId, string name = null, bool required = false, Func<IUri> references = null)
        {
            var input = field.FieldType == FieldType.Reference && references is not null
                ? new ObjectReferenceInput(field, workspaceId, references)
                : ObjectFieldSheet.CreateDialogInput(field, value, workspaceId);
            var type = input.GetType();

            type.GetProperty("Required")?.SetValue(input, (Func<IRenderControlContext, bool>)(_ => required));

            if (name is not null)
            {
                type.GetProperty("Name")?.SetValue(input, (Func<IRenderControlContext, string>)(_ => name));
            }

            return input as IControlFormItem;
        }

        /// <summary>
        /// Turns a posted value into text: lists are joined, switches become true or false.
        /// </summary>
        /// <param name="value">The posted value.</param>
        /// <returns>The text, or null.</returns>
        public static string Text(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Array => string.Join(";", value.EnumerateArray().Select(Text)),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => value.GetRawText()
            };
        }
    }
}
