using System;
using System.Collections.Generic;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Context templates of generic regions (ITU-T T.88 Section 6.2) and refinement regions (Section 6.3).
/// </summary>
internal static class Jbig2Templates
{
    /// <summary>
    /// Pixels of generic templates 0–3, one after another, with the AT pixels at their default positions.
    /// </summary>
    private static readonly Jbig2ContextPixel[] DefaultTemplatePixels =
    [
        // Template 0
        new(-2, -2, 15), new(-1, -2, 14), new(0, -2, 13), new(1, -2, 12), new(2, -2, 11),
        new(-3, -1, 10), new(-2, -1, 9), new(-1, -1, 8), new(0, -1, 7), new(1, -1, 6), new(2, -1, 5), new(3, -1, 4),
        new(-4, 0, 3), new(-3, 0, 2), new(-2, 0, 1), new(-1, 0, 0),
        // Template 1
        new(-1, -2, 12), new(0, -2, 11), new(1, -2, 10), new(2, -2, 9),
        new(-2, -1, 8), new(-1, -1, 7), new(0, -1, 6), new(1, -1, 5), new(2, -1, 4), new(3, -1, 3),
        new(-3, 0, 2), new(-2, 0, 1), new(-1, 0, 0),
        // Template 2
        new(-1, -2, 9), new(0, -2, 8), new(1, -2, 7),
        new(-2, -1, 6), new(-1, -1, 5), new(0, -1, 4), new(1, -1, 3), new(2, -1, 2),
        new(-2, 0, 1), new(-1, 0, 0),
        // Template 3
        new(-3, -1, 9), new(-2, -1, 8), new(-1, -1, 7), new(0, -1, 6), new(1, -1, 5), new(2, -1, 4),
        new(-4, 0, 3), new(-3, 0, 2), new(-2, 0, 1), new(-1, 0, 0)
    ];

    // Start and length of each template in DefaultTemplatePixels
    private static readonly int[] DefaultTemplateOffsets = [0, 16, 29, 39];
    private static readonly int[] DefaultTemplateLengths = [16, 13, 10, 10];

    // Index of each AT pixel in its template
    private static readonly int[] AtIndicesTemplate0 = [11, 5, 4, 0];
    private static readonly int[] AtIndicesTemplate1 = [9];
    private static readonly int[] AtIndicesTemplate2 = [7];
    private static readonly int[] AtIndicesTemplate3 = [5];

    // Refinement templates: coding pixels are in the decoded bitmap, reference pixels in the reference bitmap
    private static readonly Jbig2ContextPixel[] RefinementCodingTemplate0 =
    [
        new(-1, 0, 0),
        new(1, -1, 1),
        new(0, -1, 2),
        new(-1, -1, 3) // AT pixel 0
    ];

    private static readonly Jbig2ContextPixel[] RefinementReferenceTemplate0 =
    [
        new(1, 1, 4),
        new(0, 1, 5),
        new(-1, 1, 6),
        new(1, 0, 7),
        new(0, 0, 8),
        new(-1, 0, 9),
        new(1, -1, 10),
        new(0, -1, 11),
        new(-1, -1, 12) // AT pixel 1
    ];

    private static readonly Jbig2ContextPixel[] RefinementCodingTemplate1 =
    [
        new(-1, 0, 0),
        new(1, -1, 1),
        new(0, -1, 2),
        new(-1, -1, 3)
    ];

    private static readonly Jbig2ContextPixel[] RefinementReferenceTemplate1 =
    [
        new(1, 1, 4),
        new(0, 1, 5),
        new(1, 0, 6),
        new(0, 0, 7),
        new(-1, 0, 8),
        new(0, -1, 9)
    ];

    /// <summary>
    /// Returns the number of AT pixels of a generic template.
    /// </summary>
    public static int AtPixelCount(int templateId) => (templateId == 0) ? 4 : 1;

    /// <summary>
    /// Returns the default AT pixels of a generic template.
    /// </summary>
    public static Jbig2AtPixels GetDefaultAtPixels(int templateId)
    {
        int atCount = AtPixelCount(templateId);
        var atX = new sbyte[atCount];
        var atY = new sbyte[atCount];
        atX[0] = (sbyte)((templateId <= 1) ? 3 : 2);
        atY[0] = -1;
        if (templateId == 0)
        {
            atX[1] = -3;
            atY[1] = -1;
            atX[2] = 2;
            atY[2] = -2;
            atX[3] = -2;
            atY[3] = -2;
        }

        return new Jbig2AtPixels(atX, atY);
    }

    /// <summary>
    /// Returns the AT pixels of a pattern dictionary: the first is one pattern width to the left,
    /// the others are at their default positions.
    /// </summary>
    public static Jbig2AtPixels GetPatternDictionaryAtPixels(int templateId, int patternWidth)
    {
        int atCount = AtPixelCount(templateId);
        var atX = new sbyte[atCount];
        var atY = new sbyte[atCount];
        atX[0] = (sbyte)(-patternWidth);
        atY[0] = 0;
        if (templateId == 0)
        {
            atX[1] = -3;
            atY[1] = -1;
            atX[2] = 2;
            atY[2] = -2;
            atX[3] = -2;
            atY[3] = -2;
        }

        return new Jbig2AtPixels(atX, atY);
    }

