using System;

namespace KleeneStar.Core.WebAttribute
{
    /// <summary>
    /// Names the scope a personal access token needs to write through an endpoint: every method
    /// but the reading ones counts as a write.
    /// </summary>
    /// <remarks>
    /// An endpoint without the mark is closed to the writes of every token, whatever its scopes;
    /// a sign-in is not concerned. So it is left out on purpose where no scope covers what the
    /// endpoint changes (structure, accounts, permissions, configuration, how somebody arranges a
    /// view) and where a token must never act (passwords, second factors, the tokens themselves).
    /// The framework reads the attributes of the class itself, not those of its base classes: the
    /// mark belongs on the sealed endpoint.
    /// </remarks>
    /// <param name="scope">The scope, one of the constants of
    /// <see cref="Model.Entities.AccessTokenScope"/>.</param>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class WriteScopeAttribute(string scope) : Attribute
    {
        /// <summary>
        /// Gets the scope a token needs.
        /// </summary>
        public string Scope { get; } = scope;
    }
}
