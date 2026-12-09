using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace Api.Extensions
{
    internal static class LocalizationExtensions
    {
        public static readonly string[] Languages = ["en", "uk"];

        /// <summary>
        /// The site sends its language as Accept-Language. Only the UI culture follows it: validation messages
        /// and the assistant's language. Numbers and dates are still parsed and written with the invariant culture.
        /// </summary>
        internal static IApplicationBuilder UseRequestLanguages(this IApplicationBuilder app)
        {
            var uiCultures = Languages.Select(l => new CultureInfo(l)).ToList();

            return app.UseRequestLocalization(new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture, uiCultures[0]),
                SupportedCultures = [CultureInfo.InvariantCulture],
                SupportedUICultures = uiCultures,
                // Only the header: no culture cookies or query parameters.
                RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()],
            });
        }
    }
}
