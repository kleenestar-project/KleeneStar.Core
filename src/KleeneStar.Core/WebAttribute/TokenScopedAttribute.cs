using System;

namespace KleeneStar.Core.WebAttribute
{
    /// <summary>
    /// Marks an endpoint that judges the scopes of a personal access token itself, for every
    /// operation it offers.
    /// </summary>
    /// <remarks>
    /// The HTTP method says nothing about such an endpoint: a protocol that sends every message
    /// as <c>POST</c> reads with it, too. Without the mark a token without a write scope is
    /// refused for every method but the reading ones; with it, the endpoint has to ask
    /// <see cref="WebManager.IAccessTokenManager.GetCurrentToken"/> before it changes anything.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TokenScopedAttribute : Attribute
    {
    }
}
