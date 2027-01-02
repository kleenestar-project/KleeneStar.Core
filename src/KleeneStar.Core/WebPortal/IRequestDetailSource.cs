using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebIcon;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// Tells a requester in the customer portal what belongs to their request, such as the device
    /// that was handed out for it.
    /// </summary>
    /// <remarks>
    /// Every <c>public sealed</c> class with a public parameterless constructor is found by itself.
    /// A source answers on behalf of the request and not of the reader, who mostly may not open the
    /// objects it reads: it returns only what the people of the request are meant to know. The
    /// portal asks for the requester, for whom the request is shared with and for the service team.
    /// </remarks>
    public interface IRequestDetailSource
    {
        /// <summary>
        /// Gets the unique key.
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Gets the place among the sources.
        /// </summary>
        int Order => 100;

        /// <summary>
        /// Returns what is known about a request.
        /// </summary>
        /// <param name="request">The object behind the request.</param>
        /// <returns>The sections; empty when the source has nothing to say.</returns>
        IEnumerable<RequestDetailSection> Read(ObjectEntity request);
    }

    /// <summary>
    /// One section beside a request.
    /// </summary>
    /// <param name="Title">The heading, a text or the key of one.</param>
    /// <param name="Icon">The icon, or <see langword="null"/>.</param>
    /// <param name="Entries">What is listed, each with its details.</param>
    public sealed record RequestDetailSection(string Title, IIcon Icon, IReadOnlyList<IReadOnlyList<RequestDetail>> Entries);

    /// <summary>
    /// One line of a section.
    /// </summary>
    /// <param name="Label">What it is, a text or the key of one.</param>
    /// <param name="Value">The value as it is shown, or <see langword="null"/>.</param>
    /// <param name="Moment">A day in UTC that is shown in the format of the reader instead, or
    /// <see langword="null"/>.</param>
    public sealed record RequestDetail(string Label, string Value, DateTime? Moment = null);
}
