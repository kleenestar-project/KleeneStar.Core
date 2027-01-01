using WebExpress.WebCore.WebHtml;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Keeps the element ids of a form part that is rendered by a request of its own apart from
    /// those of the form it is inserted into.
    /// </summary>
    /// <remarks>
    /// WebExpress counts the ids of controls without one of their own from the start of every
    /// request. A wizard step that is fetched later therefore begins with the very ids the page
    /// already handed out, and a label (<c>for</c>) or a description (<c>aria-describedby</c>)
    /// of the step is resolved to a field of another step: a screen reader then announces the
    /// field without its label. The part starts counting in a range of its own instead, the
    /// same one every time, because a step that is loaded again replaces itself.
    /// </remarks>
    public static class FormPartIds
    {
        /// <summary>
        /// The number of ids of a range, far above the fields of a form.
        /// </summary>
        public const int RangeSize = 4096;

        /// <summary>
        /// Moves the count of the current request to the range of a part. Called before the
        /// first control of the part is created.
        /// </summary>
        /// <param name="part">The number of the part within its form, starting at one; the page
        /// itself is zero.</param>
        public static void Begin(int part)
        {
            for (var i = 0; i < part * RangeSize; i++)
            {
                DeterministicId.Create();
            }
        }
    }
}
