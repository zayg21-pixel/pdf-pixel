using PdfPixel.Jpx.Decoding;
using PdfPixel.Jpx.Packets;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx;

/// <summary>
/// Reads the tiles of a JPEG 2000 codestream into buffers, the selected channels of a sample packed together at
/// <see cref="JpxTileLayout.BitsPerComponent"/>, in the order of the channel selection. The working memory of a tile
/// is rented when it is read and given back when it is written.
/// </summary>
public sealed class JpxTileReader
{
    private readonly JpxTileProvider _tileProvider;
    private readonly IJpxMemoryAllocator _allocator;
    private readonly int[] _components;
    private readonly int[]?[] _paletteCodes;
    private readonly int[] _sampleBias;
    private readonly int[] _sampleShift;
    private readonly int[] _separationX;
    private readonly int[] _separationY;

    /// <summary>
    /// Initializes a reader of the codestream that follows <paramref name="header"/>.
    /// </summary>
    /// <param name="header">The parsed JPX header.</param>
    /// <param name="codestream">The codestream data, from the first SOT marker.</param>
    /// <param name="allocator">Allocator of the working memory.</param>
    /// <param name="decodingParameters">The resolution and the channels to read.</param>
    public JpxTileReader(JpxHeader header, in ReadOnlyMemory<byte> codestream, IJpxMemoryAllocator allocator, in JpxDecodingParameters decodingParameters = default)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        JpxDecodingParameters parameters = (decodingParameters.DescaleFactor >= 1) ? decodingParameters : JpxDecodingParameters.Default;

        _tileProvider = new JpxTileProvider(header, codestream, allocator, parameters);
        _allocator = allocator;
        Layout = new JpxTileLayout(header, parameters);

        int channelCount = Layout.SelectedChannels.Length;

        _components = new int[channelCount];
        _paletteCodes = new int[]?[channelCount];
        _sampleBias = new int[channelCount];
        _sampleShift = new int[channelCount];
        _separationX = new int[channelCount];
        _separationY = new int[channelCount];

