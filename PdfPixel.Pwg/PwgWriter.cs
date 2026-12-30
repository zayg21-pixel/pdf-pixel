using PdfPixel.Pwg.Encoding;
using System;
using System.IO;

namespace PdfPixel.Pwg;

/// <summary>
/// Writes a PWG Raster file, the format of driverless printing, page by page and each page row by row from interleaved
/// samples of <see cref="PwgPageInfo.BitDepth"/> bits, packed MSB-first with 16-bit samples big-endian.
/// </summary>
public sealed class PwgWriter
{
    private static readonly byte[] Signature = [(byte)'R', (byte)'a', (byte)'S', (byte)'2'];

    private readonly Stream _destination;
    private readonly int? _totalPageCount;
    private PwgRowCompressor? _rows;

    /// <summary>
    /// Initializes a writer and writes the start of the file.
    /// </summary>
    /// <param name="destination">Stream the file is written to, left open.</param>
    /// <param name="parameters">How the file is written.</param>
    public PwgWriter(Stream destination, PwgWritingParameters parameters)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        _destination = destination ?? throw new ArgumentNullException(nameof(destination));
        _totalPageCount = parameters.TotalPageCount;
        _destination.Write(Signature, 0, Signature.Length);
    }

    /// <summary>
    /// Gets the page being written, or <see langword="null"/> between pages.
    /// </summary>
    public PwgPageInfo? Page { get; private set; }

    /// <summary>
    /// Gets the length of a row of the page being written, in bytes.
    /// </summary>
    public int RowBytes { get; private set; }

    /// <summary>
    /// Gets the number of rows the page being written still needs.
    /// </summary>
    public int RemainingRows { get; private set; }

    /// <summary>
    /// Begins a page.
    /// </summary>
    /// <param name="info">The page, not changed until it ends.</param>
    /// <exception cref="ArgumentException">The file cannot hold a value of the page.</exception>
    /// <exception cref="InvalidOperationException">The page before has not ended.</exception>
    public void BeginPage(PwgPageInfo info)
    {
        if (info == null)
        {
            throw new ArgumentNullException(nameof(info));
        }

        if (Page != null)
        {
            throw new InvalidOperationException("The page before has not ended.");
        }

        PwgLayout.Validate(info);

        byte[] header = PwgPageHeader.Create(info, _totalPageCount);
        _destination.Write(header, 0, header.Length);

        Page = info;
        RowBytes = PwgLayout.GetRowBytes(info.Width, info.BitDepth, info.ColorType);
        RemainingRows = info.Height;
        _rows = new PwgRowCompressor(_destination, RowBytes, PwgLayout.GetColorBytes(info.BitDepth, info.ColorType));
    }

    /// <summary>
    /// Writes the next row of the page.
    /// </summary>
    /// <param name="row">Samples of the row, <see cref="RowBytes"/> long.</param>
    /// <exception cref="ArgumentException">The row has another length.</exception>
    /// <exception cref="InvalidOperationException">No page has begun, or it has all its rows.</exception>
    public void WriteRow(in ReadOnlySpan<byte> row)
    {
        if (_rows == null)
        {
            throw new InvalidOperationException("No page has begun.");
        }

        if (RemainingRows == 0)
        {
            throw new InvalidOperationException("The page has all its rows.");
        }

        if (row.Length != RowBytes)
        {
            throw new ArgumentException($"The row holds {row.Length} bytes, rows of the page {RowBytes}.", nameof(row));
        }

        _rows.WriteRow(row);
        RemainingRows--;
    }

    /// <summary>
    /// Ends the page.
    /// </summary>
    /// <exception cref="InvalidOperationException">No page has begun, or rows of it are missing.</exception>
    public void EndPage()
    {
        if (_rows == null)
        {
            throw new InvalidOperationException("No page has begun.");
        }

        if (RemainingRows > 0)
        {
            throw new InvalidOperationException($"The page misses its last {RemainingRows} rows.");
        }

        _rows.Flush();
        _rows = null;
        Page = null;
        RowBytes = 0;
    }
}
