using WebExpress.WebCore.WebParameter;

namespace KleeneStar.Core.WebParameter
{
    /// <summary>
    /// Represents a parameter that specifies the key of an <see cref="WebApproval.ApprovalTemplate"/>.
    /// </summary>
    public sealed class ApprovalTemplateParameter : IParameterStatic
    {
        /// <summary>
        /// Gets the key that uniquely identifies the parameter in configuration or
        /// settings contexts.
        /// </summary>
        public static string Key => "approvaltemplate";

        /// <summary>
        /// Gets or sets the scope of the parameter.
        /// </summary>
        public ParameterScope Scope { get; set; }

        /// <summary>
        /// Gets or sets the value of the parameter.
        /// </summary>
        public string Value { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ApprovalTemplateParameter()
        {
        }

        /// <summary>
        /// Initializes a new instance of the class with a specified string value.
        /// </summary>
        /// <param name="value">The value of the parameter.</param>
        public ApprovalTemplateParameter(string value)
        {
            Value = value;
        }

        /// <summary>
        /// Retrieves the unique key associated with the current instance.
        /// </summary>
        /// <returns>The unique key.</returns>
        public string GetKey()
        {
            return Key;
        }
    }
}
