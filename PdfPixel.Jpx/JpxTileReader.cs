using PdfPixel.Jpx.Decoding;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx;

/// <summary>
/// Reads the tiles of a JPEG 2000 codestream into buffers, the selected components of a sample packed together at
/// <see cref="JpxTileLayout.BitsPerComponent"/>, in the order of the component selection. The working memory of a tile
/// is rented when it is read and given back when it is written.
/// </summary>
public sealed class JpxTileReader
{
    private readonly JpxTileProvider _tileProvider;
    private readonly IJpxMemoryAllocator _allocator;
    private readonly int[] _components;
    private readonly int[] _sampleBias;
    private readonly int[] _sampleShift;

    /// <summary>
    /// Initializes a reader of the codestream that follows <paramref name="header"/>.
    /// </summary>
    /// <param name="header">The parsed JPX header.</param>
    /// <param name="codestream">The codestream data, from the first SOT marker.</param>
    /// <param name="allocator">Allocator of the working memory.</param>
    /// <param name="decodingParameters">The resolution and the components to reconstruct.</param>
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

        IReadOnlyList<int> componentSelection = _tileProvider.ComponentSelection;
        int componentCount = componentSelection.Count;

        _components = new int[componentCount];

        for (int index = 0; index < componentCount; index++)
        {
            _components[index] = componentSelection[index];
        }

        _sampleBias = new int[componentCount];
        _sampleShift = new int[componentCount];

        for (int index = 0; index < componentCount; index++)
        {
            JpxComponent componentInfo = header.Components[_components[index]];

            _sampleBias[index] = (componentInfo.IsSigned) ? 1 << (componentInfo.PrecisionBits - 1) : 0;
            _sampleShift[index] = Layout.BitsPerComponent - componentInfo.PrecisionBits;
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
    /// Returns the samples the tile at <paramref name="tileIndex"/> covers, at the decoded resolution.
    /// </summary>
    public JpxRectangle GetTileBounds(int tileIndex)
    {
        int x = (tileIndex % TilesHorizontal) * Layout.TileWidth;
        int y = (tileIndex / TilesHorizontal) * Layout.TileHeight;

        return new JpxRectangle(x, y, Math.Min(Layout.TileWidth, Layout.Width - x), Math.Min(Layout.TileHeight, Layout.Height - y));
    }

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
        JpxRectangle bounds = GetTileBounds(tileIndex);

        using JpxTile tile = _tileProvider.CreateTile();
        using JpxScratchBuffer packedRowSamples = new(_allocator);

        _tileProvider.DecodeTile(tileIndex, tile, observer);

        int width = Math.Min(bounds.Width, tile.Width);
        int height = Math.Min(bounds.Height, tile.Height);

        if (width <= 0)
        {
            return;
        }

        AdjustSamples(tile, tile.Width * height);

        for (int row = 0; row < height; row++)
        {
            Span<byte> rowBytes = destination.Slice(row * rowStride, rowStride);
            int sampleRowOffset = row * tile.Width;

            switch (Layout.BitsPerComponent)
            {
                case 8:
                {
                    WriteByteRow(tile, rowBytes, sampleRowOffset, sampleOffset, width);
                    break;
                }
                case 16:
                {
                    WriteWordRow(tile, rowBytes, sampleRowOffset, sampleOffset, width);
                    break;
                }
                default:
                {
                    WritePackedRow(tile, packedRowSamples, rowBytes, sampleRowOffset, sampleOffset, width);
                    break;
                }
            }

            observer?.Notify();
        }
    }

    /// <summary>
    /// Brings the first <paramref name="sampleCount"/> samples of every selected component of <paramref name="tile"/> to unsigned codes at
    /// <see cref="JpxTileLayout.BitsPerComponent"/>, in place: a signed component is biased by half its range, and a component
    /// whose precision differs is shifted by the difference. A component selected twice is adjusted once.
    /// </summary>
    private void AdjustSamples(JpxTile tile, int sampleCount)
    {
        for (int index = 0; index < _components.Length; index++)
        {
            int bias = _sampleBias[index];
            int shift = _sampleShift[index];

            if ((bias == 0 && shift == 0) || IsSelectedEarlier(index))
            {
                continue;
            }

            Span<int> plane = tile.GetComponentData(_components[index]).Slice(0, sampleCount);

            if (shift >= 0)
            {
                for (int sample = 0; sample < plane.Length; sample++)
                {
                    plane[sample] = (int)((uint)(plane[sample] + bias) << shift);
                }
            }
            else
            {
                int rightShift = -shift;

                for (int sample = 0; sample < plane.Length; sample++)
                {
                    plane[sample] = (int)((uint)(plane[sample] + bias) >> rightShift);
                }
            }
        }
    }

    /// <summary>
    /// Whether the component at <paramref name="index"/> of the selection is also selected before it.
    /// </summary>
    private bool IsSelectedEarlier(int index)
    {
        for (int earlier = 0; earlier < index; earlier++)
        {
            if (_components[earlier] == _components[index])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Writes <paramref name="width"/> samples of a tile row at 8 bits per component, from sample column
    /// <paramref name="sampleOffset"/> of <paramref name="row"/>.
    /// </summary>
    private void WriteByteRow(JpxTile tile, in Span<byte> row, int sampleRowOffset, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<byte> samples = row.Slice(sampleOffset * componentCount, width * componentCount);
        ref byte firstSample = ref MemoryMarshal.GetReference(samples);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = tile.GetComponentData(_components[index]).Slice(sampleRowOffset, width);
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
    private void WriteWordRow(JpxTile tile, in Span<byte> row, int sampleRowOffset, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<byte> samples = row.Slice(sampleOffset * componentCount * 2, width * componentCount * 2);
        ref byte firstSample = ref MemoryMarshal.GetReference(samples);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = tile.GetComponentData(_components[index]).Slice(sampleRowOffset, width);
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
    private void WritePackedRow(JpxTile tile, JpxScratchBuffer interleavedSamples, in Span<byte> row, int sampleRowOffset, int sampleOffset, int width)
    {
        int componentCount = _components.Length;
        Span<int> interleaved = interleavedSamples.Get<int>(width * componentCount);

        for (int index = 0; index < componentCount; index++)
        {
            ReadOnlySpan<int> plane = tile.GetComponentData(_components[index]).Slice(sampleRowOffset, width);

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
