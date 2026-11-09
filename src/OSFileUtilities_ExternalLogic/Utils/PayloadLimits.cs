using System;

namespace OutSystems.OSFileUtilities_ExternalLogic.Utils {

    /// <summary>
    /// Guards the ODC request and response payload ceiling. Values crossing the external logic
    /// boundary (Binary Data and Text parameters) are subject to it; the content of a File is not,
    /// because a File travels by reference.
    /// </summary>
    internal static class PayloadLimits {

        /// <summary>ODC caps an external logic request or response payload at 5.5 MiB.</summary>
        internal const long MaxPayloadBytes = 5_767_168;

        /// <summary>
        /// Base64 inflates content by 4/3, so this is the largest amount of raw content that can be
        /// returned as a base64 Text value.
        /// </summary>
        internal const long MaxBase64SourceBytes = MaxPayloadBytes / 4 * 3;

        /// <summary>Rejects an inbound value that cannot fit in a request payload.</summary>
        internal static void EnsureWithinPayloadLimit(long sizeInBytes, string parameterName) {
            if (sizeInBytes > MaxPayloadBytes) {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    $"The content is {sizeInBytes} bytes, which exceeds the {MaxPayloadBytes} byte limit " +
                    "for a single ODC request. Write the content to a File in smaller parts instead.");
            }
        }

        /// <summary>Rejects a File whose content cannot be returned as a base64 Text value.</summary>
        internal static void EnsureBase64Encodable(long sizeInBytes) {
            if (sizeInBytes > MaxBase64SourceBytes) {
                throw new InvalidOperationException(
                    $"The file is {sizeInBytes} bytes. Base64 encoding it would exceed the " +
                    $"{MaxPayloadBytes} byte ODC response limit, so files larger than " +
                    $"{MaxBase64SourceBytes} bytes cannot be converted.");
            }
        }
    }
}
