namespace PdfPixel.Jpx;

/// <summary>
/// Supplies the memory a tile reader decodes tiles with.
/// </summary>
public interface IJpxMemoryAllocator
{
    /// <summary>
    /// Returns memory of <paramref name="length"/> bytes, given back when disposed; its bytes are undefined.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    IJpxMemory Rent(int length);
}
