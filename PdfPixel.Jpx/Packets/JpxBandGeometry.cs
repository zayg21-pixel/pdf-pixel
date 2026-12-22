using PdfPixel.Jpx.Decoding;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Coordinate arithmetic for the resolution and subband grids of a tile, per ITU-T T.800 B.5.
/// </summary>
/// <remarks>
/// Every grid in JPEG 2000 is anchored at the origin of the reference grid, not at the origin
/// of the tile. A tile that does not start on a multiple of the relevant power of two therefore
/// has subbands whose first row and column are only partially covered by the leading code-block
/// of the partition. Deriving these bounds from a tile's width alone is only correct for a tile
/// at the origin, so every caller works from the tile's absolute coordinates instead.
/// </remarks>
internal static class JpxBandGeometry
{
    /// <summary>
    /// Returns the number of tile columns of the codestream of <paramref name="header"/>, per ITU-T T.800 B.3:
    /// ceil((Xsiz - XTOsiz) / XTsiz).
    /// </summary>
    public static int GetTilesHorizontal(JpxHeader header)
        => (int)JpxIntegerMath.CeilDivide((long)header.Width - header.TileOriginX, header.TileWidth);

    /// <summary>
    /// Returns the number of tile rows of the codestream of <paramref name="header"/>, per ITU-T T.800 B.3:
    /// ceil((Ysiz - YTOsiz) / YTsiz).
    /// </summary>
    public static int GetTilesVertical(JpxHeader header)
        => (int)JpxIntegerMath.CeilDivide((long)header.Height - header.TileOriginY, header.TileHeight);

    /// <summary>
    /// Returns the bounds of the tile at <paramref name="tileX"/>, <paramref name="tileY"/> of the tile grid on the
    /// reference grid, per ITU-T T.800 B.3: tx0 = max(XTOsiz + p * XTsiz, XOsiz), tx1 = min(XTOsiz + (p + 1) * XTsiz,
    /// Xsiz), and so on.
    /// </summary>
    public static JpxRectangle GetTileBounds(JpxHeader header, int tileX, int tileY)
    {
        long tileStartX = header.TileOriginX + ((long)tileX * header.TileWidth);
        long tileStartY = header.TileOriginY + ((long)tileY * header.TileHeight);
        var x0 = (int)Math.Max(tileStartX, header.OriginX);
        var y0 = (int)Math.Max(tileStartY, header.OriginY);
        var x1 = (int)Math.Min(tileStartX + header.TileWidth, header.Width);
        var y1 = (int)Math.Min(tileStartY + header.TileHeight, header.Height);

        return new JpxRectangle(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>
    /// Returns the number of decomposition levels <paramref name="decodingParameters"/> skip in the codestream of
    /// <paramref name="header"/>, at most the lowest number of decomposition levels of its components in any tile.
    /// </summary>
    public static int GetLevelsToSkip(JpxHeader header, in JpxDecodingParameters decodingParameters)
    {
        if (header.CodingStyle == null)
        {
            return decodingParameters.LevelsToSkip;
        }

        return Math.Min(decodingParameters.LevelsToSkip, header.GetMinimumDecompositionLevels());
    }

    /// <summary>
    /// Returns the bounds of <paramref name="component"/> within the tile at <paramref name="tileBounds"/>,
    /// on the component's own sample grid, per ITU-T T.800 B.3: tcx0 = ceil(tx0 / XRsiz), and so on.
    /// </summary>
    public static JpxRectangle GetTileComponentBounds(in JpxRectangle tileBounds, JpxComponent component)
    {
        int separationX = GetHorizontalSeparation(component);
        int separationY = GetVerticalSeparation(component);
        int x0 = JpxIntegerMath.CeilDivide(tileBounds.X, separationX);
        int y0 = JpxIntegerMath.CeilDivide(tileBounds.Y, separationY);

        return new JpxRectangle(
            x0,
            y0,
            JpxIntegerMath.CeilDivide(tileBounds.Right, separationX) - x0,
            JpxIntegerMath.CeilDivide(tileBounds.Bottom, separationY) - y0);
    }

    /// <summary>
    /// Returns the horizontal separation of <paramref name="component"/> (XRsiz), at least 1.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetHorizontalSeparation(JpxComponent component) => Math.Max((int)component.HorizontalSeparation, 1);

    /// <summary>
    /// Returns the vertical separation of <paramref name="component"/> (YRsiz), at least 1.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetVerticalSeparation(JpxComponent component) => Math.Max((int)component.VerticalSeparation, 1);

    /// <summary>
    /// Returns the start of the resolution grid containing the tile-component coordinate
    /// <paramref name="tileCoordinate"/> reduced by <paramref name="levels"/> decomposition levels.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetResolutionCoordinate(int tileCoordinate, int levels) => JpxIntegerMath.CeilShift(tileCoordinate, levels);

    /// <summary>
    /// Returns the horizontal band offset of a subband: 1 for the bands that carry the
    /// horizontal high-pass (HL and HH), 0 otherwise.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetBandOffsetX(int resolution, JpxSubbandType subbandType)
        => (resolution == 0 || subbandType == JpxSubbandType.LH) ? 0 : 1;

    /// <summary>
    /// Returns the vertical band offset of a subband: 1 for the bands that carry the
    /// vertical high-pass (LH and HH), 0 otherwise.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetBandOffsetY(int resolution, JpxSubbandType subbandType)
        => (resolution == 0 || subbandType == JpxSubbandType.HL) ? 0 : 1;

    /// <summary>
    /// Returns the number of decomposition levels a subband's coefficients are reduced by.
    /// The lowest resolution holds the residual LL band at the full decomposition depth;
    /// every other resolution holds detail bands one level coarser than the resolution below it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetBandLevel(int resolution, int decompositionLevels)
        => (resolution == 0) ? decompositionLevels : (decompositionLevels - resolution + 1);

    /// <summary>
    /// Maps a tile-component coordinate onto a subband's own coordinate grid.
    /// </summary>
    /// <param name="tileCoordinate">Tile-component coordinate of the tile edge.</param>
    /// <param name="bandLevel">Decomposition level of the subband, from <see cref="GetBandLevel"/>.</param>
    /// <param name="bandOffset">Band offset along this axis, 0 or 1.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetBandCoordinate(int tileCoordinate, int bandLevel, int bandOffset)
    {
        if (bandLevel == 0)
        {
            return tileCoordinate;
        }

        // tbx = ceil((tileCoordinate - 2^(bandLevel-1) * bandOffset) / 2^bandLevel)
        int shifted = tileCoordinate - (bandOffset << (bandLevel - 1));
        return JpxIntegerMath.CeilShift(shifted, bandLevel);
    }
}
