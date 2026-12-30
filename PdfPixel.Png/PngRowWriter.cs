using PdfPixel.Png.Decoding;
using PdfPixel.Png.Encoding;
using PdfPixel.Png.Parsing;
using PdfPixel.Png.Streams;
using System;
using System.IO;

namespace PdfPixel.Png;

/// <summary>
/// Writes a PNG file row by row from interleaved samples of <see cref="PngImageInfo.BitDepth"/> bits, packed MSB-first
/// with 16-bit samples big-endian. Indexed-color images take palette indices.
/// </summary>
public sealed class PngRowWriter : IDisposable
{
    private readonly PngChunkWriter _chunks;
    private readonly PngImageDataWriteStream _imageData;
    private readonly PngZlibEncoder _encoder;
    private readonly PngRowFilter _filter;
    private readonly int _width;
    private readonly int _height;
    private readonly int _bitsPerPixel;
    private readonly byte[] _row;
    private IPngMemory? _storedRows;

    /// <summary>
    /// Initializes a writer and writes the chunks <paramref name="info"/> carries.
    /// </summary>
    /// <param name="destination">Stream the file is written to, left open.</param>
    /// <param name="info">Image header and chunks to write; transparency and background are written in the form
    /// of the color type.</param>
    /// <param name="parameters">How the image is written.</param>
    /// <exception cref="ArgumentException">An indexed-color image has no palette, or an ICC profile has no valid name.</exception>
    /// <exception cref="InvalidDataException">The size, bit depth and color type form no valid image header.</exception>
    public PngRowWriter(Stream destination, PngImageInfo info, PngWritingParameters parameters)
    {
        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        if (info == null)
        {
            throw new ArgumentNullException(nameof(info));
        }

        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        PngLayout.ValidateHeader(info.Width, info.Height, info.BitDepth, info.ColorType);

        if (info.ColorType == PngColorType.IndexedColor && info.Palette == null)
        {
            throw new ArgumentException("Indexed-color image info has no palette.", nameof(info));
        }

        _width = info.Width;
        _height = info.Height;
        _bitsPerPixel = PngLayout.GetBitsPerPixel(info.BitDepth, info.ColorType);
        RowBytes = PngLayout.GetRowBytes(_width, _bitsPerPixel);
        _row = new byte[RowBytes];

        bool isAdaptive = parameters.UseAdaptiveFiltering
            && info.ColorType != PngColorType.IndexedColor
            && info.BitDepth >= 8;

        _chunks = new PngChunkWriter(destination);
        _chunks.WriteHeader(info, parameters.CompressionLevel);
        _imageData = new PngImageDataWriteStream(_chunks);
        _encoder = new PngZlibEncoder(_imageData, parameters.CompressionLevel);
        _filter = new PngRowFilter(isAdaptive, PngLayout.GetFilterBytesPerPixel(_bitsPerPixel), RowBytes);

        if (info.InterlaceMethod == PngInterlaceMethod.Adam7)
        {
            _storedRows = parameters.Allocator.Rent(checked(_height * RowBytes));
        }
    }

    /// <summary>
    /// Byte length of each row.
    /// </summary>
    public int RowBytes { get; }

    /// <summary>
    /// Zero-based index of the next row to be written.
    /// </summary>
    public int CurrentRow { get; private set; }

    /// <summary>
    /// Writes the next image row.
    /// </summary>
    /// <param name="row">The samples of the row, at least <see cref="RowBytes"/> long.</param>
    /// <exception cref="ArgumentException">The row is shorter than <see cref="RowBytes"/>.</exception>
    /// <exception cref="InvalidOperationException">Every row of the image is already written.</exception>
    public void WriteRow(in ReadOnlySpan<byte> row)
    {
        if (CurrentRow >= _height)
        {
            throw new InvalidOperationException("Every row of the image is already written.");
        }

        if (row.Length < RowBytes)
        {
            throw new ArgumentException($"Row holds {row.Length} bytes, expected {RowBytes}.", nameof(row));
        }

        ReadOnlySpan<byte> samples = row.Slice(0, RowBytes);

        if (_storedRows != null)
        {
            samples.CopyTo(_storedRows.Span.Slice(CurrentRow * RowBytes, RowBytes));
        }
        else
        {
            samples.CopyTo(_row);
            WriteFilteredRow(RowBytes);
        }

        CurrentRow++;
    }

    /// <summary>
    /// Ends the file after its last row.
    /// </summary>
    /// <exception cref="InvalidOperationException">Rows of the image are missing.</exception>
    public void Finish()
    {
        if (CurrentRow < _height)
        {
            throw new InvalidOperationException($"Only {CurrentRow} of {_height} rows are written.");
        }

        if (_storedRows != null)
        {
            WritePasses(_storedRows.Span);
        }

        _encoder.Finish();
        _imageData.Flush();
        _chunks.WriteChunk(PngChunkType.ImageEnd, []);
    }

    /// <summary>
    /// Gives back the memory of the writer; no further row can be written.
    /// </summary>
    public void Dispose()
    {
        _encoder.Dispose();
        _imageData.Dispose();
        _storedRows?.Dispose();
        _storedRows = null;
    }

    private void WritePasses(in ReadOnlySpan<byte> storedRows)
    {
        for (int pass = 0; pass < PngAdam7.PassCount; pass++)
        {
            int passWidth = PngAdam7.GetPassWidth(pass, _width);
            int passHeight = PngAdam7.GetPassHeight(pass, _height);

            if (passWidth == 0 || passHeight == 0)
            {
                continue;
            }

            int passRowBytes = PngLayout.GetRowBytes(passWidth, _bitsPerPixel);
            _filter.Reset();

            for (int passRow = 0; passRow < passHeight; passRow++)
            {
                int sourceRow = PngAdam7.StartY[pass] + (passRow * PngAdam7.StepY[pass]);
                ReadOnlySpan<byte> source = storedRows.Slice(sourceRow * RowBytes, RowBytes);

                Array.Clear(_row, 0, passRowBytes);
                for (int pixel = 0; pixel < passWidth; pixel++)
                {
                    int sourceColumn = PngAdam7.StartX[pass] + (pixel * PngAdam7.StepX[pass]);
                    PngPixelCopy.Copy(source, sourceColumn, _row, pixel, _bitsPerPixel);
                }

                WriteFilteredRow(passRowBytes);
            }
        }
    }

    private void WriteFilteredRow(int rowBytes) => _encoder.Write(_filter.Filter(_row, rowBytes), 0, rowBytes + 1);
}
