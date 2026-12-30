namespace PdfPixel.Png;

/// <summary>
/// Supplies the memory a <see cref="PngRowReader"/> or <see cref="PngRowWriter"/> keeps the rows of an interlaced
/// image in.
/// </summary>
public interface IPngMemoryAllocator
{
    /// <summary>
    /// Returns memory of <paramref name="length"/> bytes, given back when disposed; its bytes are undefined.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    IPngMemory Rent(int length);
}
