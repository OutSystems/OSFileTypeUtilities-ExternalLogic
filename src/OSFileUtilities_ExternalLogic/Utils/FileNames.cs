using System;

namespace OutSystems.OSFileUtilities_ExternalLogic.Utils {

    /// <summary>
    /// Validates the file names supplied to the conversion actions.
    /// </summary>
    internal static class FileNames {

        /// <summary>
        /// Characters rejected in a file name. The set is explicit rather than taken from
        /// <c>Path.GetInvalidFileNameChars()</c> because that method returns different results on
        /// Windows (development) and Linux (the ODC runtime), and the actions must behave the same
        /// in both.
        /// </summary>
        private static readonly char[] InvalidCharacters = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];

        /// <summary>Returns the trimmed file name, or throws when it cannot be used.</summary>
        internal static string EnsureValid(string? fileName, string parameterName) {
            if (string.IsNullOrWhiteSpace(fileName)) {
                throw new ArgumentException("A file name is required.", parameterName);
            }

            var trimmed = fileName.Trim();
            if (trimmed.IndexOfAny(InvalidCharacters) >= 0 || ContainsControlCharacter(trimmed)) {
                throw new ArgumentException(
                    $"The file name '{fileName}' contains characters that are not allowed. " +
                    $"Avoid path separators, control characters and {string.Join(' ', InvalidCharacters)}.",
                    parameterName);
            }

            if (trimmed is "." or "..") {
                throw new ArgumentException($"'{fileName}' is not a valid file name.", parameterName);
            }

            return trimmed;
        }

        private static bool ContainsControlCharacter(string value) {
            foreach (var character in value) {
                if (char.IsControl(character)) {
                    return true;
                }
            }

            return false;
        }
    }
}
