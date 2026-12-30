using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Encodings of a signature value.
/// </summary>
[PdfEnum]
public enum PdfSignatureSubFilter
{
    /// <summary>
    /// An encoding defined by a signature handler, named by <see cref="PdfSignature.RawSubFilter"/>.
    /// </summary>
    [PdfEnumDefaultValue]
    Raw,

    /// <summary>
    /// PKCS #1 with the certificates outside the signature value.
    /// </summary>
    [PdfEnumValue("adbe.x509.rsa_sha1")]
    X509RsaSha1,

    /// <summary>
    /// CMS signature over the signed parts of the file.
    /// </summary>
    [PdfEnumValue("adbe.pkcs7.detached")]
    Pkcs7Detached,

    /// <summary>
    /// CMS signature over the SHA-1 digest of the signed parts of the file.
    /// </summary>
    [PdfEnumValue("adbe.pkcs7.sha1")]
    Pkcs7Sha1,

    /// <summary>
    /// CAdES signature over the signed parts of the file.
    /// </summary>
    [PdfEnumValue("ETSI.CAdES.detached")]
    CadesDetached,

    /// <summary>
    /// RFC 3161 timestamp token.
    /// </summary>
    [PdfEnumValue("ETSI.RFC3161")]
    Rfc3161
}
