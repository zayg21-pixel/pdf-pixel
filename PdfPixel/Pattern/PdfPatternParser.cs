using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Resources;
using PdfPixel.Shading;
using PdfPixel.Tagging;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Pattern;

internal static class PdfPatternParser
{
    private const int TilingPatternType = 1;
    private const int ShadingPatternType = 2;

    private static readonly PdfTransparencyGroupContext CellGroup = new(null, isolated: false, knockout: false);

    /// <summary>
    /// Parses a pattern object: a tiling pattern with its cell recorded, or a shading pattern with its shading decoded.
    /// </summary>
    /// <param name="patternObject">The pattern object.</param>
    /// <param name="state">
    /// Graphics state the pattern is selected in, supplying the recursion guard, the execution observer and the
    /// rendering parameters while the pattern is read; nothing else of it reaches the pattern.
    /// </param>
    /// <returns>
    /// The pattern, or <see langword="null"/> when its type is not supported or it paints nothing.
    /// </returns>
    public static PdfPattern? ParsePattern(PdfObject patternObject, PdfGraphicsState state)
    {
        int patternType = patternObject.Dictionary.GetIntegerOrDefault(PdfTokens.PatternTypeKey);

        return patternType switch
        {
            TilingPatternType => ParseTilingPattern(patternObject, state),
            ShadingPatternType => ParseShadingPattern(patternObject, state),
            _ => null
        };
    }

    /// <summary>
    /// Returns the resources of the tiling pattern held by <paramref name="key"/> of <paramref name="patterns"/>, read
    /// without recording its cell, or <see langword="null"/> when it is not a tiling pattern or declares none.
    /// </summary>
    /// <param name="patterns">Dictionary holding the pattern entry.</param>
    /// <param name="key">Key of the pattern entry.</param>
    public static PdfResourceNode? GetTilingResources(PdfDictionary patterns, in PdfString key)
    {
        PdfDictionary? dictionary = patterns.GetObject(key)?.Dictionary;

        if (dictionary == null || dictionary.GetIntegerOrDefault(PdfTokens.PatternTypeKey) != TilingPatternType)
        {
            return null;
        }

        return ReadResources(dictionary);
    }

    /// <summary>
    /// Returns the color space of the shading of the shading pattern held by <paramref name="key"/> of
    /// <paramref name="patterns"/>, read without decoding the shading, or <see langword="null"/> when it is not a
    /// shading pattern or its shading declares none.
    /// </summary>
    /// <param name="patterns">Dictionary holding the pattern entry.</param>
    /// <param name="key">Key of the pattern entry.</param>
    public static PdfColorSpaceConverter? GetShadingColorSpace(PdfDictionary patterns, in PdfString key)
    {
        PdfDictionary? dictionary = patterns.GetObject(key)?.Dictionary;

        if (dictionary == null || dictionary.GetIntegerOrDefault(PdfTokens.PatternTypeKey) != ShadingPatternType)
        {
            return null;
        }

        return PdfShading.GetColorSpace(dictionary, PdfTokens.ShadingKey);
    }

    private static PdfTilingPattern? ParseTilingPattern(PdfObject patternObject, PdfGraphicsState state)
    {
        if (patternObject.Reference == null)
        {
            return null;
        }

        PdfDictionary dictionary = patternObject.Dictionary;

        PdfArray? boundingBoxArray = dictionary.GetArray(PdfTokens.BBoxKey);
        PdfRectangle boundingBox = boundingBoxArray.GetRectangle() ?? PdfRectangle.Empty;

        float xStep = dictionary.GetFloatOrDefault(PdfTokens.XStepKey);
        float yStep = dictionary.GetFloatOrDefault(PdfTokens.YStepKey);
        int? rawPaintType = dictionary.GetInteger(PdfTokens.PaintTypeKey);
        int? rawTilingType = dictionary.GetInteger(PdfTokens.TilingTypeKey);

        PdfTilingPaintType? paintType = rawPaintType switch
        {
            1 => PdfTilingPaintType.Colored,
            2 => PdfTilingPaintType.Uncolored,
            _ => null
        };
        PdfTilingType? tilingType = rawTilingType switch
        {
            1 => PdfTilingType.ConstantSpacing,
            2 => PdfTilingType.NoDistortion,
            3 => PdfTilingType.ConstantSpacingFast,
            _ => null
        };

        PdfArray? matrixArray = dictionary.GetArray(PdfTokens.MatrixKey);
        PdfMatrix matrix = matrixArray.GetMatrix() ?? PdfMatrix.Identity;
        PdfResourceNode? resources = ReadResources(dictionary);
        PdfCommandRecorder? recording = RecordCell(patternObject, patternObject.Reference.Value, resources, boundingBox, state);

        if (recording == null)
        {
            return null;
        }

        bool uncolored = paintType == PdfTilingPaintType.Uncolored;
        PdfGroup group = new(isRoot: false, matrix, resources, CellGroup, bounds: null, uncolored);

        return new PdfTilingPattern(recording, group, new PdfTiling(boundingBox, xStep, yStep), paintType, tilingType, matrix);
    }

