namespace PdfPixel.Signatures;

/// <summary>
/// A part of the file covered by a signature.
/// </summary>
public readonly struct PdfSignatureByteRange
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfSignatureByteRange"/> struct.
    /// </summary>
    public PdfSignatureByteRange(long offset, long length)
    {
        Offset = offset;
        Length = length;
    }

    /// <summary>
    /// Gets the offset of the first byte.
    /// </summary>
    public long Offset { get; }

    /// <summary>
    /// Gets the number of bytes.
    /// </summary>
    public long Length { get; }
}
