using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// Parameters controlling JPEG 2000 decoding resolution.
/// Allows decoding at reduced resolution by skipping DWT decomposition levels,
/// which is significantly faster and uses less memory than full-resolution decoding
/// followed by downscaling.
/// </summary>
public readonly struct JpxDecodingParameters
{
    /// <summary>
    /// The resolution reduction factor, expressed as a power of 2.
    /// <list type="bullet">
    ///   <item><description>1 — full resolution (no reduction).</description></item>
    ///   <item><description>2 — half resolution (skip 1 DWT level).</description></item>
    ///   <item><description>4 — quarter resolution (skip 2 DWT levels).</description></item>
    /// </list>
    /// Must be a power of 2 and at least 1.
    /// </summary>
    public int DescaleFactor { get; }

    /// <summary>
    /// The number of finest DWT decomposition levels to skip during inverse transform.
    /// Computed as <c>log2(<see cref="DescaleFactor"/>)</c>.
    /// </summary>
    public int LevelsToSkip { get; }

    /// <summary>
    /// The channels that are read, by index in <see cref="JpxHeader.ChannelMappings"/>, each once, in the order they are
    /// output. Components no selected channel is made from are never entropy decoded, transformed or allocated. Null
    /// means every channel, the one the cdef box declares as opacity last.
    /// </summary>
    public IReadOnlyList<int>? ChannelSelection { get; }

    /// <summary>
    /// Whether the image's palette, when it has one, is applied. Otherwise the components of the codestream are read,
    /// palette indices among them, each component the channel of its index.
    /// </summary>
    public bool ApplyPalette { get; }

    /// <summary>
    /// Controls sYCC→RGB conversion of the first three channels.
    /// </summary>
    public JpxYccMode YccMode { get; }

    /// <summary>
    /// Default parameters representing full-resolution decoding of the entire image.
    /// </summary>
    public static JpxDecodingParameters Default { get; } = new(1);

    /// <summary>
    /// Initializes decoding parameters with the given descale factor, channel selection and sYCC conversion.
    /// </summary>
    /// <param name="descaleFactor">
    /// Power-of-2 reduction factor. Must be &gt;= 1. Palette indices are only meaningful at 1: a reduced resolution
    /// averages them.
    /// </param>
    /// <param name="channelSelection">The channels to read, in output order; null for every channel.</param>
    /// <param name="yccMode">Controls sYCC→RGB conversion of the first three channels.</param>
    /// <param name="applyPalette">Whether the image's palette is applied; otherwise its palette indices are read.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="descaleFactor"/> is less than 1 or not a power of 2.</exception>
    public JpxDecodingParameters(
        int descaleFactor,
        IReadOnlyList<int>? channelSelection = null,
        JpxYccMode yccMode = JpxYccMode.Default,
        bool applyPalette = true)
    {
        if (descaleFactor < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(descaleFactor), "Descale factor must be at least 1.");
        }

        if ((descaleFactor & (descaleFactor - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(descaleFactor), "Descale factor must be a power of 2.");
        }

        DescaleFactor = descaleFactor;
        LevelsToSkip = JpxIntegerMath.FloorLog2(descaleFactor);
        ChannelSelection = channelSelection;
        YccMode = yccMode;
        ApplyPalette = applyPalette;
    }
}
