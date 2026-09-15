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
        public string ComputeFileHash(IOSFile file, string algorithm = HashAlgorithms.Default) {
            ArgumentNullException.ThrowIfNull(file);
            var algorithmName = HashAlgorithms.Resolve(algorithm);

            return ExecutionLimits.Run(cancellationToken => HashAsync(file, algorithmName, cancellationToken));
        }

        /// <inheritdoc />
        public bool Compare(IOSFile firstFile, IOSFile secondFile) {
            ArgumentNullException.ThrowIfNull(firstFile);
            ArgumentNullException.ThrowIfNull(secondFile);

            if (ReferToSameContent(firstFile, secondFile)) {
                return true;
            }

            if (firstFile.Size != secondFile.Size) {
                return false;
            }

            return ExecutionLimits.Run(async cancellationToken => {
                var firstHash = await HashAsync(firstFile, HashAlgorithmName.SHA256, cancellationToken).ConfigureAwait(false);
                var secondHash = await HashAsync(secondFile, HashAlgorithmName.SHA256, cancellationToken).ConfigureAwait(false);
                return string.Equals(firstHash, secondHash, StringComparison.Ordinal);
            });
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

        private async Task<string> HashAsync(IOSFile file, HashAlgorithmName algorithm, CancellationToken cancellationToken) {
            await using var content = await Storage.ReadFileAsStreamAsync(file, cancellationToken).ConfigureAwait(false);
            return await StreamHasher.ComputeHexHashAsync(content, algorithm, cancellationToken).ConfigureAwait(false);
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
