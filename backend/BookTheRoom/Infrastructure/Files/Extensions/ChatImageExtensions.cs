using SkiaSharp;

namespace Infrastructure.Files.Extensions
{
    internal static class ChatImageExtensions
    {
        /// <summary>
        /// Turns the picture the way the camera was held (the EXIF orientation), so it still looks right after the
        /// metadata is dropped. Returns the same bitmap if it is already upright.
        /// </summary>
        internal static SKBitmap ApplyOrigin(this SKBitmap source, SKEncodedOrigin origin)
        {
            if (origin == SKEncodedOrigin.TopLeft) return source;

            float w = source.Width, h = source.Height;
            var sideways = origin >= SKEncodedOrigin.LeftTop;

            // x' = scaleX·x + skewX·y + transX,  y' = skewY·x + scaleY·y + transY
            var matrix = origin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),     // mirrored
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1), // upside down
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),   // mirrored upside down
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),       // transposed
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),     // turned right
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1), // transverse
                SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),   // turned left
                _ => SKMatrix.Identity
            };

            var info = new SKImageInfo(sideways ? source.Height : source.Width, sideways ? source.Width : source.Height,
                source.ColorType, source.AlphaType, source.ColorSpace);
            var result = new SKBitmap(info);
            using var canvas = new SKCanvas(result);
            canvas.SetMatrix(matrix);
            canvas.DrawBitmap(source, 0, 0);
            return result;
        }

        /// <summary>
        /// Encodes again in the same format: JPEG/WebP with the given quality, PNG without loss and with the best
        /// compression. Only pixels are written, so EXIF, GPS, XMP and comments of the original are left behind.
        /// </summary>
        internal static byte[] Compress(this SKBitmap bitmap, string contentType, int quality)
        {
            using var pixmap = bitmap.PeekPixels();
            using var encoded = contentType switch
            {
                "image/jpeg" => pixmap.Encode(new SKJpegEncoderOptions(quality, SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore)),
                "image/png" => pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.AllFilters, zLibLevel: 9)),
                "image/webp" => pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, quality)),
                _ => throw new NotSupportedException($"No encoder for {contentType}.")
            };

            return encoded?.ToArray() ?? throw new NotSupportedException($"The image couldn't be encoded as {contentType}.");
        }
    }
}
