using KleeneStar.Core.WebManager;
using System;
using System.Globalization;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Tells the caller in words how an operation on a second factor ended. The sign-in, the
    /// profile and the account administration share it.
    /// </summary>
    public static class SecondFactorAnswer
    {
        /// <summary>
        /// Returns the text of an outcome.
        /// </summary>
        /// <param name="request">The request, for the language.</param>
        /// <param name="result">The result.</param>
        /// <returns>The translated text.</returns>
        public static string Describe(IRequest request, SecondFactorResult result)
        {
            if (result?.Outcome == SecondFactorOutcome.Locked)
            {
                var minutes = result.LockedUntil is { } until
                    ? Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes))
                    : 1;

                return I18N.Translate(request, "kleenestar.core:secondfactor.locked", minutes.ToString(CultureInfo.InvariantCulture));
            }

            return I18N.Translate(request, result?.Outcome switch
            {
                SecondFactorOutcome.WrongCode => "kleenestar.core:secondfactor.wrongcode",
                SecondFactorOutcome.Required => "kleenestar.core:secondfactor.required",
                SecondFactorOutcome.Superseded => "kleenestar.core:secondfactor.superseded",
                SecondFactorOutcome.NotSetUp => "kleenestar.core:secondfactor.notsetup",
                _ => "kleenestar.core:secondfactor.notapplicable"
            });
        }
    }
}
