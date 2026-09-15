using System;
using System.Buffers;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace OutSystems.OSFileUtilities_ExternalLogic.Hashing {

    /// <summary>
    /// Hashes a stream in fixed size chunks so that memory use does not grow with the file size.
    /// This matters because a File can be far larger than the memory available to the external logic.
    /// </summary>
    internal static class StreamHasher {

        private const int BufferSize = 81920;

        /// <summary>
        /// Consumes <paramref name="content"/> to the end and returns its hash as an uppercase
        /// hexadecimal string.
        /// </summary>
        internal static async Task<string> ComputeHexHashAsync(
                Stream content, HashAlgorithmName algorithm, CancellationToken cancellationToken) {
            ArgumentNullException.ThrowIfNull(content);

            using var hash = IncrementalHash.CreateHash(algorithm);
            var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try {
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)
                        .ConfigureAwait(false)) > 0) {
                    hash.AppendData(buffer, 0, read);
                }
            } finally {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
    }
}
