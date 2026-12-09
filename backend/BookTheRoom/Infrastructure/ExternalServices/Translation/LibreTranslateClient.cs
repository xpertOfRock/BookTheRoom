using System.Net.Http.Json;
using System.Text.Json;
using JsonException = System.Text.Json.JsonException;
using System.Text.Json.Serialization;
using Application.Exceptions;
using Application.Settings;
using Application.Translation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.ExternalServices.Translation
{
    /// <summary>
    /// LibreTranslate (https://libretranslate.com): open source machine translation that runs in our own container,
    /// so the texts don't leave the server and there is no key or fee. API: POST /detect and POST /translate.
    /// </summary>
    public class LibreTranslateClient(HttpClient http, IOptions<TranslationSettings> options, ILogger<LibreTranslateClient> logger) : ITextTranslator
    {
        private readonly TranslationSettings _settings = options.Value;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Url);

        public async Task<string?> DetectAsync(string text, CancellationToken token = default)
        {
            var found = await PostAsync<List<Detection>>("detect", new Dictionary<string, string> { ["q"] = text }, token);

            // The best guess comes first. Only the loaded languages are guessed (LT_LOAD_ONLY in docker-compose).
            var best = found?.OrderByDescending(d => d.Confidence).FirstOrDefault();
            return best is null || best.Confidence < _settings.MinDetectionConfidence ? null : best.Language;
        }

        public async Task<string> TranslateAsync(string text, string from, string to, CancellationToken token = default)
        {
            var answer = await PostAsync<Translated>("translate",
                new Dictionary<string, string> { ["q"] = text, ["source"] = from, ["target"] = to, ["format"] = "text" }, token);

            return string.IsNullOrEmpty(answer?.TranslatedText)
                ? throw new TranslationUnavailableException("The translator returned an empty text.")
                : answer.TranslatedText;
        }

        private async Task<T?> PostAsync<T>(string path, Dictionary<string, string> body, CancellationToken token)
        {
            if (!IsConfigured) throw new TranslationUnavailableException("The translator is switched off.");
            if (!string.IsNullOrEmpty(_settings.ApiKey)) body["api_key"] = _settings.ApiKey;

            try
            {
                using var response = await http.PostAsJsonAsync($"{_settings.Url.TrimEnd('/')}/{path}", body, token);

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync(token);
                    logger.LogWarning("LibreTranslate /{Path} answered {Status}: {Error}", path, (int)response.StatusCode, error);
                    throw new TranslationUnavailableException($"The translator answered {(int)response.StatusCode}.");
                }

                return await response.Content.ReadFromJsonAsync<T>(cancellationToken: token);
            }
            // A TaskCanceledException without our token cancelled is the HttpClient timeout.
            catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is TaskCanceledException && !token.IsCancellationRequested))
            {
                // Not started yet (the models load for a while after "docker compose up"), stopped or too slow.
                logger.LogWarning(ex, "LibreTranslate /{Path} is not available", path);
                throw new TranslationUnavailableException("The translator is not available.", ex);
            }
        }

        private sealed record Detection(
            [property: JsonPropertyName("language")] string Language,
            [property: JsonPropertyName("confidence")] double Confidence);

        private sealed record Translated([property: JsonPropertyName("translatedText")] string? TranslatedText);
    }
}
