using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Text;

/// <summary>
/// The stencils of uncolored Type 3 glyphs, one per recording, size and subpixel position, in the
/// <see cref="PdfSnapMemoryCategory.GlyphStencils"/> category of the memory pool. A stencil that does not fit drops the
/// stencils used longest ago first.
/// </summary>
internal sealed class SnapType3StencilCache
{
    private readonly PdfClockCache<SnapType3StencilKey, SnapStencil> _stencils = new();
    private readonly long _capacity;

    /// <summary>
    /// Initializes a cache keeping <paramref name="capacity"/> bytes of stencils, of glyphs covering up to
    /// <paramref name="maximumArea"/> pixels.
    /// </summary>
    public SnapType3StencilCache(long capacity, int maximumArea)
    {
        _capacity = capacity;
        MaximumArea = maximumArea;
    }

    /// <summary>
    /// Gets the most pixels the glyph of a stencil kept covers.
    /// </summary>
    public int MaximumArea { get; }

    /// <summary>
    /// Returns the stencil kept under <paramref name="key"/>, or <see langword="null"/> when none is kept.
    /// </summary>
    public SnapStencil? Get(in SnapType3StencilKey key)
    {
        if (_stencils.TryGetValue(key, out SnapStencil? stencil))
        {
            return stencil;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Keeps <paramref name="stencil"/> under <paramref name="key"/>; the cache owns it from now on.
    /// </summary>
    public void Add(in SnapType3StencilKey key, SnapStencil stencil)
    {
        _stencils.Trim(_capacity - stencil.Size);
        _stencils.Set(key, stencil, stencil.Size, acquire: false);
    }

    /// <summary>
    /// Drops every stencil kept.
    /// </summary>
    public void Clear() => _stencils.Clear();
}
