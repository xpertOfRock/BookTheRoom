namespace Application.Exceptions
{
    // The translator is switched off, not started yet or failed. The site then shows the original text.
    public class TranslationUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
