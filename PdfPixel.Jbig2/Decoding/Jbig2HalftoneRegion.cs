using System;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// A decoded JBIG2 halftone region (ITU-T T.88 Section 6.6.5): its gray-scale bit planes and the grid that places one
/// pattern per cell.
/// </summary>
internal sealed class Jbig2HalftoneRegion
{
    private readonly int _width;
    private readonly int _height;
    private readonly Jbig2CombinationOperator _combinationOperator;
    private readonly Jbig2Bitmap[] _patterns;
    private readonly Jbig2Bitmap[] _planes;
    private readonly int _gridWidth;
    private readonly int _gridHeight;
    private readonly int _gridOffsetX;
    private readonly int _gridOffsetY;
    private readonly int _gridVectorX;
    private readonly int _gridVectorY;

    /// <summary>
    /// Initializes a region without cells: all of it 0.
    /// </summary>
    public Jbig2HalftoneRegion(int width, int height)
        : this(width, height, defaultPixel: 0, Jbig2CombinationOperator.Or, [], [], 0, 0, 0, 0, 0, 0)
    {
    }

    /// <summary>
    /// Initializes a region of <paramref name="width"/> by <paramref name="height"/> pixels starting as
    /// <paramref name="defaultPixel"/> (HDEFPIXEL), whose grid of <paramref name="gridWidth"/> by
    /// <paramref name="gridHeight"/> cells, at <paramref name="gridOffsetX"/>,<paramref name="gridOffsetY"/> and stepping
    /// by <paramref name="gridVectorX"/>,<paramref name="gridVectorY"/> in 1/256 pixels, places the patterns the gray-scale
    /// <paramref name="planes"/> select with <paramref name="combinationOperator"/> (HCOMBOP).
    /// </summary>
    public Jbig2HalftoneRegion(
        int width,
        int height,
        byte defaultPixel,
        Jbig2CombinationOperator combinationOperator,
        Jbig2Bitmap[] patterns,
        Jbig2Bitmap[] planes,
        int gridWidth,
        int gridHeight,
        int gridOffsetX,
        int gridOffsetY,
        int gridVectorX,
        int gridVectorY)
    {
        _width = width;
        _height = height;
        DefaultPixel = defaultPixel;
        _combinationOperator = combinationOperator;
        _patterns = patterns;
        _planes = planes;
        _gridWidth = gridWidth;
        _gridHeight = gridHeight;
        _gridOffsetX = gridOffsetX;
        _gridOffsetY = gridOffsetY;
        _gridVectorX = gridVectorX;
        _gridVectorY = gridVectorY;
    }

    /// <summary>
    /// Gets the pixel the region starts as (HDEFPIXEL).
    /// </summary>
    public byte DefaultPixel { get; }

    /// <summary>
    /// Returns the HSKIP bitmap (ITU-T T.88 Section 6.6.5.1), which marks the grid cells whose pattern falls entirely
    /// outside the region.
    /// </summary>
    public Jbig2Bitmap CreateSkipBitmap()
    {
        Jbig2Bitmap skipBitmap = new(_gridWidth, _gridHeight);
        Jbig2BitmapSpan skipPixels = skipBitmap.GetSpan();
        int patternWidth = _patterns[0].Width;
        int patternHeight = _patterns[0].Height;

        for (int mg = 0; mg < _gridHeight; mg++)
        {
            Span<byte> skipRow = skipPixels.GetRow(mg);
            for (int ng = 0; ng < _gridWidth; ng++)
            {
                long x = (_gridOffsetX + ((long)mg * _gridVectorY) + ((long)ng * _gridVectorX)) >> 8;
                long y = (_gridOffsetY + ((long)mg * _gridVectorX) - ((long)ng * _gridVectorY)) >> 8;

                if (x + patternWidth <= 0
                    || x >= _width
                    || y + patternHeight <= 0
                    || y >= _height)
                {
                    skipRow[ng >> 3] |= (byte)(0x80 >> (ng & 7));
                }
            }
        }

        return skipBitmap;
    }

    /// <summary>
    /// Composites the pattern of every grid cell in order onto the region's rows in <paramref name="band"/>, which start
    /// as <see cref="DefaultPixel"/>, a band at a time.
    /// </summary>
    public void Compose(Jbig2RegionBand band)
    {
        int patternHeight = 0;

        if (_patterns.Length > 0)
        {
            patternHeight = _patterns[0].Height;
        }

        var grayBits = new int[_gridWidth];
        var patternIndices = new int[_gridWidth];

        for (int bandTop = 0; bandTop < _height; bandTop += band.BandRows)
        {
            int rowCount = Math.Min(band.BandRows, _height - bandTop);
            Jbig2BitmapSpan rows = band.GetSpan().GetRows(band.NextRows(rowCount), rowCount);

            for (int mg = 0; mg < _gridHeight; mg++)
            {
                // The grid vector's Y is not negative, so the cell tops fall from the first cell of the grid row to its last.
                int rowOffsetY = _gridOffsetY + (mg * _gridVectorX);
                int firstCellY = rowOffsetY >> 8;
                int lastCellY = (rowOffsetY - ((_gridWidth - 1) * _gridVectorY)) >> 8;

                if (lastCellY >= bandTop + rowCount || firstCellY + patternHeight <= bandTop)
                {
                    continue;
                }

                GetPatternIndices(mg, grayBits, patternIndices);

                for (int ng = 0; ng < _gridWidth; ng++)
                {
                    int patternIndex = patternIndices[ng];

                    if (patternIndex < 0 || patternIndex >= _patterns.Length)
                    {
                        continue;
                    }

                    // Compute pattern position using grid vectors (1/256 pixel units)
                    int x = (_gridOffsetX + (mg * _gridVectorY) + (ng * _gridVectorX)) >> 8;
                    int y = (_gridOffsetY + (mg * _gridVectorX) - (ng * _gridVectorY)) >> 8;

                    rows.Composite(_patterns[patternIndex].GetSpan(), x, y - bandTop, _combinationOperator);
                }
            }
        }
    }

    /// <summary>
    /// Returns a bitmap of the region, rented from <paramref name="allocator"/>, with every cell's pattern composited.
    /// </summary>
    public Jbig2Bitmap CreateRegion(IJbig2MemoryAllocator allocator)
    {
        Jbig2Bitmap region = new(_width, _height, allocator, DefaultPixel);
        using Jbig2RegionBand band = new(region);
        Compose(band);

        return region;
    }

    /// <summary>
    /// Reads the pattern indices of grid row <paramref name="mg"/> from the Gray-coded planes (ITU-T T.88 Section 6.6.5.2).
    /// </summary>
    private void GetPatternIndices(int mg, int[] grayBits, int[] patternIndices)
    {
        // Gray-code to binary conversion (progressive XOR), one plane at a time over the grid row
        Array.Clear(grayBits, 0, _gridWidth);
        Array.Clear(patternIndices, 0, _gridWidth);

        for (int j = _planes.Length - 1; j >= 0; j--)
        {
            Jbig2BitmapSpan plane = _planes[j].GetSpan();

            for (int ng = 0; ng < _gridWidth; ng++)
            {
                grayBits[ng] ^= plane.GetPixel(ng, mg);
                patternIndices[ng] |= grayBits[ng] << j;
            }
        }
    }
}