    /// <summary>
    /// Records the cell of a tiling pattern, or returns <see langword="null"/> when the cell is reached again while it
    /// is recorded.
    /// </summary>
    private static PdfCommandRecorder? RecordCell(
        PdfObject patternObject,
        in PdfReference patternReference,
        PdfResourceNode? resources,
        in PdfRectangle boundingBox,
        PdfGraphicsState state)
    {
        using PdfMemoryBlock streamBlock = patternObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.ContentStreams, expectedLength: null, state.ExecutionObserver);
        ReadOnlySpan<byte> streamData = streamBlock.Span;

        if (state.RecursionGuard.Contains(patternReference.ObjectNumber))
        {
            return null;
        }

        state.RecursionGuard.Add(patternReference.ObjectNumber);

        PdfCommandRecorder recorder = new();
        recorder.Process(new BeginScopeCommand(new PdfContentStreamScope(PdfContentStreamType.Pattern)));

        IPdfDocumentInternal document = patternObject.Document;
        // A tiling pattern is self-contained: its /Resources holds every resource its content stream uses (ISO 32000-2
        // Table 75), so the cell is a root, and forms and Type 3 fonts without resources inside it take the pattern's,
        // never those of the page the pattern is painted on. That keeps the cell independent of where it is used, as
        // the pattern is parsed once and its recording shared. The cell's CTM starts at the identity in pattern space;
        // the pattern matrix places that space when the pattern paints.
        PdfContentHost patternHost = new(document, resources ?? PdfResourceNode.CreateEmpty(document), null);
        PdfGraphicsState cellState = new(patternHost.Resources, boundingBox, state);
        PdfContentStreamRenderer contentRenderer = new(new PdfRenderer(document.LoggerFactory), patternHost);
        PdfParseContext parseContext = new(streamData, document, new PdfContentStreamCursor());
        contentRenderer.RenderContext(recorder, ref parseContext, cellState);

        state.RecursionGuard.Remove(patternReference.ObjectNumber);
        recorder.Process(new EndScopeCommand());

        return recorder;
    }

    private static PdfShadingPattern? ParseShadingPattern(PdfObject patternObject, PdfGraphicsState state)
    {
        PdfDictionary dictionary = patternObject.Dictionary;

        PdfArray? matrixArray = dictionary.GetArray(PdfTokens.MatrixKey);
        PdfMatrix matrix = matrixArray.GetMatrix() ?? PdfMatrix.Identity;

        PdfShading? shading = PdfShading.GetShading(dictionary, PdfTokens.ShadingKey, state.ExecutionObserver);

        if (shading == null)
        {
            return null;
        }

        PdfGraphicsStateParameters? extGState = PdfGraphicsStateParameters.GetGraphicsStateParameters(dictionary, PdfTokens.ExtGStateKey);

        return new PdfShadingPattern(shading, matrix, extGState);
    }

    private static PdfResourceNode? ReadResources(PdfDictionary dictionary)
    {
        PdfResourceDictionary? resourceDictionary = PdfResourceDictionary.GetResourceDictionary(dictionary, PdfTokens.ResourcesKey);

        if (resourceDictionary == null)
        {
            return null;
        }

        return new PdfResourceNode(dictionary.Document, resourceDictionary, null);
    }
}
