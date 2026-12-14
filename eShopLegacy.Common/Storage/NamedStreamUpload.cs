using System;
using System.IO;

namespace eShopLegacy.Common.Storage
{
    /// <summary>
    /// Represents a file to upload where the caller retains ownership of the stream.
    /// </summary>
    public sealed class NamedStreamUpload
    {
        public NamedStreamUpload(string fileName, string contentType, Stream content, long? length = null)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new ArgumentException("File name is required.", nameof(fileName));
            }

            FileName = fileName.Trim();
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim();
            Content = content ?? throw new ArgumentNullException(nameof(content));
            Length = length;
        }

        public string FileName { get; }

        public string ContentType { get; }

        public Stream Content { get; }

        public long? Length { get; }
    }
}
