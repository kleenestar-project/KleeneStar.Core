namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// What a slice knows about one of its rows beyond the object itself - when it was shared,
    /// whether it is new to the reader - and adds to its row of
    /// <see cref="WebRestApi.RestApiLandingScopeTable"/>.
    /// </summary>
    /// <remarks>
    /// The object says what it is; the slice says why it is on the reader's list. A shared
    /// document carries the moment it was handed over, which is what the reader recognises it
    /// by, and a badge when that happened recently or when it has moved since.
    /// </remarks>
    /// <param name="Meta">The text of the slice's own column (already translated), or <see langword="null"/>.</param>
    /// <param name="Badge">The resource key of the badge at the end of the row, or <see langword="null"/>.</param>
    /// <param name="Tone">The tone of the badge (<c>primary</c>, <c>info</c>, ...).</param>
    /// <param name="Summary">The resource key of the summary part that counts rows with this badge (a pattern taking the count), or <see langword="null"/>.</param>
    public sealed record LandingScopeNote(string Meta, string Badge = null, string Tone = "primary", string Summary = null);
}
