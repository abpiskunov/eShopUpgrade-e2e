using System;
using System.IO;

namespace eShopLegacy.Common.Storage
{
    /// <summary>
    /// Represents a downloaded blob and owns the provided stream when <paramref name="ownsStream"/> is true.
    /// </summary>
    public sealed class StoredFileDownload : IDisposable
    {
        private readonly bool _ownsStream;
        private bool _disposed;

        public StoredFileDownload(string fileName, string contentType, Stream content, bool ownsStream = true)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new ArgumentException("File name is required.", nameof(fileName));
            }

            FileName = fileName.Trim();
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim();
            Content = content ?? throw new ArgumentNullException(nameof(content));
            _ownsStream = ownsStream;
        }

        public string FileName { get; }

        public string ContentType { get; }

        public Stream Content { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_ownsStream)
            {
                Content.Dispose();
            }

            _disposed = true;
        }
    }
}
