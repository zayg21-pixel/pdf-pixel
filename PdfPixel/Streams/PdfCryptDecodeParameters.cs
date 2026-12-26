using PdfPixel.Objects;

namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a Crypt filter.
/// </summary>
public sealed class PdfCryptDecodeParameters : PdfDecodeParameters
{
    internal PdfCryptDecodeParameters(PdfString? type, PdfString? name)
    {
        Type = type;
        Name = name;
    }

    /// <summary>
    /// Dictionary type (/Type), or null when absent.
    /// </summary>
    public PdfString? Type { get; }

    /// <summary>
    /// Name of the crypt filter used to decrypt the stream (/Name), or null when absent.
    /// </summary>
    public PdfString? Name { get; }
}
