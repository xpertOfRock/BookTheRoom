using System.Globalization;
using Application.Files;
using Application.Settings;
using Infrastructure.Files.Extensions;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace Infrastructure.Files
{
    /// <summary>
    /// Files attached to chat messages. The type is found from the bytes, not from the name or the browser's word;
    /// photos are decoded completely (a renamed or damaged file is refused), freed from private metadata and
    /// compressed without visible loss. Documents (pdf, txt) are kept byte for byte: a contract must stay as signed.
    /// Images are handled with SkiaSharp (MIT): ImageSharp 3.1 has known vulnerabilities and 3.2+ needs a Six Labors license key.
    /// </summary>
    public class ChatFileProcessor(IOptions<ChatAttachmentSettings> options) : IChatFileProcessor
    {
        private readonly ChatAttachmentSettings _settings = options.Value;

        public Task<FileProcessingResult> ProcessAsync(string? fileName, byte[] data, CancellationToken token = default)
        {
            var type = ChatFiles.Detect(data);
            if (type is null)
                return Done(FileProcessingResult.Failure($"“{ShownName(fileName)}”: only JPEG, PNG and WebP photos, PDF documents and UTF-8 text files can be attached."));

            var limit = _settings.MaxBytes(type.Kind);
            if (data.LongLength > limit)
                return Done(FileProcessingResult.Failure($"“{ShownName(fileName)}” is too large: the limit for this type is {Megabytes(limit)} MB."));

            var name = ChatFiles.CleanFileName(fileName, type);

            if (type.Kind != ChatFileKind.Image)
                return Done(FileProcessingResult.Success(new ProcessedChatFile(name, type.ContentType, data)));

            return Done(CompressImage(name, type, data));
        }

        private FileProcessingResult CompressImage(string name, ChatFileType type, byte[] data)
        {
            var damaged = FileProcessingResult.Failure($"“{name}” is damaged and can't be opened as an image.");

            using var codec = SKCodec.Create(new SKMemoryStream(data));
            if (codec is null) return damaged;

            // The header first: the size is known before a single pixel is unpacked.
            if ((long)codec.Info.Width * codec.Info.Height > _settings.MaxImagePixels)
                return FileProcessingResult.Failure($"“{name}” has too many pixels ({codec.Info.Width}×{codec.Info.Height}).");

            if (!SameFormat(codec.EncodedFormat, type.ContentType))
                return FileProcessingResult.Failure($"“{name}” is not a valid {type.Extension.TrimStart('.').ToUpperInvariant()} image.");

            // Unpremultiplied RGBA keeps transparent PNG pixels exactly as they were.
            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888,
                codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Unpremul, codec.Info.ColorSpace);
            using var decoded = new SKBitmap(info);
            if (codec.GetPixels(info, decoded.GetPixels()) != SKCodecResult.Success) return damaged;

            var upright = decoded.ApplyOrigin(codec.EncodedOrigin);
            try
            {
                var compressed = upright.Compress(type.ContentType, _settings.ImageQuality);
                return FileProcessingResult.Success(new ProcessedChatFile(name, type.ContentType, compressed));
            }
            catch (NotSupportedException)
            {
                return damaged;
            }
            finally
            {
                if (!ReferenceEquals(upright, decoded)) upright.Dispose();
            }
        }

        private static bool SameFormat(SKEncodedImageFormat format, string contentType) => (format, contentType) switch
        {
            (SKEncodedImageFormat.Jpeg, "image/jpeg") => true,
            (SKEncodedImageFormat.Png, "image/png") => true,
            (SKEncodedImageFormat.Webp, "image/webp") => true,
            _ => false
        };

        private static Task<FileProcessingResult> Done(FileProcessingResult result) => Task.FromResult(result);

        private static string ShownName(string? fileName) =>
            string.IsNullOrWhiteSpace(fileName) ? "file" : fileName.Split('/', '\\')[^1];

        private static string Megabytes(long bytes) =>
            (bytes / 1024d / 1024d).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
