using System.Security.Cryptography;
using System.Text;
using Application.Exceptions;
using Application.Settings;
using Microsoft.Extensions.Options;

namespace Application.Translation
{
    /// <param name="Text">The translation, or the original if it is already in the requested language.</param>
    /// <param name="SourceLanguage">The detected language of the original; null if it couldn't be told.</param>
    public sealed record TextTranslation(string Text, string? SourceLanguage, bool IsTranslated);

    public interface ITranslationService
    {
        bool IsAvailable { get; }

        /// <summary>Throws TranslationUnavailableException if the translator is off or fails.</summary>
        Task<TextTranslation> TranslateAsync(string text, string language, CancellationToken token = default);
    }

    /// <summary>
    /// Texts from the database (descriptions written by admins and hosts) in the site's language.
    /// Every result is cached by a hash of the source text: an edited description gets a new key and is translated again,
    /// so a translation can't be outdated and needs no invalidation.
    /// </summary>
    public class TranslationService(ITextTranslator translator, ICacheService cache, IOptions<TranslationSettings> options) : ITranslationService
    {
        // Static: one limit for the whole API, whichever scope the service was created in.
        private static SemaphoreSlim? _gate;

        private readonly TranslationSettings _settings = options.Value;

        public bool IsAvailable => translator.IsConfigured;

        public async Task<TextTranslation> TranslateAsync(string text, string language, CancellationToken token = default)
        {
            if (!SiteLanguages.IsSupported(language)) throw new ArgumentException($"Unsupported language '{language}'.", nameof(language));
            if (string.IsNullOrWhiteSpace(text)) return new TextTranslation(text, null, false);
            if (!translator.IsConfigured) throw new TranslationUnavailableException("The translator is switched off.");

            var key = Key(text, language);
            var cached = await cache.GetAsync<TextTranslation>(key, token);
            if (cached is not null) return cached;

            var gate = LazyInitializer.EnsureInitialized(ref _gate, () => new SemaphoreSlim(Math.Max(1, _settings.MaxConcurrentRequests)));
            await gate.WaitAsync(token);
            try
            {
                // Several guests may have opened the same page: the first one has translated it while the others waited.
                cached = await cache.GetAsync<TextTranslation>(key, token);
                if (cached is not null) return cached;

                var source = await translator.DetectAsync(text, token);
                var result = source is null || source == language || !SiteLanguages.IsSupported(source)
                    ? new TextTranslation(text, source, false)
                    : new TextTranslation(await translator.TranslateAsync(TranslationGlossary.Prepare(text, source), source, language, token), source, true);

                await cache.SetAsync(key, result, TimeSpan.FromDays(_settings.CacheDays), token);
                return result;
            }
            finally
            {
                gate.Release();
            }
        }

        public static string Key(string text, string language) =>
            $"translation:v{TranslationGlossary.Version}:{language}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
    }
}