    /// <summary>
    /// Returns the number of contexts of a generic template.
    /// </summary>
    public static int GetContextSize(int templateId)
    {
        return templateId switch
        {
            0 => 1 << 16,
            1 => 1 << 13,
            2 => 1 << 10,
            3 => 1 << 10,
            _ => 1 << 16
        };
    }

    /// <summary>
    /// Builds a generic template with the given AT pixels.
    /// </summary>
    public static Jbig2RowTemplate BuildGenericTemplate(int templateId, in Jbig2AtPixels atPixels)
    {
        bool isDefault = IsDefaultAt(templateId, atPixels.AtX, atPixels.AtY);
        ReadOnlySpan<Jbig2ContextPixel> pixels = isDefault
            ? GetDefaultTemplatePixels(templateId)
            : BuildCustomTemplate(templateId, atPixels.AtX, atPixels.AtY);

        List<Jbig2RowGroupInfo> groups = new(pixels.Length);
        AddGroups(pixels, isReference: false, groups);

        return new Jbig2RowTemplate(groups.ToArray(), isDefaultTemplate0: isDefault && templateId == 0);
    }

    /// <summary>
    /// Builds a refinement template. Template 0 has two AT pixels, the first in the decoded bitmap
    /// and the second in the reference bitmap; template 1 has none.
    /// </summary>
    public static Jbig2RowTemplate BuildRefinementTemplate(int templateId, sbyte[] atX, sbyte[] atY)
    {
        Jbig2ContextPixel[] coding;
        Jbig2ContextPixel[] reference;

        if (templateId == 0)
        {
            coding = (Jbig2ContextPixel[])RefinementCodingTemplate0.Clone();
            reference = (Jbig2ContextPixel[])RefinementReferenceTemplate0.Clone();

            coding[3] = new Jbig2ContextPixel(atX[0], atY[0], coding[3].Shift);
            reference[8] = new Jbig2ContextPixel(atX[1], atY[1], reference[8].Shift);
        }
        else
        {
            coding = RefinementCodingTemplate1;
            reference = RefinementReferenceTemplate1;
        }

        List<Jbig2RowGroupInfo> groups = new(coding.Length + reference.Length);
        AddGroups(coding, isReference: false, groups);
        AddGroups(reference, isReference: true, groups);

        return new Jbig2RowTemplate(groups.ToArray(), isDefaultTemplate0: false);
    }

    private static bool IsDefaultAt(int templateId, sbyte[] atX, sbyte[] atY)
    {
        return templateId switch
        {
            0 => atX[0] == 3
                && atY[0] == -1
                && atX[1] == -3
                && atY[1] == -1
                && atX[2] == 2
                && atY[2] == -2
                && atX[3] == -2
                && atY[3] == -2,
            1 => atX[0] == 3 && atY[0] == -1,
            2 => atX[0] == 2 && atY[0] == -1,
            3 => atX[0] == 2 && atY[0] == -1,
            _ => false
        };
    }

    private static Jbig2ContextPixel[] BuildCustomTemplate(int templateId, sbyte[] atX, sbyte[] atY)
    {
        Jbig2ContextPixel[] result = GetDefaultTemplatePixels(templateId).ToArray();

        int[] atIndices = templateId switch
        {
            0 => AtIndicesTemplate0,
            1 => AtIndicesTemplate1,
            2 => AtIndicesTemplate2,
            _ => AtIndicesTemplate3
        };

        for (int i = 0; i < atX.Length && i < atIndices.Length; i++)
        {
            int idx = atIndices[i];
            result[idx] = new Jbig2ContextPixel(atX[i], atY[i], result[idx].Shift);
        }

        return result;
    }

    private static ReadOnlySpan<Jbig2ContextPixel> GetDefaultTemplatePixels(int templateId) => new(DefaultTemplatePixels, DefaultTemplateOffsets[templateId], DefaultTemplateLengths[templateId]);

    /// <summary>
    /// Adds the horizontal runs of <paramref name="pixels"/> whose context bits are consecutive too.
    /// </summary>
    private static void AddGroups(
        in ReadOnlySpan<Jbig2ContextPixel> pixels,
        bool isReference,
        List<Jbig2RowGroupInfo> groups)
    {
        Jbig2ContextPixel[] sorted = pixels.ToArray();
        Array.Sort(sorted, (a, b) => (a.Dy != b.Dy) ? a.Dy.CompareTo(b.Dy) : a.Dx.CompareTo(b.Dx));

        for (int i = 0; i < sorted.Length; i++)
        {
            sbyte dy = sorted[i].Dy;
            int runStart = i;

            while (i + 1 < sorted.Length
                && sorted[i + 1].Dy == dy
                && sorted[i + 1].Dx == sorted[i].Dx + 1
                && sorted[i + 1].Shift == sorted[i].Shift - 1)
            {
                i++;
            }

            groups.Add(new Jbig2RowGroupInfo(
                dy,
                sorted[runStart].Dx,
                sorted[i].Dx,
                sorted[i].Shift,
                isReference));
        }
    }
}
