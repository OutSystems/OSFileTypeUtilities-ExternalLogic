using OutSystems.ExternalLibraries.SDK;
using OutSystems.OSFileUtilities_ExternalLogic.Conversion;
using OutSystems.OSFileUtilities_ExternalLogic.Hashing;

namespace OutSystems.OSFileUtilities_ExternalLogic {

    /// <summary>
    /// The IOSFileUtilities_ExternalLogic interface defines the methods (exposed as server actions)
    /// that hash, compare and convert values of the ODC File data type.
    /// </summary>
    /// <remarks>
    /// The <c>Name</c> below is what ODC Portal, ODC Studio and the Forge listing display for this
    /// external library. The External Library Worker validates it against letters, numbers and
    /// underscores only (OS-ELG-MODL-05021), rejecting anything else at publish time; the same rules
    /// cap it at 50 characters and forbid a leading number or underscore (05019, 05020, 05022). A
    /// spaced "OutSystems File Type Utilities" is therefore impossible, which leaves running the
    /// words together as the only alternative to the underscored form published as 1.0.1.
    /// <para>
    /// <c>OriginalName</c> would carry the 1.0.1 name through the rename and keep existing app
    /// references resolving. It is deliberately unset: the SDK describes its value here as the
    /// previous namespace plus the previous library name, nothing local can check that, and a wrong
    /// value fails silently at publish instead of failing the upload. Apps on 1.0.1 must re-point.
    /// </para>
    /// </remarks>
    [OSInterface(
        Name = "OutSystemsFileTypeUtilities",
        Description = "Hash, compare and convert File values in OutSystems Developer Cloud (ODC) apps.")]
    public interface IOSFileUtilities_ExternalLogic {

        /// <summary>
        /// Computes the cryptographic hash of a File's content, streaming it so memory use stays
        /// constant regardless of the file size.
        /// </summary>
        /// <remarks>
        /// The counterpart of <c>Security.ComputeBinaryHash</c> for the File data type, and it matches
        /// that action's shape: raw hash bytes, defaulting to SHA512. Use <c>BinaryData.BinaryDataToHex</c>
        /// for a checksum string, or <c>BinaryData.BinaryToBase64</c> for a base64 digest.
        /// </remarks>
        [OSAction(
            Description = "Computes the hash (checksum) of a File's content.",
            ReturnName = "Hash",
            ReturnType = OSDataType.BinaryData,
            ReturnDescription = "Hash of the file content. Convert it with BinaryDataToHex or BinaryToBase64 to display or compare it as text.")]
        public byte[] ComputeFileHash(
            [OSParameter(DataType = OSDataType.File, Description = "File to hash.")]
            IOSFile file,
            [OSParameter(DataType = OSDataType.Text, Description = "Hash algorithm: MD5, SHA1, SHA256, SHA384 or SHA512. Empty means SHA512.")]
            string algorithm = HashAlgorithms.Default);

        /// <summary>
        /// Compares the content of two Files. Sizes are compared first, and the content is only
        /// hashed when the sizes match.
        /// </summary>
        [OSAction(
            Description = "Compares the content of two Files.",
            ReturnName = "Equal",
            ReturnType = OSDataType.Boolean,
            ReturnDescription = "True when both files hold exactly the same content.")]
        public bool Compare(
            [OSParameter(DataType = OSDataType.File, Description = "First file to compare.")]
            IOSFile file1,
            [OSParameter(DataType = OSDataType.File, Description = "Second file to compare.")]
            IOSFile file2);

        /// <summary>
        /// Stores a Binary Data value as a File.
        /// </summary>
        [OSAction(
            Description = "Converts a Binary Data value into a File.",
            ReturnName = "File",
            ReturnType = OSDataType.File,
            ReturnDescription = "File holding the supplied content.")]
        public IOSFile BinaryDataToFile(
            [OSParameter(DataType = OSDataType.BinaryData, Description = "Content to store.")]
            byte[] binaryData,
            [OSParameter(DataType = OSDataType.Text, Description = "Name of the resulting file, including its extension.")]
            string fileName,
            [OSParameter(DataType = OSDataType.Text, Description = "MIME type of the content. Empty means it is inferred from the file extension.")]
            string contentType = "");

        /// <summary>
        /// Reads a File and returns its content as a base64 string.
        /// </summary>
        [OSAction(
            Description = "Converts a File into a base64 encoded text value.",
            ReturnName = "Base64",
            ReturnType = OSDataType.Text,
            ReturnDescription = "Base64 representation of the file content.")]
        public string FileToBase64(
            [OSParameter(DataType = OSDataType.File, Description = "File to encode.")]
            IOSFile file);

        /// <summary>
        /// Decodes a base64 string and stores the result as a File.
        /// </summary>
        [OSAction(
            Description = "Converts a base64 encoded text value into a File.",
            ReturnName = "File",
            ReturnType = OSDataType.File,
            ReturnDescription = "File holding the decoded content.")]
        public IOSFile Base64ToFile(
            [OSParameter(DataType = OSDataType.Text, Description = "Base64 content. An optional data URI prefix is ignored.")]
            string base64,
            [OSParameter(DataType = OSDataType.Text, Description = "Name of the resulting file, including its extension.")]
            string fileName,
            [OSParameter(DataType = OSDataType.Text, Description = "MIME type of the content. Empty means it is inferred from the file extension.")]
            string contentType = "");

        /// <summary>
        /// Encodes a text value and stores the result as a File.
        /// </summary>
        [OSAction(
            Description = "Converts a text value into a File.",
            ReturnName = "File",
            ReturnType = OSDataType.File,
            ReturnDescription = "File holding the encoded text.")]
        public IOSFile TextToFile(
            [OSParameter(DataType = OSDataType.Text, Description = "Text to store.")]
            string text,
            [OSParameter(DataType = OSDataType.Text, Description = "Name of the resulting file, including its extension.")]
            string fileName,
            [OSParameter(DataType = OSDataType.Text, Description = "MIME type of the content. Empty means it is inferred from the file extension.")]
            string contentType = "",
            [OSParameter(DataType = OSDataType.Text, Description = "Text encoding. Accepts the names used by TextToBinaryData (unicode, utf-8, utf-16, ascii) plus UTF-8-BOM, UTF-16BE, UTF-32 and ISO-8859-1. Empty means UTF-8.")]
            string encoding = TextEncodings.Default);

        /// <summary>
        /// Returns the size of a File, in bytes.
        /// </summary>
        /// <remarks>
        /// <c>BinaryData.BinaryDataSize</c> returns an Integer, which stops at 2 GB. A File exists
        /// precisely to carry content larger than that, so this action returns a Long Integer instead.
        /// It is the one deliberate divergence from the Binary Data counterpart.
        /// </remarks>
        [OSAction(
            Description = "Returns the size of a File, in bytes.",
            ReturnName = "Size",
            ReturnType = OSDataType.LongInteger,
            ReturnDescription = "Size of the file content, in bytes.")]
        public long FileSize(
            [OSParameter(DataType = OSDataType.File, Description = "File to measure.")]
            IOSFile file);
    }
}
