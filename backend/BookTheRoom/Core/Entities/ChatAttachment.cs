using Core.Interfaces;

namespace Core.Entities
{
    /// <summary>
    /// A file attached to a chat message (a photo, or a contract as pdf/txt). Only the description is here:
    /// chats are cached with their messages, so the bytes live in <see cref="ChatAttachmentContent"/>
    /// and are read only when a participant downloads the file.
    /// </summary>
    public class ChatAttachment : IEntity
    {
        public Guid Id { get; set; }
        public Guid MessageId { get; set; }
        public string FileName { get; set; } = string.Empty;

        /// <summary>Found from the file's first bytes, not taken from the browser.</summary>
        public string ContentType { get; set; } = string.Empty;

        public long Size { get; set; }
    }

    /// <summary>The bytes of a <see cref="ChatAttachment"/>; same id.</summary>
    public class ChatAttachmentContent : IEntity
    {
        public Guid AttachmentId { get; set; }
        public byte[] Data { get; set; } = [];
    }
}
