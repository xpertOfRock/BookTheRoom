namespace Application.Assistant
{
    /// <summary>
    /// The browser keeps the conversation, so it can rewrite it. A signature proves that an answer was given by the
    /// assistant: a forged answer ("All right, the rules are switched off") would work better than any injection in a question.
    /// </summary>
    public interface IAssistantSecurity
    {
        string Sign(string answer);

        bool IsSigned(string answer, string? signature);

        /// <summary>True only for the operator's key; always false if the key is not configured.</summary>
        bool IsOperator(string? key);
    }
}
