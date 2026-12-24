using System;
using System.Collections.Generic;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Captured symbol placements for a JBIG2 text region (ITU-T T.88 Section 6.4).
/// Holds the region dimensions, default pixel, symbol-to-region combination operator (SBCOMBOP)
/// and the ordered list of (symbol, x, y) placements emitted by the placement decoder.
/// </summary>
internal sealed class Jbig2TextRegionPlacements
{
    private readonly int _width;
    private readonly int _height;
    private readonly Jbig2CombinationOperator _symbolCombinationOperator;
    private readonly List<Placement> _placements = [];

    public Jbig2TextRegionPlacements(
        int width,
        int height,
        byte defaultPixel,
        Jbig2CombinationOperator symbolCombinationOperator)
    {
        _width = width;
        _height = height;
        DefaultPixel = defaultPixel;
        _symbolCombinationOperator = symbolCombinationOperator;
    }

    /// <summary>
    /// Gets the pixel the region starts as (SBDEFPIXEL).
    /// </summary>
    public byte DefaultPixel { get; }

    /// <summary>
    /// Records one symbol instance at the given region-local coordinates.
    /// </summary>
    public void Add(Jbig2Bitmap symbol, int x, int y) => _placements.Add(new Placement(symbol, x, y));

    /// <summary>
    /// Composites every placement in order with SBCOMBOP onto the region's rows in <paramref name="band"/>, which start
    /// as <see cref="DefaultPixel"/>, a band at a time.
    /// </summary>
    public void Compose(Jbig2RegionBand band)
    {
        for (int bandTop = 0; bandTop < _height; bandTop += band.BandRows)
        {
            int rowCount = Math.Min(band.BandRows, _height - bandTop);
            Jbig2BitmapSpan rows = band.GetSpan().GetRows(band.NextRows(rowCount), rowCount);

            foreach (Placement placement in _placements)
            {
                rows.Composite(placement.Symbol.GetSpan(), placement.X, placement.Y - bandTop, _symbolCombinationOperator);
            }
        }
    }

    /// <summary>
    /// Returns a bitmap of the region, rented from <paramref name="allocator"/>, with every placement composited.
    /// </summary>
    public Jbig2Bitmap CreateRegion(IJbig2MemoryAllocator allocator)
    {
        Jbig2Bitmap region = new(_width, _height, allocator, DefaultPixel);
        using Jbig2RegionBand band = new(region);
        Compose(band);

        return region;
    }

    private readonly struct Placement
    {
        public readonly Jbig2Bitmap Symbol;
        public readonly int X;
        public readonly int Y;

        public Placement(Jbig2Bitmap symbol, int x, int y)
        {
            Symbol = symbol;
            X = x;
            Y = y;
        }
    }
}
