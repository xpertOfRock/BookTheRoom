using Application.Files;

namespace Application.Settings
{
    /// <summary>"ChatAttachments" configuration section: what guests and hosts may attach to chat messages.</summary>
    public class ChatAttachmentSettings
    {
        /// <summary>The upper bound for one upload request; the per-file limits below must fit into it.</summary>
        public const long MaxRequestBytes = 30 * 1024 * 1024;

        public int MaxFilesPerMessage { get; set; } = 5;

        /// <summary>JPEG, PNG and WebP photos, as uploaded (before compression).</summary>
        public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;

        /// <summary>PDF documents, e.g. a rental contract.</summary>
        public long MaxPdfBytes { get; set; } = 10 * 1024 * 1024;

        /// <summary>Plain UTF-8 text files.</summary>
        public long MaxTextBytes { get; set; } = 1024 * 1024;

        /// <summary>
        /// JPEG and WebP quality after compression (1–100). 85 looks the same as the original to the eye and makes
        /// phone photos several times smaller. PNG is compressed without loss.
        /// </summary>
        public int ImageQuality { get; set; } = 85;

        /// <summary>
        /// Width × height limit. The resolution is never reduced; this only refuses "decompression bombs":
        /// small files that unpack into gigabytes of pixels. 50 MP is more than any phone camera.
        /// </summary>
        public long MaxImagePixels { get; set; } = 50_000_000;

        public long MaxBytes(ChatFileKind kind) => kind switch
        {
            ChatFileKind.Image => MaxImageBytes,
            ChatFileKind.Pdf => MaxPdfBytes,
            ChatFileKind.Text => MaxTextBytes,
            _ => 0
        };
    }
}
