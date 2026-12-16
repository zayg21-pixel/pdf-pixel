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

        // TODO: [HIGH] Account for the reference grid origin. The image spans Xsiz - XOsiz by
        // Ysiz - YOsiz, but these take Xsiz and Ysiz whole, so an image whose origin is away from
        // zero comes out too large by the origin and its samples land at the wrong offset. The
        // tile grid needs the same treatment, since a tile starts at XTOsiz + index * XTsiz.
        // Covered by the failing baboon-offset-image and baboon-offset-tile corpus files.
        Width = parameters.ReduceDimension((int)header.Width);
        Height = parameters.ReduceDimension((int)header.Height);
        TileWidth = parameters.ReduceDimension((int)header.TileWidth);
        TileHeight = parameters.ReduceDimension((int)header.TileHeight);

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
    /// Gets the image width in samples, at the decoded resolution.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the image height in samples, at the decoded resolution.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the width of a tile in samples, at the decoded resolution.
    /// </summary>
    public int TileWidth { get; }

    /// <summary>
    /// Gets the height of a tile in samples, at the decoded resolution.
    /// </summary>
    public int TileHeight { get; }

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
