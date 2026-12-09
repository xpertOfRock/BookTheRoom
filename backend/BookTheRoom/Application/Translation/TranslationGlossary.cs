using System.Text.RegularExpressions;

namespace Application.Translation
{
    /// <summary>
    /// Rewrites English hotel jargon the offline model doesn't know into plain words it translates well.
    /// Without it "A king-size bed" became "Постільна" and "two queen beds" became "два королеви ліжка".
    /// Bump <see cref="Version"/> after changing the rules: it is part of the cache key, so old translations are not reused.
    /// </summary>
    public static class TranslationGlossary
    {
        public const int Version = 2;

        private static readonly (Regex Pattern, string Replacement)[] English =
        [
            // No \b at the end: some descriptions have typos like "2 twin bedsand1 queen bed".
            (Rule(@"\b(?:super[- ]?)?king(?:[- ]?size[d]?)?[- ]bed(s?)(?!room)"), "large double bed$1"),
            (Rule(@"\b(?:queen|full)(?:[- ]?size[d]?)?[- ]bed(s?)(?!room)"), "double bed$1"),
            (Rule(@"\btwin[- ]bed(s?)(?!room)"), "single bed$1"),
        ];

        public static string Prepare(string text, string sourceLanguage)
        {
            if (sourceLanguage != SiteLanguages.English) return text;

            foreach (var (pattern, replacement) in English)
                text = pattern.Replace(text, match => KeepCapital(match.Value, match.Result(replacement)));

            return text;
        }

        private static Regex Rule(string pattern) =>
            new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // "King-size bed" at the start of a sentence stays capitalised: "Large double bed".
        private static string KeepCapital(string original, string replacement) =>
            char.IsUpper(original[0]) ? char.ToUpperInvariant(replacement[0]) + replacement[1..] : replacement;
    }
}
