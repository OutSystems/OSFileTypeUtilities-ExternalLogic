using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Conversion;
using OutSystems.OSFileUtilities_ExternalLogic.Hashing;
using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic {

    /// <summary>
    /// Implements the server actions exposed by <see cref="IOSFileUtilities_ExternalLogic"/>.
    /// This is the only public class in the library; everything else is internal.
    /// </summary>
    public class OSFileUtilities_ExternalLogic : IOSFileUtilities_ExternalLogic {

        private readonly Lazy<IFileStorage> storage;

        /// <summary>
        /// Parameterless constructor required by the ODC platform.
        /// </summary>
        /// <remarks>
        /// The storage instance is resolved lazily. <see cref="FileStorage.GetInstance"/> depends on
        /// a loader that the External Library Worker generates at ODC build time, so calling it
        /// eagerly would make this type impossible to construct anywhere else, including in tests.
        /// </remarks>
        public OSFileUtilities_ExternalLogic() : this(new Lazy<IFileStorage>(FileStorage.GetInstance)) {
        }

        /// <summary>Test constructor that injects a storage implementation.</summary>
        internal OSFileUtilities_ExternalLogic(IFileStorage storage)
            : this(new Lazy<IFileStorage>(() => storage)) {
            ArgumentNullException.ThrowIfNull(storage);
        }

        private OSFileUtilities_ExternalLogic(Lazy<IFileStorage> storage) {
            this.storage = storage;
        }

        private IFileStorage Storage => storage.Value;

        /// <inheritdoc />
        public byte[] ComputeFileHash(IOSFile file, string algorithm = HashAlgorithms.Default) {
            ArgumentNullException.ThrowIfNull(file);
            var algorithmName = HashAlgorithms.Resolve(algorithm);
            var progress = new ExecutionLimits.ByteCounter();

            return ExecutionLimits.Run(
                cancellationToken => HashAsync(file, algorithmName, progress, cancellationToken), progress);
        }

        /// <inheritdoc />
        public bool Compare(IOSFile file1, IOSFile file2) {
            ArgumentNullException.ThrowIfNull(file1);
            ArgumentNullException.ThrowIfNull(file2);

            if (ReferToSameContent(file1, file2)) {
                return true;
            }

            if (file1.Size != file2.Size) {
                return false;
            }

            var progress = new ExecutionLimits.ByteCounter();

            return ExecutionLimits.Run(async cancellationToken => {
                // Fixed algorithm: comparison is not the caller's choice, and both sides must agree.
                // The two files are hashed concurrently: each side spends most of its time waiting on
                // storage, and one deadline has to cover both, so reading them in sequence would halve
                // the size this action can handle. Task.WhenAll completes only once both tasks have
                // finished, faulted included, so neither read outlives the cancellation token. Both
                // sides report into one counter, so a timeout names the bytes read across both files.
                var first = HashAsync(file1, HashAlgorithmName.SHA256, progress, cancellationToken);
                var second = HashAsync(file2, HashAlgorithmName.SHA256, progress, cancellationToken);
                var hashes = await Task.WhenAll(first, second).ConfigureAwait(false);

                return hashes[0].AsSpan().SequenceEqual(hashes[1]);
            }, progress);
        }

        /// <inheritdoc />
        public IOSFile BinaryDataToFile(byte[] binaryData, string fileName, string contentType = "") {
            ArgumentNullException.ThrowIfNull(binaryData);
            PayloadLimits.EnsureWithinPayloadLimit(binaryData.LongLength, nameof(binaryData));

            return CreateFile(binaryData, fileName, contentType);
        }

        /// <inheritdoc />
        public string FileToBase64(IOSFile file) {
            ArgumentNullException.ThrowIfNull(file);
            PayloadLimits.EnsureBase64Encodable(file.Size);

            // No byte counter: this is the one action that reads the whole file in a single call, so
            // there is no incremental progress for a timeout to report.
            return ExecutionLimits.Run(async cancellationToken => {
                var content = await Storage.ReadFileAsync(file, cancellationToken).ConfigureAwait(false);

                // Size is metadata; the content is what actually has to fit in the response.
                PayloadLimits.EnsureBase64Encodable(content.LongLength);
                return Convert.ToBase64String(content);
            });
        }

        /// <inheritdoc />
        public IOSFile Base64ToFile(string base64, string fileName, string contentType = "") {
            var content = Base64Content.Decode(base64);
            PayloadLimits.EnsureWithinPayloadLimit(content.LongLength, nameof(base64));

            return CreateFile(content, fileName, contentType);
        }

        /// <inheritdoc />
        public IOSFile TextToFile(string text, string fileName, string contentType = "",
                string encoding = TextEncodings.Default) {
            ArgumentNullException.ThrowIfNull(text);

            var content = TextEncodings.Resolve(encoding).GetBytes(text);
            PayloadLimits.EnsureWithinPayloadLimit(content.LongLength, nameof(text));

            return CreateFile(content, fileName, contentType);
        }

        /// <inheritdoc />
        public long FileSize(IOSFile file) {
            ArgumentNullException.ThrowIfNull(file);

            // The platform carries the size in the File reference itself, so no read is needed.
            return file.Size;
        }

        private IOSFile CreateFile(byte[] content, string fileName, string contentType) {
            var name = FileNames.EnsureValid(fileName, nameof(fileName));
            var type = ContentTypes.ResolveOrInfer(contentType, name);

            return ExecutionLimits.Run(cancellationToken =>
                Storage.CreateFileAsync(name, type, content, cancellationToken: cancellationToken));
        }

        private async Task<byte[]> HashAsync(IOSFile file, HashAlgorithmName algorithm,
                ExecutionLimits.ByteCounter progress, CancellationToken cancellationToken) {
            await using var content = await Storage.ReadFileAsStreamAsync(file, cancellationToken).ConfigureAwait(false);
            return await StreamHasher.ComputeHashAsync(content, algorithm, cancellationToken, progress).ConfigureAwait(false);
        }

        /// <summary>
        /// Two File values that share a key and a version point at the same stored object, so their
        /// content is equal without reading anything.
        /// </summary>
        private static bool ReferToSameContent(IOSFile first, IOSFile second) {
            return !string.IsNullOrEmpty(first.Key)
                && string.Equals(first.Key, second.Key, StringComparison.Ordinal)
                && string.Equals(first.Version, second.Version, StringComparison.Ordinal);
        }
    }
}
