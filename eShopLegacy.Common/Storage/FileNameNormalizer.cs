using System;
using System.IO;
using System.Linq;

namespace eShopLegacy.Common.Storage
{
    public static class FileNameNormalizer
    {
        public static string Normalize(string originalName)
        {
            if (string.IsNullOrWhiteSpace(originalName))
            {
                throw new ArgumentException("File name is required.", nameof(originalName));
            }

            var trimmed = originalName.Trim();
            var normalizedSeparators = trimmed.Replace('\\', '/');
            var segments = normalizedSeparators.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0)
            {
                throw new InvalidOperationException("Unable to extract a file name.");
            }

            if (segments.Any(segment => segment == "." || segment == ".."))
            {
                throw new InvalidOperationException("Path traversal segments are not allowed in file names.");
            }

            var candidate = segments[segments.Length - 1];

            if (candidate.EndsWith(":", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A Windows drive designator cannot be the file name.");
            }

            candidate = candidate.Trim();

            if (string.IsNullOrWhiteSpace(candidate))
            {
                throw new InvalidOperationException("File name cannot be empty.");
            }

            if (candidate.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException("File name contains invalid characters.");
            }

            return candidate;
        }
    }
}
