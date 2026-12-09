namespace Application.Interfaces
{
    /// <summary>A file ready to be stored: checked, cleaned and (for photos) compressed.</summary>
    public sealed record ProcessedChatFile(string FileName, string ContentType, byte[] Data);

    /// <param name="Message">Why the file was refused; shown to the sender.</param>
    public sealed record FileProcessingResult(ProcessedChatFile? File, bool IsSuccess, string Message)
    {
        public static FileProcessingResult Success(ProcessedChatFile file) => new(file, true, "Success.");
        public static FileProcessingResult Failure(string message) => new(null, false, message);
    }

    /// <summary>Checks a file attached to a chat message and prepares it for storing.</summary>
    public interface IChatFileProcessor
    {
        Task<FileProcessingResult> ProcessAsync(string? fileName, byte[] data, CancellationToken token = default);
    }
}
