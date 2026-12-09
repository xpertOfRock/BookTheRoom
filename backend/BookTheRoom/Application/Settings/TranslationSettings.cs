namespace Application.Settings
{
    /// <summary>"Translation" configuration section: a self-hosted LibreTranslate (see docker-compose).</summary>
    public class TranslationSettings
    {
        /// <summary>Empty switches the translation off: the site shows the texts as they were written.</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Only for a LibreTranslate started with API keys; ours runs without.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>A long description on a CPU takes seconds; the first request after a start also loads the models.</summary>
        public int TimeoutSeconds { get; set; } = 60;

        /// <summary>Translations are stored by a hash of the source text, so they never become stale: only unused ones expire.</summary>
        public int CacheDays { get; set; } = 30;

        /// <summary>Texts translated at the same time; the rest wait, so a busy page can't overload the translator.</summary>
        public int MaxConcurrentRequests { get; set; } = 2;

        /// <summary>
        /// Detection confidence (0–100) below which the language counts as unknown and the text is shown as written.
        /// Real text scores 90–100; keyboard mashing like "sfsdf" scores 0 and was "translated" into a random word.
        /// </summary>
        public double MinDetectionConfidence { get; set; } = 30;
    }
}
