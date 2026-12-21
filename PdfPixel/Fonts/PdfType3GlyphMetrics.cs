using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering.Operators;
using System;

namespace PdfPixel.Fonts;

/// <summary>
/// The metrics a Type 3 glyph description declares with its d0 or d1 operator (ISO 32000-2 9.6.5).
/// </summary>
public readonly struct PdfType3GlyphMetrics
{
    /// <summary>
    /// Initializes new metrics from a glyph's advancement and optional bounding box.
    /// </summary>
    public PdfType3GlyphMetrics(in PdfSize advancement, PdfRectangle? boundingBox)
    {
        Advancement = advancement;
        BoundingBox = boundingBox;
    }

    /// <summary>
    /// Gets the glyph advancement vector (wx, wy); <see cref="PdfSize.Empty"/> when not declared.
    /// </summary>
    public PdfSize Advancement { get; }

    /// <summary>
    /// Gets the glyph bounding box declared by d1, normalized; <see langword="null"/> for d0 or when not declared.
    /// </summary>
    public PdfRectangle? BoundingBox { get; }

    /// <summary>
    /// Reads the metrics of the first d0 or d1 operator of a glyph description.
    /// </summary>
    internal static PdfType3GlyphMetrics Parse(in ReadOnlySpan<byte> content, IPdfDocumentInternal document)
    {
        PdfParseContext parseContext = new(content, document, new PdfContentStreamCursor());
        PdfParser parser = new(parseContext, document, PdfParserMode.ContentStream);
        PdfValueList<PdfContentStreamValue> operandStack = new();

        while (parser.TryReadContentStreamValue(out PdfContentStreamValue value))
        {
            if (value.Kind == PdfContentStreamValueKind.Operator)
            {
                switch (value.GetOperator())
                {
                    case PdfOperator.GlyphWidth:
                    {
                        ReadOnlySpan<PdfContentStreamValue> operands = operandStack.RemoveLast(6);

                        if (operands.Length < 2)
                        {
                            break;
                        }

                        float? wx = operands[0].AsFloat();
                        float? wy = operands[1].AsFloat();

                        if (wx == null || wy == null)
                        {
                            break;
                        }

                        return new PdfType3GlyphMetrics(new PdfSize(wx.Value, wy.Value), boundingBox: null);
                    }
                    case PdfOperator.GlyphWidthAndBoundingBox:
                    {
                        ReadOnlySpan<PdfContentStreamValue> operands = operandStack.RemoveLast(6);

                        if (operands.Length < 6)
                        {
                            break;
                        }

                        float? wx = operands[0].AsFloat();
                        float? wy = operands[1].AsFloat();
                        float? llx = operands[2].AsFloat();
                        float? lly = operands[3].AsFloat();
                        float? urx = operands[4].AsFloat();
                        float? ury = operands[5].AsFloat();

                        if (wx == null
                            || wy == null
                            || llx == null
                            || lly == null
                            || urx == null
                            || ury == null)
                        {
                            break;
                        }

                        PdfRectangle boundingBox = new(
                            Math.Min(llx.Value, urx.Value),
                            Math.Min(lly.Value, ury.Value),
                            Math.Max(llx.Value, urx.Value),
                            Math.Max(lly.Value, ury.Value));

                        return new PdfType3GlyphMetrics(new PdfSize(wx.Value, wy.Value), boundingBox);
                    }
                }
            }
            else
            {
                operandStack.Add(value);
            }
        }

        return new PdfType3GlyphMetrics(PdfSize.Empty, boundingBox: null);
    }
}