        for (int index = 0; index < channelCount; index++)
        {
            JpxChannelMapping channel = Layout.SelectedChannels[index];
            JpxComponent componentInfo = header.Components[channel.ComponentIndex];

            if (channel.PaletteColumn != null)
            {
                _paletteCodes[index] = CreatePaletteCodes(channel.PaletteColumn, Layout.BitsPerComponent);
            }

            _components[index] = channel.ComponentIndex;
            _sampleBias[index] = (componentInfo.IsSigned) ? 1 << (componentInfo.PrecisionBits - 1) : 0;
            _sampleShift[index] = Layout.BitsPerComponent - componentInfo.PrecisionBits;
            _separationX[index] = JpxBandGeometry.GetHorizontalSeparation(componentInfo);
            _separationY[index] = JpxBandGeometry.GetVerticalSeparation(componentInfo);
        }
    }

    /// <summary>
    /// Gets the size, tile grid and sample layout the tiles are read with.
    /// </summary>
    public JpxTileLayout Layout { get; }

    /// <summary>
    /// Gets the number of tile columns.
    /// </summary>
    public int TilesHorizontal => _tileProvider.TilesHorizontal;

    /// <summary>
    /// Gets the number of tile rows.
    /// </summary>
    public int TilesVertical => _tileProvider.TilesVertical;

    /// <summary>
    /// Gets the number of tiles.
    /// </summary>
    public int TotalTiles => _tileProvider.TotalTiles;

    /// <summary>
    /// Returns the number of bytes <paramref name="width"/> packed samples take.
    /// </summary>
    public int GetRowBytes(int width) => ((width * _components.Length * Layout.BitsPerComponent) + 7) / 8;

    /// <summary>
    /// Decodes the tile at <paramref name="tileIndex"/> and writes its rows to <paramref name="destination"/>, one
    /// every <paramref name="rowStride"/> bytes, each from sample column <paramref name="sampleOffset"/>.
    /// </summary>
    /// <param name="tileIndex">Index of the tile, in row-major order.</param>
    /// <param name="destination">Receives the tile's rows.</param>
    /// <param name="rowStride">Bytes from one row of <paramref name="destination"/> to the next.</param>
    /// <param name="sampleOffset">The sample column of each row the tile's first sample is written at.</param>
    /// <param name="observer">Observer notified on progress.</param>
    public void ReadTile(int tileIndex, in Span<byte> destination, int rowStride, int sampleOffset, IJpxExecutionObserver? observer = default)
    {
        JpxRectangle bounds = Layout.GetTileBounds(tileIndex);

        using JpxTile tile = _tileProvider.CreateTile();
        using JpxScratchBuffer packedRowSamples = new(_allocator);
        using JpxScratchBuffer componentRowSamples = new(_allocator);
        using JpxScratchBuffer columnMapSamples = new(_allocator);

        _tileProvider.DecodeTile(tileIndex, tile, observer);

        int width = Math.Min(bounds.Width, tile.Width);
        int height = Math.Min(bounds.Height, tile.Height);

        if (width <= 0)
        {
            return;
        }

        Span<int> componentRows = componentRowSamples.Get<int>(width * _components.Length);
        Span<int> columnMaps = columnMapSamples.Get<int>(width * _components.Length);

        MapColumns(tile, width, columnMaps);

        for (int row = 0; row < height; row++)
        {
            Span<byte> rowBytes = destination.Slice(row * rowStride, rowStride);

            FillComponentRows(tile, row, width, columnMaps, componentRows);

            switch (Layout.BitsPerComponent)
            {
                case 8:
                {
                    WriteByteRow(componentRows, rowBytes, sampleOffset, width);
                    break;
                }
                case 16:
                {
                    WriteWordRow(componentRows, rowBytes, sampleOffset, width);
                    break;
                }
                default:
                {
                    WritePackedRow(componentRows, packedRowSamples, rowBytes, sampleOffset, width);
                    break;
                }
            }

            observer?.Notify();
        }
    }

    /// <summary>
    /// Returns the values of <paramref name="column"/> as unsigned codes of <paramref name="bitsPerComponent"/> bits: a
    /// signed column is biased by half its range, and a column whose precision differs is shifted by the difference.
    /// </summary>
    private static int[] CreatePaletteCodes(JpxPaletteColumn column, int bitsPerComponent)
    {
        long bias = (column.IsSigned) ? 1L << (column.PrecisionBits - 1) : 0;
        int shift = bitsPerComponent - column.PrecisionBits;
        var codes = new int[column.Values.Count];

        for (int entry = 0; entry < codes.Length; entry++)
        {
            long value = column.Values[entry] + bias;

            codes[entry] = (shift >= 0) ? (int)(value << shift) : (int)(value >> -shift);
        }

        return codes;
    }

    /// <summary>
    /// Brings a row of the channel at <paramref name="index"/> of the selection to unsigned codes at
    /// <see cref="JpxTileLayout.BitsPerComponent"/>, in place: palette indices are looked up, those outside the palette
    /// taking its nearest entry; otherwise a signed component is biased by half its range, and a component whose
    /// precision differs is shifted by the difference.
    /// </summary>
    private void AdjustRow(int index, in Span<int> samples)
    {
        int[]? paletteCodes = _paletteCodes[index];
        int bias = _sampleBias[index];
        int shift = _sampleShift[index];
        ref int firstSample = ref MemoryMarshal.GetReference(samples);

        if (paletteCodes != null)
        {
            int lastEntry = paletteCodes.Length - 1;
            ref int firstCode = ref MemoryMarshal.GetReference(paletteCodes.AsSpan());

            for (int column = 0; column < samples.Length; column++)
            {
                ref int sample = ref Unsafe.Add(ref firstSample, column);

                sample = Unsafe.Add(ref firstCode, Math.Min(Math.Max(sample, 0), lastEntry));
            }
        }
        else if (bias == 0 && shift == 0)
        {
            return;
        }
        else if (shift >= 0)
        {
            for (int column = 0; column < samples.Length; column++)
            {
                ref int sample = ref Unsafe.Add(ref firstSample, column);

                sample = (int)((uint)(sample + bias) << shift);
            }
        }
        else
        {
            int rightShift = -shift;

            for (int column = 0; column < samples.Length; column++)
            {
                ref int sample = ref Unsafe.Add(ref firstSample, column);

                sample = (int)((uint)(sample + bias) >> rightShift);
            }
        }
    }

    /// <summary>
    /// Maps each of the first <paramref name="width"/> pixel columns of <paramref name="tile"/> to the sample column of every
    /// selected channel's component that covers it, <paramref name="width"/> entries per channel: sample j of a component sits at
    /// reference grid column j * XRsiz (ITU-T T.800 B.2) and is replicated up to the next one, clamped to the tile's own samples.
    /// </summary>
    private void MapColumns(JpxTile tile, int width, in Span<int> columnMaps)
    {
        for (int index = 0; index < _components.Length; index++)
        {
            JpxRectangle componentBounds = tile.GetComponentBounds(_components[index]);
            Span<int> columnMap = columnMaps.Slice(index * width, width);
            int lastColumn = Math.Max(componentBounds.Width - 1, 0);

            for (int column = 0; column < width; column++)
            {
                int sourceColumn = ((tile.X + column) / _separationX[index]) - componentBounds.X;

                columnMap[column] = Math.Min(Math.Max(sourceColumn, 0), lastColumn);
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="componentRows"/> with pixel row <paramref name="row"/> of every selected channel of
    /// <paramref name="tile"/>, <paramref name="width"/> samples per channel, each stretched over the reference grid
    /// through <paramref name="columnMaps"/> and the same replication along the rows and brought to unsigned codes, then
    /// converted from sYCC when <see cref="JpxTileLayout.ConvertsYcc"/>.
    /// </summary>
    private void FillComponentRows(JpxTile tile, int row, int width, in ReadOnlySpan<int> columnMaps, in Span<int> componentRows)
    {
        for (int index = 0; index < _components.Length; index++)
        {
            Span<int> channelRow = componentRows.Slice(index * width, width);

            FillComponentRow(tile, index, row, columnMaps.Slice(index * width, width), channelRow);
            AdjustRow(index, channelRow);
        }

        if (Layout.ConvertsYcc)
        {
            JpxYccConverter.ConvertRow(
                componentRows.Slice(0, width),
                componentRows.Slice(width, width),
                componentRows.Slice(2 * width, width),
                Layout.BitsPerComponent);
        }
    }

    /// <summary>
    /// Fills <paramref name="destination"/> with pixel row <paramref name="row"/> of the component of the channel at
    /// <paramref name="index"/> of the selection, stretched over the reference grid through <paramref name="columnMap"/>
    /// and the same replication along the rows.
    /// </summary>
    private void FillComponentRow(JpxTile tile, int index, int row, in ReadOnlySpan<int> columnMap, in Span<int> destination)
    {
        int component = _components[index];
        JpxRectangle componentBounds = tile.GetComponentBounds(component);

        if (componentBounds.Width == 0 || componentBounds.Height == 0)
        {
            destination.Clear();
        }
        else
        {
            int sourceRow = ((tile.Y + row) / _separationY[index]) - componentBounds.Y;
            sourceRow = Math.Min(Math.Max(sourceRow, 0), componentBounds.Height - 1);

            ReadOnlySpan<int> source = tile.GetComponentData(component).Slice(sourceRow * componentBounds.Width, componentBounds.Width);

            if (_separationX[index] == 1 && destination.Length <= componentBounds.Width)
            {
                source.Slice(0, destination.Length).CopyTo(destination);
            }
            else
            {
                ref int sourceStart = ref MemoryMarshal.GetReference(source);
                ref int columnMapStart = ref MemoryMarshal.GetReference(columnMap);
                ref int destinationStart = ref MemoryMarshal.GetReference(destination);

                for (int column = 0; column < destination.Length; column++)
                {
                    Unsafe.Add(ref destinationStart, column) = Unsafe.Add(ref sourceStart, Unsafe.Add(ref columnMapStart, column));
                }
            }
        }
    }

    /// <summary>
    /// Writes <paramref name="width"/> samples of a tile row at 8 bits per component, from sample column
    /// <paramref name="sampleOffset"/> of <paramref name="row"/>.
    /// </summary>
    private void WriteByteRow(in ReadOnlySpan<int> componentRows, in Span<byte> row, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<byte> samples = row.Slice(sampleOffset * componentCount, width * componentCount);
        ref byte firstSample = ref MemoryMarshal.GetReference(samples);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = componentRows.Slice(index * width, width);
            ref int firstValue = ref MemoryMarshal.GetReference(plane);

            for (int column = 0; column < width; column++)
            {
                Unsafe.Add(ref firstSample, (column * componentCount) + index) = (byte)Unsafe.Add(ref firstValue, column);
            }
        }
    }

    /// <summary>
    /// Writes <paramref name="width"/> samples of a tile row at 16 bits per component, most significant byte first,
    /// from sample column <paramref name="sampleOffset"/> of <paramref name="row"/>.
    /// </summary>
    private void WriteWordRow(in ReadOnlySpan<int> componentRows, in Span<byte> row, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<byte> samples = row.Slice(sampleOffset * componentCount * 2, width * componentCount * 2);
        ref byte firstSample = ref MemoryMarshal.GetReference(samples);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = componentRows.Slice(index * width, width);
            ref int firstValue = ref MemoryMarshal.GetReference(plane);

            for (int column = 0; column < width; column++)
            {
                int value = Unsafe.Add(ref firstValue, column);
                int offset = ((column * componentCount) + index) * 2;

                Unsafe.Add(ref firstSample, offset) = (byte)(value >> 8);
                Unsafe.Add(ref firstSample, offset + 1) = (byte)value;
            }
        }
    }

    /// <summary>
    /// Writes <paramref name="width"/> samples of a tile row packed at <see cref="JpxTileLayout.BitsPerComponent"/>, most significant
    /// bit first, from sample column <paramref name="sampleOffset"/> of <paramref name="row"/>. The bits of the first
    /// and last bytes outside the samples are kept.
    /// </summary>
    private void WritePackedRow(in ReadOnlySpan<int> componentRows, JpxScratchBuffer interleavedSamples, in Span<byte> row, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<int> interleaved = interleavedSamples.Get<int>(width * componentCount);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = componentRows.Slice(index * width, width);

            for (int column = 0; column < width; column++)
            {
                interleaved[(column * componentCount) + index] = plane[column];
            }
        }

        int bitsPerComponent = Layout.BitsPerComponent;
        uint codeMask = (1u << bitsPerComponent) - 1u;
        int bitPosition = sampleOffset * componentCount * bitsPerComponent;
        int byteIndex = bitPosition >> 3;
        int pendingBits = bitPosition & 7;
        uint pending = (uint)row[byteIndex] >> (8 - pendingBits);

        for (int sample = 0; sample < interleaved.Length; sample++)
        {
            pending = (pending << bitsPerComponent) | ((uint)interleaved[sample] & codeMask);
            pendingBits += bitsPerComponent;

            while (pendingBits >= 8)
            {
                pendingBits -= 8;
                row[byteIndex] = (byte)(pending >> pendingBits);
                byteIndex++;
            }
        }

        if (pendingBits > 0)
        {
            int keptMask = 0xFF >> pendingBits;

            row[byteIndex] = (byte)(((pending << (8 - pendingBits)) & 0xFF) | (uint)(row[byteIndex] & keptMask));
        }
    }
}
