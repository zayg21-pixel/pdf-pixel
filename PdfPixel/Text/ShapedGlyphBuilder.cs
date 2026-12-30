using PdfPixel.Fonts;
using PdfPixel.Fonts.Mapping;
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

        bool isVertical = font.WritingMode == PdfCMapWritingMode.Vertical;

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
    /// Shapes character codes and appends the resulting glyphs to the output buffer.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void AddShapedGlyphs(in ReadOnlySpan<PdfCharacterCode> codes, PdfFont font, PdfGraphicsState state, PdfValueList<ShapedGlyph> output, ref float x, ref float y)
    {
        bool isVertical = font.WritingMode == PdfCMapWritingMode.Vertical;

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
                ushort? gid = info.Gid[i];
                float width = info.Width[i];
                bool isLastGid = i == info.Gid.Length - 1;

                float trailingSpacing = isLastGid ? advance : 0f;
                float glyphRightAdvance = rightEdge - xCursor + trailingSpacing;
                float advacementToEnd = isVertical ? -(info.Advancement + trailingSpacing) : glyphRightAdvance;
                output.Add(new ShapedGlyph(info, isCharacterStart: i == 0, gid, advacementToEnd, info.XScale, xCursor, y + info.Offset.Y));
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
