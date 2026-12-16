using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// Mutable state threaded through <see cref="CffCharStringEvaluator"/>'s recursive evaluation of a
/// charstring and its inlined subroutine calls. A null <see cref="PathBuilder"/> evaluates only up to
/// the width.
/// </summary>
internal sealed class CffCharStringContext
{
    private CffLazyIndex _localSubrs = CffLazyIndex.Empty;
    private CffLazyIndex _globalSubrs = CffLazyIndex.Empty;

    /// <summary>
    /// Gets or sets the outline being built, or null to evaluate only up to the width.
    /// </summary>
    public PdfPathBuilder? PathBuilder { get; set; }

    /// <summary>
    /// Gets or sets the Local Subr INDEX in scope. Setting this recomputes <see cref="LocalBias"/>.
    /// </summary>
    public CffLazyIndex LocalSubrs
    {
        get => _localSubrs;

        set
        {
            _localSubrs = value;
            LocalBias = CalculateBias(value.Count);
        }
    }

    /// <summary>
    /// Gets or sets the Global Subr INDEX. Setting this recomputes <see cref="GlobalBias"/>.
    /// </summary>
    public CffLazyIndex GlobalSubrs
    {
        get => _globalSubrs;

        set
        {
            _globalSubrs = value;
            GlobalBias = CalculateBias(value.Count);
        }
    }

    /// <summary>
    /// Gets this font's CharStrings INDEX, indexed by GID -- used to resolve the base and accent glyphs
    /// of a deprecated seac-style <c>endchar</c> accent composition.
    /// </summary>
    public CffLazyIndex CharStrings { get; set; } = CffLazyIndex.Empty;

    /// <summary>
    /// Gets or sets this font's glyph-name-to-GID map -- used to resolve the base and accent glyphs of
    /// a deprecated seac-style <c>endchar</c> accent composition. Empty for CID-keyed fonts, which
    /// don't use this facility.
    /// </summary>
    public IReadOnlyDictionary<PdfFontString, ushort> NameToGid { get; set; } = new Dictionary<PdfFontString, ushort>();

    public float NominalWidthX { get; set; }

    public float DefaultWidthX { get; set; }

    public int LocalBias { get; private set; }

    public int GlobalBias { get; private set; }

    public List<float> Operands { get; } = new(32);

    /// <summary>
    /// Gets or sets a value indicating whether evaluation is currently inside a seac accent
    /// composition's base or accent component charstring. Suppresses that component's own
    /// <c>endchar</c> from ending the overall composite glyph.
    /// </summary>
    public bool InSeacComponent { get; set; }

    public float CurrentX { get; set; }

    public float CurrentY { get; set; }

    public bool SawMoveTo { get; set; }

    public bool GotWidth { get; set; }

    public float Width { get; set; }

    public int HintCount { get; set; }

    public int HintMaskBytes { get; set; }

    public bool Finished { get; set; }

    /// <summary>
    /// Clears the state belonging to a single glyph, leaving the font-scope properties in place.
    /// </summary>
    public void Reset()
    {
        Operands.Clear();
        PathBuilder?.Reset();
        InSeacComponent = false;
        CurrentX = 0f;
        CurrentY = 0f;
        SawMoveTo = false;
        GotWidth = false;
        Width = DefaultWidthX;
        HintCount = 0;
        HintMaskBytes = 0;
        Finished = false;
    }

    private static int CalculateBias(int count)
    {
        if (count < CffConstants.SubrBiasSmallCountThreshold)
        {
            return CffConstants.SubrBiasSmall;
        }

        if (count < CffConstants.SubrBiasMediumCountThreshold)
        {
            return CffConstants.SubrBiasMedium;
        }

        return CffConstants.SubrBiasLarge;
    }
}
