using WebExpress.WebCore.WebParameter;

namespace KleeneStar.Core.WebParameter
{
    /// <summary>
    /// The identifier of a organization in a route.
    /// </summary>
    public sealed class OrganizationIdParameter : IParameterStatic
    {
        /// <summary>Gets the key of the parameter.</summary>
        public static string Key => "organizationid";

        /// <summary>Gets or sets the scope.</summary>
        public ParameterScope Scope { get; set; }

        /// <summary>Gets or sets the value.</summary>
        public string Value { get; set; }

        /// <summary>Initializes a new instance of the class.</summary>
        public OrganizationIdParameter()
        {
        }

        /// <summary>Initializes a new instance of the class.</summary>
        /// <param name="id">The identifier.</param>
        public OrganizationIdParameter(System.Guid id)
        {
            Value = id.ToString();
        }

        /// <summary>Returns the key.</summary>
        /// <returns>The key.</returns>
        public string GetKey()
        {
            return Key;
        }
    }
}
