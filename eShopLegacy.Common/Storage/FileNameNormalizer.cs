using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace eShopLegacy.Common.Storage
{
    public static class FileNameNormalizer
    {
        private static readonly HashSet<char> InvalidCharacters = BuildInvalidCharacters();
        private static readonly HashSet<string> ForbiddenSegments = new(StringComparer.Ordinal)
        {
            ".",
            ".."
        };

        public static string Normalize(string originalName)
        {
            if (string.IsNullOrWhiteSpace(originalName))
            {
                throw new ArgumentException("File name is required.", nameof(originalName));
            }

            var trimmed = originalName.Trim();
            var normalizedSeparators = trimmed.Replace('\\', '/');
            var segments = normalizedSeparators
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment.Trim())
                .Where(segment => !string.IsNullOrEmpty(segment))
                .ToArray();

            if (segments.Length == 0)
            {
                throw new InvalidOperationException("Unable to extract a file name.");
            }

            if (segments.Any(segment => ForbiddenSegments.Contains(segment)))
            {
                throw new InvalidOperationException("Path traversal segments are not allowed in file names.");
            }

            var candidate = segments[segments.Length - 1].Trim();

            if (candidate.EndsWith(":", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A Windows drive designator cannot be the file name.");
            }

            if (string.IsNullOrWhiteSpace(candidate) || ForbiddenSegments.Contains(candidate))
            {
                throw new InvalidOperationException("File name cannot be empty.");
            }

            if (candidate.Any(character => InvalidCharacters.Contains(character)))
            {
                throw new InvalidOperationException("File name contains invalid characters.");
            }

            return candidate;
        }

        private static HashSet<char> BuildInvalidCharacters()
        {
            var platformSet = Path.GetInvalidFileNameChars();
            var explicitSet = new[]
            {
                '"', '<', '>', '|', ':', '*', '?', '\\', '/', (char)127
            };

            var invalid = new HashSet<char>(platformSet);
            foreach (var @char in explicitSet)
            {
                invalid.Add(@char);
            }

            for (var ascii = 0; ascii < 32; ascii++)
            {
                invalid.Add((char)ascii);
            }

            return invalid;
        }
    }
}
