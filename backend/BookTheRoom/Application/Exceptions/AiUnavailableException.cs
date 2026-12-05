namespace Application.Exceptions
{
    // The language model gave no usable answer: not configured, over the budget, overloaded or refused.
    // The message is shown to the user. Nothing else in the application depends on the model.
    public class AiUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
