using System;
using System.Buffers;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.Hashing {

    /// <summary>
    /// Hashes a stream in fixed size chunks so that memory use does not grow with the file size.
    /// This matters because a File can be far larger than the memory available to the external logic.
    /// </summary>
    internal static class StreamHasher {

        private const int BufferSize = 81920;

        /// <summary>
        /// Consumes <paramref name="content"/> to the end and returns its raw hash bytes.
        /// </summary>
        /// <param name="content">The stream to hash.</param>
        /// <param name="algorithm">Algorithm to apply.</param>
        /// <param name="cancellationToken">Cancels the read, and with it the deadline the caller imposed.</param>
        /// <param name="progress">
        /// Optional counter told how much was read, so a caller whose deadline expires can say how far it
        /// got in the <see cref="System.TimeoutException"/> it raises. Incrementing a field is all this
        /// loop can afford: it runs once per 80 KB, hundreds of iterations for a single file.
        /// </param>
        internal static async Task<byte[]> ComputeHashAsync(
                Stream content, HashAlgorithmName algorithm, CancellationToken cancellationToken,
                ExecutionLimits.ByteCounter? progress = null) {
            ArgumentNullException.ThrowIfNull(content);

            using var hash = IncrementalHash.CreateHash(algorithm);
            var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try {
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)
                        .ConfigureAwait(false)) > 0) {
                    hash.AppendData(buffer, 0, read);
                    progress?.Add(read);
                }
            } finally {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return hash.GetHashAndReset();
        }
    }
}
