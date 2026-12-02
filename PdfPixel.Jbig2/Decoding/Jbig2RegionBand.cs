using System;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// The rows a region decoder writes: the whole region, or a band of rows composited onto a target as it fills, with
/// the rows above it the decoder still reads kept on top.
/// </summary>
internal sealed class Jbig2RegionBand : IDisposable
{
    /// <summary>
    /// The bytes of the rows a band holds at most, the context rows aside.
    /// </summary>
    private const int BandBytes = 1024 * 1024;

    private readonly Jbig2Bitmap _rows;
    private readonly Jbig2Bitmap? _target;
    private readonly int _targetX;
    private readonly int _targetY;
    private readonly Jbig2CombinationOperator _combinationOperator;
    private readonly int _contextRows;
    private readonly int _flushLag;
    private readonly byte _defaultPixel;
    private int _nextRow;
    private int _bandTop;

    /// <summary>
    /// Initializes rows over the whole <paramref name="region"/>, which stays the caller's.
    /// </summary>
    public Jbig2RegionBand(Jbig2Bitmap region)
    {
        _rows = region;
        BandRows = region.Height;
    }

    /// <summary>
    /// Initializes a band for a region of <paramref name="width"/> by <paramref name="height"/> pixels composited onto
    /// <paramref name="target"/> at <paramref name="x"/>,<paramref name="y"/> with <paramref name="combinationOperator"/>,
    /// its rows starting as <paramref name="defaultPixel"/>, keeping the <paramref name="contextRows"/> rows above each
    /// band, which read as 0 above the region, and holding back the last <paramref name="flushLag"/> rows written, which
    /// the decoder still reads from the target.
    /// </summary>
    public Jbig2RegionBand(
        Jbig2Bitmap target,
        int x,
        int y,
        Jbig2CombinationOperator combinationOperator,
        int width,
        int height,
        byte defaultPixel,
        int contextRows,
        int flushLag,
        IJbig2MemoryAllocator allocator)
    {
        BandRows = Math.Min(height, Math.Max(1, BandBytes / Jbig2Bitmap.GetStride(width)));

        _rows = new Jbig2Bitmap(width, contextRows + flushLag + BandRows, allocator);
        _target = target;
        _targetX = x;
        _targetY = y;
        _combinationOperator = combinationOperator;
        _defaultPixel = defaultPixel;
        _contextRows = contextRows;
        _flushLag = flushLag;
        _nextRow = contextRows;
        FillRows(contextRows);
    }

    /// <summary>
    /// Gets the most rows one <see cref="NextRows"/> call returns.
    /// </summary>
    public int BandRows { get; }

    /// <summary>
    /// Returns the rows; row indexes from <see cref="NextRows"/> address them, and the rows above a row are the
    /// region's rows above it.
    /// </summary>
    public Jbig2BitmapSpan GetSpan() => _rows.GetSpan();

    /// <summary>
    /// Returns the index of the first of the next <paramref name="count"/> rows to write, at most
    /// <see cref="BandRows"/>; once the band has no room for them, the rows before are composited onto the target first.
    /// </summary>
    public int NextRows(int count)
    {
        if (_nextRow + count > _rows.Height)
        {
            Flush(_nextRow - _contextRows - _flushLag);
            SlideRows();
        }

        int firstRow = _nextRow;
        _nextRow += count;

        return firstRow;
    }

    /// <summary>
    /// Composites the rows written and not composited yet onto the target.
    /// </summary>
    public void Finish() => Flush(_nextRow - _contextRows);

    /// <summary>
    /// Composites the first <paramref name="rowCount"/> rows after the context rows onto the target.
    /// </summary>
    private void Flush(int rowCount)
    {
        if (_target == null || rowCount <= 0)
        {
            return;
        }

        _target.GetSpan().Composite(GetSpan().GetRows(_contextRows, rowCount), _targetX, _targetY + _bandTop, _combinationOperator);
        _bandTop += rowCount;
    }

    /// <summary>
    /// Moves the rows held back and the context rows above them to the top, and starts the rows after them anew.
    /// </summary>
    private void SlideRows()
    {
        int stride = _rows.Stride;
        Span<byte> data = GetSpan().Data;
        int keptRows = _contextRows + _flushLag;
        int keptBytes = keptRows * stride;

        data.Slice((_nextRow * stride) - keptBytes, keptBytes).CopyTo(data);
        _nextRow = keptRows;
        FillRows(keptRows);
    }

    /// <summary>
    /// Sets the rows from <paramref name="firstRow"/> on to the default pixel.
    /// </summary>
    private void FillRows(int firstRow)
    {
        Span<byte> bandData = GetSpan().Data.Slice(firstRow * _rows.Stride);

        if (_defaultPixel != 0)
        {
            bandData.Fill(0xFF);
        }
        else
        {
            bandData.Clear();
        }
    }

    /// <summary>
    /// Gives back the memory of a band; rows over a whole region stay the caller's.
    /// </summary>
    public void Dispose()
    {
        if (_target != null)
        {
            _rows.Dispose();
        }
    }
}
