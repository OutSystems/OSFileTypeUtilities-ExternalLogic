using System;

namespace OutSystems.OSFileUtilities_ExternalLogic.Conversion {

    /// <summary>
    /// Decodes the base64 text accepted by <c>Base64ToFile</c>.
    /// </summary>
    internal static class Base64Content {

        private const string DataUriPrefix = "data:";
        private const string DataUriMarker = ";base64,";

        /// <summary>
        /// Decodes a base64 value. A data URI header (for example <c>data:image/png;base64,</c>) is
        /// accepted and ignored, because that is the shape browsers and OutSystems client actions
        /// most often produce.
        /// </summary>
        internal static byte[] Decode(string? base64) {
            if (string.IsNullOrWhiteSpace(base64)) {
                throw new ArgumentException("The base64 content is required.", nameof(base64));
            }

            var payload = StripDataUriHeader(base64.Trim());
            try {
                return Convert.FromBase64String(payload);
            } catch (FormatException exception) {
                throw new ArgumentException("The supplied value is not valid base64 content.", nameof(base64), exception);
            }
        }

        private static string StripDataUriHeader(string value) {
            if (!value.StartsWith(DataUriPrefix, StringComparison.OrdinalIgnoreCase)) {
                return value;
            }

            var markerIndex = value.IndexOf(DataUriMarker, StringComparison.OrdinalIgnoreCase);
            return markerIndex < 0 ? value : value[(markerIndex + DataUriMarker.Length)..];
        }
    }
}
