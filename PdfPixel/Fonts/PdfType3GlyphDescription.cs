using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;

namespace PdfPixel.Fonts;

/// <summary>
/// What a Type 3 glyph description declares and uses: the metrics of its d0 or d1 operator (ISO 32000-2 9.6.5),
/// whether it names resources, whether it paints a shading and whether it strokes.
/// </summary>
public readonly struct PdfType3GlyphDescription
{
    /// <summary>
    /// Initializes a new description from a glyph's advancement, optional bounding box and what it uses.
    /// </summary>
    public PdfType3GlyphDescription(in PdfSize advancement, PdfRectangle? boundingBox, bool usesResources, bool paintsShading, bool strokes)
    {
        Advancement = advancement;
        BoundingBox = boundingBox;
        UsesResources = usesResources;
        PaintsShading = paintsShading;
        Strokes = strokes;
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
    /// Gets a value indicating whether the glyph description names a resource: an XObject, font, graphics state
    /// parameter dictionary, shading, color space, pattern or property list.
    /// </summary>
    public bool UsesResources { get; }

    /// <summary>
    /// Gets a value indicating whether the glyph description paints a shading with the sh operator.
    /// </summary>
    public bool PaintsShading { get; }

    /// <summary>
    /// Gets a value indicating whether the glyph description strokes a path, or invokes an XObject, which may be a form
    /// that strokes.
    /// </summary>
    public bool Strokes { get; }

    /// <summary>
    /// Reads the description of a glyph: the metrics of its first d0 or d1 operator, and over all its operators whether it
    /// names a resource, paints a shading or strokes.
    /// </summary>
    internal static PdfType3GlyphDescription Parse(in ReadOnlySpan<byte> content, IPdfDocumentInternal document)
    {
        PdfParseContext parseContext = new(content, document);
        PdfParser parser = new(parseContext, document, PdfParserMode.ContentStream);
        PdfValueList<PdfContentStreamValue> operandStack = new();
        PdfSize advancement = PdfSize.Empty;
        PdfRectangle? boundingBox = null;
        var hasMetrics = false;
        var usesResources = false;
        var paintsShading = false;
        var strokes = false;

        while (parser.TryReadContentStreamValue(out PdfContentStreamValue value))
        {
            if (value.Kind != PdfContentStreamValueKind.Operator)
            {
                operandStack.Add(value);
                continue;
            }

            ReadOnlySpan<PdfContentStreamValue> operands = operandStack.Items;

            switch (value.GetOperator())
            {
                case PdfOperator.GlyphWidth when !hasMetrics && operands.Length >= 2:
                {
                    float? wx = operands[operands.Length - 2].AsFloat();
                    float? wy = operands[operands.Length - 1].AsFloat();

                    if (wx != null && wy != null)
                    {
                        advancement = new PdfSize(wx.Value, wy.Value);
                        hasMetrics = true;
                    }

                    break;
                }
                case PdfOperator.GlyphWidthAndBoundingBox when !hasMetrics && operands.Length >= 6:
                {
                    ReadOnlySpan<PdfContentStreamValue> metricOperands = operands.Slice(operands.Length - 6);
                    float? wx = metricOperands[0].AsFloat();
                    float? wy = metricOperands[1].AsFloat();
                    float? llx = metricOperands[2].AsFloat();
                    float? lly = metricOperands[3].AsFloat();
                    float? urx = metricOperands[4].AsFloat();
                    float? ury = metricOperands[5].AsFloat();

                    if (wx != null
                        && wy != null
                        && llx != null
                        && lly != null
                        && urx != null
                        && ury != null)
                    {
                        advancement = new PdfSize(wx.Value, wy.Value);
                        boundingBox = new PdfRectangle(
                            Math.Min(llx.Value, urx.Value),
                            Math.Min(lly.Value, ury.Value),
                            Math.Max(llx.Value, urx.Value),
                            Math.Max(lly.Value, ury.Value));
                        hasMetrics = true;
                    }

                    break;
                }
                case PdfOperator.Shading:
                {
                    paintsShading = true;
                    usesResources = true;
                    break;
                }
                case PdfOperator.InvokeXObject:
                {
                    usesResources = true;
                    strokes = true;
                    break;
                }
                case PdfOperator.Stroke:
                case PdfOperator.CloseAndStroke:
                case PdfOperator.FillAndStroke:
                case PdfOperator.FillAndStrokeEvenOdd:
                case PdfOperator.CloseFillAndStroke:
                case PdfOperator.CloseFillAndStrokeEvenOdd:
                {
                    strokes = true;
                    break;
                }
                case PdfOperator.TextFont:
                case PdfOperator.GraphicsStateParameters:
                {
                    usesResources = true;
                    break;
                }
                case PdfOperator.FillColorSpace:
                case PdfOperator.StrokeColorSpace:
                {
                    usesResources |= operands.Length > 0 && NamesColorSpaceResource(operands[operands.Length - 1], parseContext);
                    break;
                }
                case PdfOperator.FillColorN:
                case PdfOperator.StrokeColorN:
                case PdfOperator.BeginMarkedContentWithProperties:
                case PdfOperator.MarkedContentPointWithProperties:
                {
                    // A pattern or property list is named by the last operand; a property list may also be written inline.
                    usesResources |= operands.Length > 0 && IsName(operands[operands.Length - 1], parseContext);
                    break;
                }
                case PdfOperator.EndInlineImage:
                {
                    usesResources |= operands.Length >= 2 && NamesInlineColorSpaceResource(operands[operands.Length - 2], parseContext);
                    break;
                }
            }

            operandStack.Clear();
        }

        return new PdfType3GlyphDescription(advancement, boundingBox, usesResources, paintsShading, strokes);
    }

    /// <summary>
    /// Returns whether <paramref name="operand"/> of a cs or CS operator names a color space resource: a name that is not
    /// a device color space or Pattern (ISO 32000-2 8.6.8, Table 73).
    /// </summary>
    private static bool NamesColorSpaceResource(in PdfContentStreamValue operand, in PdfParseContext context)
    {
        PdfString? name = operand.GetPdfValue(context).AsName();

        if (name == null)
        {
            return false;
        }

        switch (name.Value.AsEnum<PdfColorSpaceType>())
        {
            case PdfColorSpaceType.DeviceGray:
            case PdfColorSpaceType.DeviceRGB:
            case PdfColorSpaceType.DeviceCMYK:
            case PdfColorSpaceType.Pattern:
            {
                return false;
            }
            default:
            {
                return true;
            }
        }
    }

    /// <summary>
    /// Returns whether the /ColorSpace of an inline image's <paramref name="entries"/> names a color space resource: a name
    /// that is not a device color space or its abbreviation, or an array, whose base or lookup may name one (ISO 32000-2
    /// 8.9.7, Table 91).
    /// </summary>
    private static bool NamesInlineColorSpaceResource(in PdfContentStreamValue entries, in PdfParseContext context)
    {
        if (entries.Kind != PdfContentStreamValueKind.InlineImageEntries)
        {
            return false;
        }

        PdfValue? colorSpace = new PdfInlineImageEntries(context, entries).GetColorSpace(context);

        if (colorSpace == null)
        {
            return false;
        }

        PdfString? name = colorSpace.AsName();

        if (name == null)
        {
            return true;
        }

        switch (name.Value.AsEnum<PdfColorSpaceType>())
        {
            case PdfColorSpaceType.DeviceGray:
            case PdfColorSpaceType.DeviceRGB:
            case PdfColorSpaceType.DeviceCMYK:
            {
                return false;
            }
            default:
            {
                return true;
            }
        }
    }

    private static bool IsName(in PdfContentStreamValue operand, in PdfParseContext context)
        => operand.Kind == PdfContentStreamValueKind.Value && operand.GetPdfValue(context).AsName() != null;
}
