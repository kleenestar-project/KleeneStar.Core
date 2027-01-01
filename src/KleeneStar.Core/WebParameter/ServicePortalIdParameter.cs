using WebExpress.WebCore.WebParameter;

namespace KleeneStar.Core.WebParameter
{
    /// <summary>
    /// The identifier of a portal in a route.
    /// </summary>
    public sealed class ServicePortalIdParameter : IParameterStatic
    {
        /// <summary>Gets the key of the parameter.</summary>
        public static string Key => "serviceportalid";

        /// <summary>Gets or sets the scope.</summary>
        public ParameterScope Scope { get; set; }

        /// <summary>Gets or sets the value.</summary>
        public string Value { get; set; }

        /// <summary>Initializes a new instance of the class.</summary>
        public ServicePortalIdParameter()
        {
        }

        /// <summary>Initializes a new instance of the class.</summary>
        /// <param name="id">The identifier.</param>
        public ServicePortalIdParameter(System.Guid id)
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
