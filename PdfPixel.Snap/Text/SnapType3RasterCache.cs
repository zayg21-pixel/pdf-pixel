using PdfPixel.Memory;

namespace PdfPixel.Snap.Text;

/// <summary>
/// The rasters of colored Type 3 glyphs, one per recording, size, subpixel position and layer components, in the
/// <see cref="PdfSnapMemoryCategory.GlyphStencils"/> category of the memory pool. A raster that does not fit drops the
/// rasters used longest ago first.
/// </summary>
internal sealed class SnapType3RasterCache
{
    private readonly PdfClockCache<SnapType3RasterKey, SnapType3Raster> _rasters = new();
    private readonly long _capacity;

    /// <summary>
    /// Initializes a cache keeping <paramref name="capacity"/> bytes of rasters, of glyphs covering up to
    /// <paramref name="maximumArea"/> pixels.
    /// </summary>
    public SnapType3RasterCache(long capacity, int maximumArea)
    {
        _capacity = capacity;
        MaximumArea = maximumArea;
    }

    /// <summary>
    /// Gets the most pixels the glyph of a raster kept covers.
    /// </summary>
    public int MaximumArea { get; }

    /// <summary>
    /// Returns the raster kept under <paramref name="key"/>, or <see langword="null"/> when none is kept.
    /// </summary>
    public SnapType3Raster? Get(in SnapType3RasterKey key)
    {
        if (_rasters.TryGetValue(key, out SnapType3Raster? raster))
        {
            return raster;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Keeps <paramref name="raster"/> under <paramref name="key"/>; the cache owns it from now on.
    /// </summary>
    public void Add(in SnapType3RasterKey key, SnapType3Raster raster)
    {
        _rasters.Trim(_capacity - raster.Size);
        _rasters.Set(key, raster, raster.Size, acquire: false);
    }

    /// <summary>
    /// Drops every raster kept.
    /// </summary>
    public void Clear() => _rasters.Clear();
}
