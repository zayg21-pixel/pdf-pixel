using PdfPixel.Jpx.Packets;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// The size, tile grid and sample layout a codestream is read with at a resolution and component selection.
/// </summary>
public sealed class JpxTileLayout
{
    private readonly int[] _components;
    private readonly int[] _tileColumnStarts;
    private readonly int[] _tileRowStarts;

    /// <summary>
    /// Initializes the layout of the codestream that follows <paramref name="header"/>, read with
    /// <paramref name="decodingParameters"/>.
    /// </summary>
    /// <param name="header">The parsed JPX header.</param>
    /// <param name="decodingParameters">The resolution and the components to reconstruct.</param>
    public JpxTileLayout(JpxHeader header, in JpxDecodingParameters decodingParameters = default)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        JpxDecodingParameters parameters = (decodingParameters.DescaleFactor >= 1) ? decodingParameters : JpxDecodingParameters.Default;
        int levelsToSkip = JpxBandGeometry.GetLevelsToSkip(header, parameters);

        _tileColumnStarts = GetTileStarts(header.OriginX, header.Width, header.TileOriginX, header.TileWidth, JpxBandGeometry.GetTilesHorizontal(header), levelsToSkip);
        _tileRowStarts = GetTileStarts(header.OriginY, header.Height, header.TileOriginY, header.TileHeight, JpxBandGeometry.GetTilesVertical(header), levelsToSkip);
        Width = _tileColumnStarts[_tileColumnStarts.Length - 1];
        Height = _tileRowStarts[_tileRowStarts.Length - 1];
        TileWidth = JpxBandGeometry.GetResolutionCoordinate((int)header.TileWidth, levelsToSkip);
        TileHeight = JpxBandGeometry.GetResolutionCoordinate((int)header.TileHeight, levelsToSkip);

        _components = JpxTileProvider.ResolveComponentSelection(header, parameters);
        int precisionBits = 0;

        for (int index = 0; index < _components.Length; index++)
        {
            precisionBits = Math.Max(precisionBits, header.Components[_components[index]].PrecisionBits);
        }

