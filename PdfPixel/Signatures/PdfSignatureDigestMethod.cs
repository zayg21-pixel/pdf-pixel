using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Digest algorithms of a <see cref="PdfSignatureReference"/>.
/// </summary>
[PdfEnum]
public enum PdfSignatureDigestMethod
{
    /// <summary>
    /// Unknown algorithm.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// MD5.
    /// </summary>
    [PdfEnumValue("MD5")]
    Md5,

    /// <summary>
    /// SHA-1.
    /// </summary>
    [PdfEnumValue("SHA1")]
    Sha1,

    /// <summary>
    /// SHA-256.
    /// </summary>
    [PdfEnumValue("SHA256")]
    Sha256,

    /// <summary>
    /// SHA-384.
    /// </summary>
    [PdfEnumValue("SHA384")]
    Sha384,

    /// <summary>
    /// SHA-512.
    /// </summary>
    [PdfEnumValue("SHA512")]
    Sha512,

    /// <summary>
    /// RIPEMD-160.
    /// </summary>
    [PdfEnumValue("RIPEMD160")]
    Ripemd160
}
