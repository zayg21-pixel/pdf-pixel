namespace PdfPixel.Jbig2;

/// <summary>
/// Supplies the memory of the region bitmaps a page decode works with.
/// </summary>
public interface IJbig2MemoryAllocator
{
    /// <summary>
    /// Returns memory of <paramref name="length"/> bytes, given back when disposed; its bytes are undefined.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    IJbig2Memory Rent(int length);
}
