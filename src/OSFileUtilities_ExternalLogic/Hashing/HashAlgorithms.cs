using System;
using System.Security.Cryptography;

namespace OutSystems.OSFileUtilities_ExternalLogic.Hashing {

    /// <summary>
    /// Maps the algorithm names accepted by the server actions to their .NET counterparts.
    /// </summary>
    internal static class HashAlgorithms {

        /// <summary>Algorithm used when the caller does not specify one.</summary>
        internal const string Default = "SHA256";

        /// <summary>Human readable list of the accepted algorithm names, used in error messages.</summary>
        internal const string SupportedNames = "MD5, SHA1, SHA256, SHA384, SHA512";

        /// <summary>
        /// Resolves an algorithm name. MD5 and SHA1 are kept for interoperability with systems that
        /// publish those checksums (for example S3 ETags); they are not fit for security purposes.
        /// </summary>
        internal static HashAlgorithmName Resolve(string? algorithm) {
            if (string.IsNullOrWhiteSpace(algorithm)) {
                return HashAlgorithmName.SHA256;
            }

            return algorithm.Trim().Replace("-", string.Empty).ToUpperInvariant() switch {
                "MD5" => HashAlgorithmName.MD5,
                "SHA1" => HashAlgorithmName.SHA1,
                "SHA256" => HashAlgorithmName.SHA256,
                "SHA384" => HashAlgorithmName.SHA384,
                "SHA512" => HashAlgorithmName.SHA512,
                _ => throw new ArgumentException(
                    $"Unsupported hash algorithm '{algorithm}'. Supported algorithms are: {SupportedNames}.",
                    nameof(algorithm)),
            };
        }
    }
}
