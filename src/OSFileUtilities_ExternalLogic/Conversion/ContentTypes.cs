using System;
using System.IO;

namespace OutSystems.OSFileUtilities_ExternalLogic.Conversion {

    /// <summary>
    /// Resolves the MIME type stored alongside a File.
    /// </summary>
    internal static class ContentTypes {

        /// <summary>MIME type used when nothing better can be determined.</summary>
        internal const string Default = "application/octet-stream";

        /// <summary>
        /// Returns the caller supplied MIME type, or infers one from the file extension when the
        /// caller left it empty. The list is intentionally short: it covers the types the conversion
        /// actions realistically produce, and anything else falls back to <see cref="Default"/>.
        /// </summary>
        internal static string ResolveOrInfer(string? contentType, string fileName) {
            if (!string.IsNullOrWhiteSpace(contentType)) {
                return contentType.Trim();
            }

            return Path.GetExtension(fileName).ToLowerInvariant() switch {
                ".txt" => "text/plain",
                ".csv" => "text/csv",
                ".json" => "application/json",
                ".xml" => "application/xml",
                ".html" or ".htm" => "text/html",
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".svg" => "image/svg+xml",
                ".zip" => "application/zip",
                _ => Default,
            };
        }
    }
}
