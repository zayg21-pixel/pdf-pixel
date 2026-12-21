using PdfPixel.Fonts;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Text;

/// <summary>
/// Converts PDF text operands (string or TJ array) into a buffer of shaped glyphs.
/// </summary>
public static class ShapedGlyphBuilder
{
    /// <summary>
    /// Shapes Unicode text along a single horizontal baseline, in em-relative units (1.0 = one em).
    /// A codepoint the typeface has no glyph for gets a null glyph id and a zero advance.
    /// </summary>
    /// <param name="text">The Unicode text to shape.</param>
    /// <param name="typeface">The typeface resolving glyph ids and advances.</param>
    /// <param name="buffer">The buffer to clear and fill with the shaped glyphs.</param>
    public static void BuildFromText(string text, IPdfTypeface typeface, PdfValueList<ShapedGlyph> buffer)
    {
        if (typeface == null)
        {
            throw new ArgumentNullException(nameof(typeface));
        }

        if (buffer == null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }

        buffer.Clear();

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float x = 0f;
        int index = 0;

        while (index < text.Length)
        {
            int codepoint = text.GetCodePoint(index, out int codepointLength);
            string unicode = text.Substring(index, codepointLength);
            index += codepointLength;

            ushort? gid = typeface.GetGid(unicode);
            float width = (gid == null) ? 0f : typeface.GetWidth(gid.Value) ?? 0f;

            PdfCharacterInfo info = new(
                new PdfCharacterCode((uint)codepoint, sizeof(uint)),
                typeface,
                unicode,
                [gid],
                width,
                [width],
                xScale: 1f,
                offset: default,
                advancement: width);

            buffer.Add(new ShapedGlyph(info, groupId: null, gid, width, info.XScale, x, 0f));
            x += width;
        }
    }

    /// <summary>
    /// Shapes a PDF TJ array operand into <paramref name="buffer"/>, which is cleared first.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void BuildFromArray(
        PdfValue arrayOperand,
        PdfGraphicsState state,
        PdfValueList<ShapedGlyph> buffer)
    {
        if (arrayOperand is not PdfArrayValue || state == null || buffer == null)
        {
            return;
        }

        buffer.Clear();

        PdfFont? font = state.TextState.Font;
        if (font == null)
        {
            return;
        }

        bool isVertical = font.WritingMode == Fonts.Mapping.CMapWritingMode.Vertical;

        PdfArray? array = arrayOperand.AsArray();
        float x = 0f;
        float y = 0f;

        if (array != null)
        {
            for (int i = 0; i < array.Count; i++)
            {
                PdfValue? item = array.GetValue(i);

                if (item == null)
                {
                    continue;
                }

                if (item is PdfStringValue)
                {
                    PdfText pdfText = PdfText.FromOperand(item);
                    AddShapedGlyphs(font.ExtractCharacterCodes(pdfText.RawBytes), font, state, buffer, ref x, ref y);
                }
                else
                {
                    float? adjustment = item.AsFloat();
                    if (adjustment == null)
                    {
                        continue;
                    }

                    float adjustmentInUserSpace = -adjustment.Value / 1000f;

                    if (isVertical)
                    {
                        y += -adjustmentInUserSpace;
                    }
                    else
                    {
                        x += adjustmentInUserSpace;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Shapes a PDF string operand into <paramref name="buffer"/>, which is cleared first.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void BuildFromString(
        PdfValue stringOperand,
        PdfGraphicsState state,
        PdfValueList<ShapedGlyph> buffer)
    {
        if (stringOperand is not PdfStringValue || state == null || buffer == null)
        {
            return;
        }

        buffer.Clear();

        PdfFont? font = state.TextState.Font;
        if (font == null)
        {
            return;
        }

        PdfText pdfText = PdfText.FromOperand(stringOperand);
        float x = 0f;
        float y = 0f;

        AddShapedGlyphs(font.ExtractCharacterCodes(pdfText.RawBytes), font, state, buffer, ref x, ref y);
    }

    /// <summary>
    /// Shapes character codes of <paramref name="font"/> into <paramref name="buffer"/>, which is cleared first.
    /// </summary>
    /// <param name="codes">The character codes to shape.</param>
    /// <param name="font">The font the codes belong to.</param>
    /// <param name="state">The graphics state supplying font size and spacing.</param>
    /// <param name="buffer">The buffer to clear and fill with the shaped glyphs.</param>
    public static void BuildFromCodes(
        in ReadOnlySpan<PdfCharacterCode> codes,
        PdfFont font,
        PdfGraphicsState state,
        PdfValueList<ShapedGlyph> buffer)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        if (state == null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (buffer == null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }

        buffer.Clear();

        float x = 0f;
        float y = 0f;

        AddShapedGlyphs(codes, font, state, buffer, ref x, ref y);
    }

    /// <summary>
    /// Shapes character codes and appends the resulting glyphs to the output buffer.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void AddShapedGlyphs(in ReadOnlySpan<PdfCharacterCode> codes, PdfFont font, PdfGraphicsState state, PdfValueList<ShapedGlyph> output, ref float x, ref float y)
    {
        bool isVertical = font.WritingMode == Fonts.Mapping.CMapWritingMode.Vertical;

        for (int codeIndex = 0; codeIndex < codes.Length; codeIndex++)
        {
            PdfCharacterInfo info = font.ExtractCharacterInfo(codes[codeIndex]);

            // Word spacing applies to the single-byte character code 32, never to a byte 32 that is
            // part of a multi-byte code.
            bool isSpace = info.CharacterCode.Length == 1 && info.CharacterCode.Value == 0x20;
            float spacing = state.TextState.CharacterSpacing + (isSpace ? state.TextState.WordSpacing : 0f);
            float advance = spacing / state.TextState.FontSize;

            float xCursor = x + info.Offset.X;
            float rightEdge = xCursor + info.OriginalWidth;

            for (int i = 0; i < info.Gid.Length; i++)
            {
                int? id = (info.Gid.Length > 1) ? i : null;
                ushort? gid = info.Gid[i];
                float width = info.Width[i];
                bool isLastGid = i == info.Gid.Length - 1;

                float trailingSpacing = isLastGid ? advance : 0f;
                float glyphRightAdvance = rightEdge - xCursor + trailingSpacing;
                float advacementToEnd = isVertical ? -(info.Advancement + trailingSpacing) : glyphRightAdvance;
                output.Add(new ShapedGlyph(info, id, gid, advacementToEnd, info.XScale, xCursor, y + info.Offset.Y));
                xCursor += width;
            }

            if (isVertical)
            {
                y -= info.Advancement + advance;
            }
            else
            {
                x += info.Advancement + advance;
            }
        }
    }
}