        BitsPerComponent = Math.Min(16, Math.Max(1, precisionBits));
        ConvertsYcc = ResolveYccConversion(header, _components, parameters.YccMode);
    }

    /// <summary>
    /// Gets the image width in samples, at the decoded resolution: from the image origin on the reference grid to its
    /// end.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the image height in samples, at the decoded resolution: from the image origin on the reference grid to its
    /// end.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the codestream's tile width at the decoded resolution, which no tile exceeds.
    /// </summary>
    public int TileWidth { get; }

    /// <summary>
    /// Gets the codestream's tile height at the decoded resolution, which no tile exceeds.
    /// </summary>
    public int TileHeight { get; }

    /// <summary>
    /// Gets the number of tile columns.
    /// </summary>
    public int TilesHorizontal => _tileColumnStarts.Length - 1;

    /// <summary>
    /// Gets the number of tile rows.
    /// </summary>
    public int TilesVertical => _tileRowStarts.Length - 1;

    /// <summary>
    /// Gets the first sample column of each tile column, then <see cref="Width"/>.
    /// </summary>
    public IReadOnlyList<int> TileColumnStarts => _tileColumnStarts;

    /// <summary>
    /// Gets the first sample row of each tile row, then <see cref="Height"/>.
    /// </summary>
    public IReadOnlyList<int> TileRowStarts => _tileRowStarts;

    /// <summary>
    /// Gets the components read, by index in the codestream, in the order they are packed.
    /// </summary>
    public IReadOnlyList<int> ComponentSelection => _components;

    /// <summary>
    /// Gets the number of components packed per sample.
    /// </summary>
    public int ComponentCount => _components.Length;

    /// <summary>
    /// Gets the bit depth components are packed at: the largest precision of the selected components, at most 16.
    /// </summary>
    public int BitsPerComponent { get; }

    /// <summary>
    /// Gets whether the first three components are converted from sYCC to RGB before they are packed.
    /// </summary>
    public bool ConvertsYcc { get; }

    /// <summary>
    /// Returns the samples the tile at <paramref name="tileIndex"/>, in row-major order, covers.
    /// </summary>
    public JpxRectangle GetTileBounds(int tileIndex)
    {
        int column = tileIndex % TilesHorizontal;
        int row = tileIndex / TilesHorizontal;
        int x = _tileColumnStarts[column];
        int y = _tileRowStarts[row];

        return new JpxRectangle(x, y, _tileColumnStarts[column + 1] - x, _tileRowStarts[row + 1] - y);
    }

    /// <summary>
    /// Returns the first sample of each of <paramref name="tileCount"/> tiles along one axis, then the image size, at
    /// <paramref name="levelsToSkip"/> levels below full resolution: the image spans <paramref name="origin"/> to
    /// <paramref name="end"/> on the reference grid, and tile p starts at
    /// max(<paramref name="tileOrigin"/> + p * <paramref name="tileSize"/>, <paramref name="origin"/>) (ITU-T T.800 B.3),
    /// each reduced as ceil(x / 2^levels).
    /// </summary>
    private static int[] GetTileStarts(uint origin, uint end, uint tileOrigin, uint tileSize, int tileCount, int levelsToSkip)
    {
        int imageStart = JpxBandGeometry.GetResolutionCoordinate((int)origin, levelsToSkip);
        var starts = new int[tileCount + 1];

        for (int tile = 0; tile < tileCount; tile++)
        {
            long tileStart = Math.Max(tileOrigin + ((long)tile * tileSize), origin);

            starts[tile] = JpxBandGeometry.GetResolutionCoordinate((int)tileStart, levelsToSkip) - imageStart;
        }

        starts[tileCount] = JpxBandGeometry.GetResolutionCoordinate((int)end, levelsToSkip) - imageStart;

        return starts;
    }

    /// <summary>
    /// Whether the first three components are converted from sYCC: never unless they are the first three selected, in
    /// order, otherwise as <paramref name="yccMode"/> asks.
    /// </summary>
    private static bool ResolveYccConversion(JpxHeader header, int[] components, JpxYccMode yccMode)
    {
        if (components.Length < 3 || components[0] != 0 || components[1] != 1 || components[2] != 2)
        {
            return false;
        }

        switch (yccMode)
        {
            case JpxYccMode.Default:
            {
                return IsYccData(header);
            }
            case JpxYccMode.NoYcc:
            {
                return false;
            }
            case JpxYccMode.ForceYcc:
            {
                return true;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(yccMode), yccMode, "Unknown sYCC conversion mode.");
            }
        }
    }

    /// <summary>
    /// Whether the samples of the codestream are sYCC: its colr specification of highest precedence is enumerated
    /// color space 18, or, without colr specifications, it has three components, the first at full rate and the other
    /// two subsampled 2:1 horizontally, and alike vertically at 1:1 or 2:1.
    /// </summary>
    private static bool IsYccData(JpxHeader header)
    {
        JpxColorSpecification? preferred = null;

        foreach (JpxColorSpecification specification in header.ColorSpecifications)
        {
            if (preferred == null || specification.Precedes(preferred))
            {
                preferred = specification;
            }
        }

        if (preferred != null)
        {
            return preferred.Method == JpxColorSpecificationMethod.Enumerated
                && preferred.EnumeratedColorSpace == JpxEnumeratedColorSpace.StandardYcc;
        }
        else
        {
            // A codestream without colr box defines no color space, and ISO 32000-2 7.4.9 then reads its three
            // components as DeviceRGB. OpenJPEG's opj_decompress and PDFium read 4:2:2 and 4:2:0 sampling as sYCC
            // instead; read as DeviceRGB, an sYCC image shows its luma as red and its chroma differences as green and
            // blue.
            if (header.ComponentCount != 3)
            {
                return false;
            }

            JpxComponent luma = header.Components[0];
            JpxComponent blueDifference = header.Components[1];
            JpxComponent redDifference = header.Components[2];
            int verticalChromaSeparation = JpxBandGeometry.GetVerticalSeparation(blueDifference);

            return JpxBandGeometry.GetHorizontalSeparation(luma) == 1
                && JpxBandGeometry.GetVerticalSeparation(luma) == 1
                && JpxBandGeometry.GetHorizontalSeparation(blueDifference) == 2
                && JpxBandGeometry.GetHorizontalSeparation(redDifference) == 2
                && (verticalChromaSeparation == 1 || verticalChromaSeparation == 2)
                && JpxBandGeometry.GetVerticalSeparation(redDifference) == verticalChromaSeparation;
        }
    }
}
