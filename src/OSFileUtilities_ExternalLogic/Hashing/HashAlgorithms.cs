using System;
using System.Security.Cryptography;

namespace OutSystems.OSFileUtilities_ExternalLogic.Hashing {

    /// <summary>
    /// Maps the algorithm names accepted by the server actions to their .NET counterparts.
    /// </summary>
    internal static class HashAlgorithms {

        /// <summary>
        /// Algorithm used when the caller does not specify one. SHA512 matches the default of the
        /// platform's <c>Security.ComputeBinaryHash</c>, so the same input hashes the same way whether
        /// a developer reaches for the Binary Data action or this one.
        /// </summary>
        internal const string Default = "SHA512";

        /// <summary>Human readable list of the accepted algorithm names, used in error messages.</summary>
        internal const string SupportedNames = "MD5, SHA1, SHA256, SHA384, SHA512";

        /// <summary>
        /// Resolves an algorithm name. MD5 and SHA1 are kept for interoperability with systems that
        /// publish those checksums (for example S3 ETags); they are not fit for security purposes.
        /// </summary>
        /// <remarks>
        /// <c>Security.ComputeBinaryHash</c> documents its accepted values as whatever
        /// <see cref="HashAlgorithm.Create(string)"/> supports. This allowlist is deliberately narrower:
        /// on .NET 5 and later that factory no longer resolves the legacy names, so the five below are
        /// what it actually offers, and rejecting anything else gives the caller a named error instead
        /// of a null reference.
        /// </remarks>
        internal static HashAlgorithmName Resolve(string? algorithm) {
            if (string.IsNullOrWhiteSpace(algorithm)) {
                return HashAlgorithmName.SHA512;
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
