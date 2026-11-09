using System;
using System.Text;

namespace OutSystems.OSFileUtilities_ExternalLogic.Conversion {

    /// <summary>
    /// Maps the encoding names accepted by <c>TextToFile</c> to their .NET counterparts.
    /// </summary>
    internal static class TextEncodings {

        /// <summary>Encoding used when the caller does not specify one.</summary>
        internal const string Default = "UTF-8";

        /// <summary>Human readable list of the accepted encoding names, used in error messages.</summary>
        internal const string SupportedNames =
            "UTF-8, UTF-8-BOM, UTF-16 (also Unicode), UTF-16BE, UTF-32, ASCII, ISO-8859-1 (also Latin1)";

        /// <summary>
        /// Resolves an encoding name into an encoding and a flag telling whether the byte order mark
        /// should be written. UTF-8 without a BOM is the default because it is what most systems expect.
        /// </summary>
        /// <remarks>
        /// The four names accepted by <c>BinaryData.TextToBinaryData</c> — unicode, utf-8, utf-16 and
        /// ascii — all resolve here, so a developer can carry the same vocabulary across. The default
        /// deliberately differs: that action falls back to the system's ANSI code page, which is a
        /// Windows notion with no stable meaning on the Linux hosts this library runs on.
        /// </remarks>
        internal static TextEncodingSpec Resolve(string? encoding) {
            if (string.IsNullOrWhiteSpace(encoding)) {
                return new TextEncodingSpec(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), false);
            }

            return encoding.Trim().Replace("-", string.Empty).Replace("_", string.Empty).ToUpperInvariant() switch {
                "UTF8" => new TextEncodingSpec(new UTF8Encoding(false), false),
                "UTF8BOM" => new TextEncodingSpec(new UTF8Encoding(true), true),
                "UTF16" or "UTF16LE" or "UNICODE" => new TextEncodingSpec(new UnicodeEncoding(false, true), true),
                "UTF16BE" => new TextEncodingSpec(new UnicodeEncoding(true, true), true),
                "UTF32" => new TextEncodingSpec(new UTF32Encoding(false, true), true),
                "ASCII" => new TextEncodingSpec(Encoding.ASCII, false),
                "ISO88591" or "LATIN1" => new TextEncodingSpec(Encoding.Latin1, false),
                _ => throw new ArgumentException(
                    $"Unsupported text encoding '{encoding}'. Supported encodings are: {SupportedNames}.",
                    nameof(encoding)),
            };
        }
    }

    /// <summary>
    /// An encoding plus the decision of whether to prefix the output with a byte order mark.
    /// <see cref="Encoding.GetBytes(string)"/> never emits the preamble on its own, so the two have
    /// to travel together.
    /// </summary>
    internal readonly record struct TextEncodingSpec(Encoding Encoding, bool IncludeByteOrderMark) {

        /// <summary>Encodes <paramref name="text"/>, prepending the byte order mark when requested.</summary>
        internal byte[] GetBytes(string text) {
            ArgumentNullException.ThrowIfNull(text);

            var content = Encoding.GetBytes(text);
            if (!IncludeByteOrderMark) {
                return content;
            }

            var preamble = Encoding.GetPreamble();
            if (preamble.Length == 0) {
                return content;
            }

            var result = new byte[preamble.Length + content.Length];
            preamble.CopyTo(result, 0);
            content.CopyTo(result, preamble.Length);
            return result;
        }
    }
}
