using PdfPixel.Fonts;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Rendering.Text;

/// <summary>
/// The text state parameters of the graphics state (ISO 32000-2 9.3): font and size, character and word spacing,
/// horizontal scaling, leading, rise and rendering mode. Immutable; the <c>With*</c> methods return a new instance.
/// Two text states are equal when they hold the same font and the same values.
/// </summary>
public sealed class PdfTextState : IEquatable<PdfTextState>
{
    private PdfTextState(
        PdfFont? font,
        float fontSize,
        float characterSpacing,
        float wordSpacing,
        float horizontalScaling,
        float leading,
        float rise,
        PdfTextRenderingMode renderingMode)
    {
        Font = font;
        FontSize = fontSize;
        CharacterSpacing = characterSpacing;
        WordSpacing = wordSpacing;
        HorizontalScaling = horizontalScaling;
        Leading = leading;
        Rise = rise;
        RenderingMode = renderingMode;
    }

    /// <summary>
    /// Gets the text state at the start of a content stream: no font, size 1, no spacing, 100% horizontal scaling,
    /// no leading, no rise, fill rendering mode (ISO 32000-2, Table 102).
    /// </summary>
    public static PdfTextState Initial { get; } = new(
        font: null,
        fontSize: 1f,
        characterSpacing: 0f,
        wordSpacing: 0f,
        horizontalScaling: 100f,
        leading: 0f,
        rise: 0f,
        PdfTextRenderingMode.Fill);

    /// <summary>
    /// Gets the font (Tf).
    /// </summary>
    public PdfFont? Font { get; }

    /// <summary>
    /// Gets the font size (Tf).
    /// </summary>
    public float FontSize { get; }

    /// <summary>
    /// Gets the character spacing (Tc), in unscaled text space units.
    /// </summary>
    public float CharacterSpacing { get; }

    /// <summary>
    /// Gets the word spacing (Tw), in unscaled text space units.
    /// </summary>
    public float WordSpacing { get; }

    /// <summary>
    /// Gets the horizontal scaling (Tz), as a percentage of the normal width (100 for 100%).
    /// </summary>
    public float HorizontalScaling { get; }

    /// <summary>
    /// Gets the leading (TL), in unscaled text space units.
    /// </summary>
    public float Leading { get; }

    /// <summary>
    /// Gets the rise (Ts), in unscaled text space units.
    /// </summary>
    public float Rise { get; }

    /// <summary>
    /// Gets the rendering mode (Tr).
    /// </summary>
    public PdfTextRenderingMode RenderingMode { get; }

    /// <summary>
    /// Returns a copy with <see cref="Font"/> and <see cref="FontSize"/> replaced.
    /// </summary>
    public PdfTextState WithFont(PdfFont? font, float fontSize)
        => new(font, fontSize, CharacterSpacing, WordSpacing, HorizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="FontSize"/> replaced.
    /// </summary>
    public PdfTextState WithFontSize(float fontSize)
        => new(Font, fontSize, CharacterSpacing, WordSpacing, HorizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="CharacterSpacing"/> replaced.
    /// </summary>
    public PdfTextState WithCharacterSpacing(float characterSpacing)
        => new(Font, FontSize, characterSpacing, WordSpacing, HorizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="WordSpacing"/> replaced.
    /// </summary>
    public PdfTextState WithWordSpacing(float wordSpacing)
        => new(Font, FontSize, CharacterSpacing, wordSpacing, HorizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="WordSpacing"/> and <see cref="CharacterSpacing"/> replaced together.
    /// </summary>
    public PdfTextState WithSpacing(float wordSpacing, float characterSpacing)
        => new(Font, FontSize, characterSpacing, wordSpacing, HorizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="HorizontalScaling"/> replaced.
    /// </summary>
    public PdfTextState WithHorizontalScaling(float horizontalScaling)
        => new(Font, FontSize, CharacterSpacing, WordSpacing, horizontalScaling, Leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="Leading"/> replaced.
    /// </summary>
    public PdfTextState WithLeading(float leading)
        => new(Font, FontSize, CharacterSpacing, WordSpacing, HorizontalScaling, leading, Rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="Rise"/> replaced.
    /// </summary>
    public PdfTextState WithRise(float rise)
        => new(Font, FontSize, CharacterSpacing, WordSpacing, HorizontalScaling, Leading, rise, RenderingMode);

    /// <summary>
    /// Returns a copy with <see cref="RenderingMode"/> replaced.
    /// </summary>
    public PdfTextState WithRenderingMode(PdfTextRenderingMode renderingMode)
        => new(Font, FontSize, CharacterSpacing, WordSpacing, HorizontalScaling, Leading, Rise, renderingMode);

    /// <inheritdoc />
    public bool Equals(PdfTextState? other)
    {
        return other != null
            && ReferenceEquals(Font, other.Font)
            && FontSize == other.FontSize
            && CharacterSpacing == other.CharacterSpacing
            && WordSpacing == other.WordSpacing
            && HorizontalScaling == other.HorizontalScaling
            && Leading == other.Leading
            && Rise == other.Rise
            && RenderingMode == other.RenderingMode;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfTextState);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(RuntimeHelpers.GetHashCode(Font));
        hash.Add(FontSize);
        hash.Add(CharacterSpacing);
        hash.Add(WordSpacing);
        hash.Add(HorizontalScaling);
        hash.Add(Leading);
        hash.Add(Rise);
        hash.Add(RenderingMode);

        return hash.ToHashCode();
    }
}
