namespace Application.Translation
{
    /// <summary>The languages the site is shown in. The first one is the default.</summary>
    public static class SiteLanguages
    {
        public const string English = "en";
        public const string Ukrainian = "uk";

        public static readonly string[] All = [English, Ukrainian];

        public static bool IsSupported(string? language) => language is not null && All.Contains(language);
    }
}
