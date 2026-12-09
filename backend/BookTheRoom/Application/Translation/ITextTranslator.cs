namespace Application.Translation
{
    /// <summary>The machine translator. Everything that depends on the provider is behind this interface.</summary>
    public interface ITextTranslator
    {
        bool IsConfigured { get; }

        /// <summary>Two-letter code of the text's language, or null if it can't be told.</summary>
        Task<string?> DetectAsync(string text, CancellationToken token = default);

        /// <summary>Throws TranslationUnavailableException if the translator can't answer.</summary>
        Task<string> TranslateAsync(string text, string from, string to, CancellationToken token = default);
    }
}
