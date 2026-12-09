using System.Text;

namespace Application.Files
{
    public enum ChatFileKind { Image, Pdf, Text }

    public sealed record ChatFileType(string ContentType, ChatFileKind Kind, string Extension);

    /// <summary>
    /// What a chat attachment really is, judged by its first bytes ("magic numbers"). The name and the type the
    /// browser sends are chosen by the sender, so they can't be trusted: a script renamed to contract.pdf is refused.
    /// </summary>
    public static class ChatFiles
    {
        public const int MaxFileNameLength = 100;

        private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        public static ChatFileType? Detect(ReadOnlySpan<byte> data)
        {
            if (data.IsEmpty) return null;

            if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return new("image/jpeg", ChatFileKind.Image, ".jpg");
            if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return new("image/png", ChatFileKind.Image, ".png");
            if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
                return new("image/webp", ChatFileKind.Image, ".webp");
            if (data.StartsWith("%PDF-"u8)) return new("application/pdf", ChatFileKind.Pdf, ".pdf");

            return IsPlainText(data) ? new("text/plain; charset=utf-8", ChatFileKind.Text, ".txt") : null;
        }

        /// <summary>
        /// The name shown in the chat and used for the download: no folders, no control or reserved characters,
        /// and the extension of the real type, so a downloaded file opens with the right program.
        /// </summary>
        public static string CleanFileName(string? name, ChatFileType type)
        {
            var baseName = (name ?? string.Empty).Split('/', '\\')[^1];
            baseName = new string(baseName.Where(c => !char.IsControl(c) && !"\"<>:|?*".Contains(c)).ToArray()).Trim().Trim('.');

            var dot = baseName.LastIndexOf('.');
            if (dot > 0 && baseName[dot..].Equals(type.Extension, StringComparison.OrdinalIgnoreCase)) baseName = baseName[..dot];
            if (type.Extension == ".jpg" && baseName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)) baseName = baseName[..^5];

            if (baseName.Length == 0) baseName = "file";
            if (baseName.Length > MaxFileNameLength - type.Extension.Length) baseName = baseName[..(MaxFileNameLength - type.Extension.Length)];

            return baseName + type.Extension;
        }

        // Valid UTF-8 (an optional BOM included) without NUL bytes: binary files almost always have zeros.
        private static bool IsPlainText(ReadOnlySpan<byte> data)
        {
            if (data.Contains((byte)0)) return false;
            try
            {
                StrictUtf8.GetCharCount(data);
                return true;
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
        }
    }
}
