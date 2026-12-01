using CloudinaryDotNet.Actions;

namespace Application.Interfaces
{
    public interface IPhotoService
    {
        Task<ImageUploadResult> AddPhotoAsync(string fileName, Stream stream);
        Task<DeletionResult> DeletePhotoAsync(string publicId);

        // Best-effort cleanup of images that are no longer referenced (called after a DB commit).
        // Failures are logged, not thrown: the data change has already succeeded.
        Task DeletePhotosAsync(IEnumerable<string>? publicUrls);
    }
}
