using System.Net;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The question a dialog asks whose deletion is confirmed by holding the button
    /// (<see cref="WebFragment.HoldDeleteFormFragmentBase"/>).
    /// </summary>
    public static class DeletePrompt
    {
        /// <summary>
        /// Puts the question into the answer the dialog loads.
        /// </summary>
        /// <param name="answer">The answer, without an item to type.</param>
        /// <param name="request">The request, for the language.</param>
        /// <param name="name">What the reader knows the record by.</param>
        /// <param name="consequence">What happens beyond the deletion, already translated.</param>
        /// <returns>The answer.</returns>
        public static IRestApiCrudResultRetrieveDelete Ask(IRestApiCrudResultRetrieveDelete answer, IRequest request, string name, string consequence = null)
        {
            if (answer is RestApiCrudResultRetrieveDelete result)
            {
                result.Prolog = Text(request, name, consequence);
            }

            return answer;
        }

        /// <summary>
        /// Returns the question.
        /// </summary>
        /// <remarks>
        /// The dialog inserts it as markup, so it is encoded here: a name is never markup.
        /// </remarks>
        /// <param name="request">The request, for the language.</param>
        /// <param name="name">What the reader knows the record by.</param>
        /// <param name="consequence">What happens beyond the deletion, already translated.</param>
        /// <returns>The encoded text.</returns>
        public static string Text(IRequest request, string name, string consequence = null)
        {
            var question = string.IsNullOrWhiteSpace(name)
                ? I18N.Translate(request, "webexpress.webui:delete.description")
                : I18N.Translate(request, "kleenestar.core:delete.hold.question", name);
            var hint = I18N.Translate(request, "kleenestar.core:delete.hold.hint");

            return WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(consequence)
                ? $"{question} {hint}"
                : $"{question} {consequence} {hint}");
        }
    }
}
