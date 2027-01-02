using System;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.Canvas;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Functions;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Pattern;
using PdfPixel.Shading;
using PdfPixel.Snap;
using PdfPixel.Text.Layout;
using PdfPixel.Transparency;

namespace PdfPixel.Examples;

/// <summary>
/// Drawing without a PDF document: paths, patterns, images, text, layers and masks are recorded through a
/// <see cref="PdfCanvas"/>, and the recording is drawn to a raster image.
/// </summary>
internal static class CanvasExamples
{
    private const string Format = "Canvas";

    // The picture is a grid of cells, each showing one feature with its title below.
    private const int ColumnCount = 5;
    private const int RowCount = 3;
    private const float Margin = 20f;
    private const float CellWidth = 200f;
    private const float CellHeight = 170f;
    private const float ColumnStep = 230f;
    private const float RowStep = 215f;
    private const float PageWidth = Margin + (ColumnCount * ColumnStep);
    private const float PageHeight = Margin + (RowCount * RowStep);

    /// <summary>
    /// Runs every canvas example.
    /// </summary>
    public static void Run()
    {
        Console.WriteLine("[Canvas] Recording paths, patterns, images, text, layers and masks...");

        // Fonts come from the font substitutor and working memory from the pool; the resources share both, with the
        // decoded images, between everything drawn. Disposed in reverse order, so the resources go first.
        ILoggerFactory loggerFactory = NullLoggerFactory.Instance;
        using PdfMemoryPool memoryPool = new();
        using PdfFontSubstitutor fontSubstitutor = PdfFontSubstitutorFactory.Create(loggerFactory);
        using PdfCanvasResources resources = new(loggerFactory, fontSubstitutor, memoryPool);

        // A canvas draws onto a command processor. A recorder keeps the commands, to draw them later at any scale; a
        // canvas over a PdfSnapSurface would draw them at once.
        PdfCommandRecorder recording = new();
        PdfCanvas canvas = new(recording, resources);

        // The recording refers to the images, so they are disposed only after it is drawn.
        using PdfCanvasImage photo = LoadImage(canvas, "Jpeg", "baboon.jpg", PdfCanvasImageFormat.Jpeg);
        using PdfCanvasImage translucentPhoto = LoadImage(canvas, "Jpx", "baboon-alpha.jp2", PdfCanvasImageFormat.Jpeg2000);
        using PdfCanvasImage pixelated = CreatePixelImage(canvas, PdfImageInterpolation.Nearest);
        using PdfCanvasImage interpolated = CreatePixelImage(canvas, PdfImageInterpolation.Smooth);

        // White paper, so the image is opaque.
        canvas.DrawPath(CreateRectangle(0f, 0f, PageWidth, PageHeight), CreateFill(1f, 1f, 1f));

        DrawCell(canvas, 0, "Paths", DrawPaths);
        DrawCell(canvas, 1, "Gradients", DrawGradients);
        DrawCell(canvas, 2, "Patterns", DrawPatterns);
        DrawCell(canvas, 3, "Color spaces", DrawColorSpaces);
        DrawCell(canvas, 4, "Images", cell => DrawImages(cell, photo, translucentPhoto, pixelated, interpolated));
        DrawCell(canvas, 5, "Fonts", DrawFonts);
        DrawCell(canvas, 6, "Text layout", DrawTextLayout);
        DrawCell(canvas, 7, "Text outline and clip", cell => DrawTextStyles(cell, photo));
        DrawCell(canvas, 8, "Repeated recording", DrawRepeatedRecording);
        DrawCell(canvas, 9, "Without and with a layer", DrawLayers);
        DrawCell(canvas, 10, "Blend modes", cell => DrawBlendModes(cell, photo));
        DrawCell(canvas, 11, "Luminosity mask", cell => DrawLuminosityMask(cell, photo));
        DrawCell(canvas, 12, "Alpha mask", cell => DrawAlphaMask(cell, photo));

        // One recording gives a sharp image at every scale.
        Render(recording, memoryPool, scale: 1f, "canvas-scale-1.png");
        Render(recording, memoryPool, scale: 2f, "canvas-scale-2.png");
    }

    /// <summary>
    /// Fills, strokes, dashes, curves and the two fill rules.
    /// </summary>
    private static void DrawPaths(PdfCanvas canvas)
    {
        // The origin is the top-left corner and y grows downwards.
        PdfPathBuilder roundedBuilder = new();
        roundedBuilder.AddRoundRect(new PdfRectangle(0f, 0f, 90f, 70f), cornerRadiusX: 15f, cornerRadiusY: 15f);
        PdfPath rounded = roundedBuilder.ToPath();

        // Fill and stroke are two draws with two paints.
        canvas.DrawPath(rounded, CreateFill(0.75f, 0.88f, 1f));
        canvas.DrawPath(rounded, CreateStroke(3f, 0.1f, 0.35f, 0.7f));

        // A dash pattern alternates the lengths of dashes and gaps; round caps extend each dash.
        PdfStrokeStyle dashedStyle = new(
            lineWidth: 5f,
            lineCap: PdfStrokeCap.Round,
            lineJoin: PdfStrokeJoin.Round,
            dashPattern: [12f, 10f]);
        PdfPaint dashedPaint = new PdfPaint(dashedStyle).WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, CreateRgb(0.85f, 0.3f, 0.1f));

        PdfPathBuilder curveBuilder = new();
        curveBuilder.MoveTo(110f, 65f);
        curveBuilder.CubicTo(130f, -40f, 170f, 110f, 195f, 5f);
        canvas.DrawPath(curveBuilder.ToPath(), dashedPaint);

        // The fill rule decides what is inside a path that crosses itself: the star's center is filled under the
        // winding rule and left open under even-odd.
        PdfPaint starPaint = CreateFill(0.95f, 0.7f, 0.1f);
        canvas.DrawPath(CreateStar(new PdfPoint(45f, 125f), 45f, PdfPathFillType.Winding), starPaint);
        canvas.DrawPath(CreateStar(new PdfPoint(150f, 125f), 45f, PdfPathFillType.EvenOdd), starPaint);
    }

    /// <summary>
    /// An axial and a radial gradient, each painted through a clip.
    /// </summary>
    private static void DrawGradients(PdfCanvas canvas)
    {
        PdfColorSpaceConverter rgb = PdfDeviceRgbColorSpaceConverter.Instance;

        // A gradient carries its own colors, so its paint only names their color space.
        PdfPaint gradientPaint = new PdfPaint(PdfPaintStyle.Fill).WithColorSpace(rgb);
        PdfRange unitDomain = new(0f, 1f);

        // Along a line, from blue to yellow. DrawShading paints everything inside the clip, so the clip gives the
        // gradient its shape.
        PdfAxialGradient axialGradient = new(
            new PdfPoint(0f, 0f),
            new PdfPoint(200f, 0f),
            unitDomain,
            extendStart: true,
            extendEnd: true);
        PdfShading axialShading = CreateShading(PdfShadingType.Axial, axialGradient, rgb, [0.1f, 0.3f, 0.9f], [1f, 0.85f, 0.2f]);

        PdfPathBuilder barBuilder = new();
        barBuilder.AddRoundRect(new PdfRectangle(0f, 0f, 200f, 60f), cornerRadiusX: 12f, cornerRadiusY: 12f);

        // The clip is part of the state, so Restore removes it.
        canvas.Save();
        canvas.DrawPath(barBuilder.ToPath(), new PdfPaint(PdfPaintStyle.Clip));
        canvas.DrawShading(axialShading, gradientPaint);
        canvas.Restore();

        // Between two circles: the off-center start circle looks like a highlight on a ball.
        PdfRadialGradient radialGradient = new(
            new PdfPoint(85f, 105f),
            0f,
            new PdfPoint(100f, 120f),
            50f,
            unitDomain,
            extendStart: false,
            extendEnd: false);
        PdfShading radialShading = CreateShading(PdfShadingType.Radial, radialGradient, rgb, [1f, 1f, 1f], [0.8f, 0.1f, 0.2f]);
        canvas.DrawShading(radialShading, gradientPaint);
    }

    /// <summary>
    /// Text, strokes and fills painted with gradients and with repeated tiles.
    /// </summary>
    private static void DrawPatterns(PdfCanvas canvas)
    {
        // Concat does not move a pattern: it stays where its own matrix puts it on the page, recording or layer it is
        // painted in. Recorded together, shapes and patterns move as one.
        PdfCommandRecorder patternRecording = new();
        PdfCanvas patterns = canvas.CreateLayer(patternRecording);
        PdfPaint fill = new(PdfPaintStyle.Fill);

        // As a pattern, a gradient paints whatever the paint draws, with no clip.
        PdfAxialGradient gradient = new(
            new PdfPoint(0f, 0f),
            new PdfPoint(CellWidth, 0f),
            new PdfRange(0f, 1f),
            extendStart: true,
            extendEnd: true);
        PdfShading shading = CreateShading(PdfShadingType.Axial, gradient, PdfDeviceRgbColorSpaceConverter.Instance, [0.1f, 0.3f, 0.9f], [0.95f, 0.3f, 0.4f]);
        PdfShadingPattern gradientPattern = new(shading, PdfMatrix.Identity);

        PdfSubstitutionInfo font = CreateFont("Helvetica", PdfSubstitutionInfo.BoldWeight);
        PdfTextLayout text = patterns.CreateText("Gradient", font, fontSize: 46f);
        patterns.DrawText(text, new PdfPoint(0f, 0f), fill.WithPattern(gradientPattern));

        PdfPathBuilder frameBuilder = new();
        frameBuilder.AddRoundRect(new PdfRectangle(5f, 67f, 90f, 107f), cornerRadiusX: 12f, cornerRadiusY: 12f);
        PdfStrokeStyle frameStyle = new(lineWidth: 10f);
        patterns.DrawPath(frameBuilder.ToPath(), new PdfPaint(frameStyle).WithPattern(gradientPattern));

        // A colored tile keeps the colors it is recorded with.
        const float dotStep = 12f;
        PdfCommandRecorder dotRecording = new();
        PdfCanvas dot = canvas.CreateLayer(dotRecording);
        PdfPathBuilder dotBuilder = new();
        dotBuilder.AddCircle(new PdfPoint(dotStep / 2f, dotStep / 2f), 4f);
        dot.DrawPath(CreateRectangle(0f, 0f, dotStep, dotStep), CreateFill(1f, 0.93f, 0.7f));
        dot.DrawPath(dotBuilder.ToPath(), CreateFill(0.9f, 0.4f, 0.1f));

        PdfTiling dotTiling = new(new PdfRectangle(0f, 0f, dotStep, dotStep), dotStep, dotStep);
        PdfTilingPattern dotPattern = new(dotRecording, dotTiling, PdfTilingPaintType.Colored, PdfMatrix.Identity);
        patterns.DrawPath(CreateRectangle(105f, 62f, 95f, 50f), fill.WithPattern(dotPattern));

        // An uncolored tile is only a shape, painted in the color of the paint. The matrix turns the lines.
        const float lineStep = 8f;
        PdfCommandRecorder lineRecording = new();
        PdfCanvas line = canvas.CreateLayer(lineRecording);
        line.DrawPath(CreateRectangle(0f, 0f, lineStep, 3f), fill);

        PdfTiling lineTiling = new(new PdfRectangle(0f, 0f, lineStep, lineStep), lineStep, lineStep);
        PdfTilingPattern linePattern = new(lineRecording, lineTiling, PdfTilingPaintType.Uncolored, PdfMatrix.CreateRotationDegrees(45f));
        patterns.DrawPath(CreateRectangle(0f, 122f, 95f, 48f), CreateFill(0.1f, 0.5f, 0.3f).WithPattern(linePattern));
        patterns.DrawPath(CreateRectangle(105f, 122f, 95f, 48f), CreateFill(0.5f, 0.2f, 0.7f).WithPattern(linePattern));

        canvas.DrawRecording(patternRecording);
    }

    /// <summary>
    /// Colors given in gray, RGB and CMYK.
    /// </summary>
    private static void DrawColorSpaces(PdfCanvas canvas)
    {
        // Components go from 0 to 1. Gray and RGB add light, so 1 is the brightest...
        PdfPaint fill = new(PdfPaintStyle.Fill);
        DrawSwatches(canvas, 0f, fill, PdfDeviceGrayColorSpaceConverter.Instance, [[0f], [0.35f], [0.6f], [0.85f]]);
        DrawSwatches(canvas, 60f, fill, PdfDeviceRgbColorSpaceConverter.Instance, [[1f, 0f, 0f], [0f, 1f, 0f], [0f, 0f, 1f], [1f, 1f, 0f]]);

        // ...while CMYK names amounts of ink, so 0 is paper.
        DrawSwatches(canvas, 120f, fill, PdfDeviceCmykColorSpaceConverter.Instance, [[1f, 0f, 0f, 0f], [0f, 1f, 0f, 0f], [0f, 0f, 1f, 0f], [0f, 0f, 0f, 1f]]);
    }

    /// <summary>
    /// Image files, and an image of pixels made in memory.
    /// </summary>
    private static void DrawImages(
        PdfCanvas canvas,
        PdfCanvasImage photo,
        PdfCanvasImage translucentPhoto,
        PdfCanvasImage pixelated,
        PdfCanvasImage interpolated)
    {
        // An image is stretched over its destination, and keeps its own colors.
        PdfPaint imagePaint = new(PdfPaintStyle.Fill);
        canvas.DrawImage(photo, new PdfRectangle(0f, 0f, 95f, 80f), imagePaint);

        // The alpha of an image file shows what is below.
        canvas.DrawPath(CreateRectangle(105f, 30f, 95f, 20f), CreateFill(0.9f, 0.3f, 0.1f));
        canvas.DrawImage(translucentPhoto, new PdfRectangle(105f, 0f, 200f, 80f), imagePaint);

        // The same pixels enlarged by the nearest pixel and smoothly. An image is created with its interpolation.
        canvas.DrawImage(pixelated, new PdfRectangle(0f, 90f, 95f, 170f), imagePaint);
        canvas.DrawImage(interpolated, new PdfRectangle(105f, 90f, 200f, 170f), imagePaint);
    }

    /// <summary>
    /// Families, weights, italics and characters the font lacks.
    /// </summary>
    private static void DrawFonts(PdfCanvas canvas)
    {
        PdfPaint black = CreateFill(0f, 0f, 0f);

        // Helvetica, Times, Courier, Symbol and ZapfDingbats are built in. Any other family is looked up among the
        // system fonts and those registered with the font substitutor.
        PdfSubstitutionInfo helvetica = CreateFont("Helvetica", PdfSubstitutionInfo.NormalWeight);
        PdfSubstitutionInfo helveticaBold = CreateFont("Helvetica", PdfSubstitutionInfo.BoldWeight);
        PdfSubstitutionInfo courier = CreateFont("Courier", PdfSubstitutionInfo.NormalWeight);
        PdfSubstitutionInfo timesItalic = new(
            "Times",
            PdfSubstitutionInfo.NormalWeight,
            PdfSubstitutionInfo.NormalWidth,
            PdfSubstitutionInfo.NominalItalicAngle);

        // Text is laid out once and drawn from its top-left corner as often as needed.
        canvas.DrawText(canvas.CreateText("Helvetica", helvetica, fontSize: 24f), new PdfPoint(0f, 0f), black);
        canvas.DrawText(canvas.CreateText("Helvetica bold", helveticaBold, fontSize: 24f), new PdfPoint(0f, 34f), black);
        canvas.DrawText(canvas.CreateText("Times italic", timesItalic, fontSize: 24f), new PdfPoint(0f, 68f), black);
        canvas.DrawText(canvas.CreateText("Courier", courier, fontSize: 24f), new PdfPoint(0f, 102f), black);

        // Characters a font lacks are taken from other fonts, when the system has them.
        canvas.DrawText(canvas.CreateText("Mixed Привет 日本語", helvetica, fontSize: 20f), new PdfPoint(0f, 138f), black);
    }

    /// <summary>
    /// Wrapped and aligned text, and a frame around its measured size.
    /// </summary>
    private static void DrawTextLayout(PdfCanvas canvas)
    {
        PdfSubstitutionInfo font = CreateFont("Times", PdfSubstitutionInfo.NormalWeight);
        PdfPaint textPaint = CreateFill(0f, 0f, 0f);

        // Lines wrap at the maximum width and are aligned within it; line breaks start new lines.
        PdfTextLayoutOptions centeredOptions = new()
        {
            MaximumWidth = CellWidth,
            Alignment = PdfTextAlignment.Centered
        };
        PdfTextLayout centered = canvas.CreateText("Long text wraps between words and is centered.\nThis is a new line.", font, fontSize: 15f, centeredOptions);
        canvas.DrawText(centered, new PdfPoint(0f, 0f), textPaint);

        // Spacing, scaling and the distance between lines can be set too.
        PdfTextLayoutOptions spacedOptions = new()
        {
            CharacterSpacing = 3f,
            HorizontalScaling = 0.8f,
            LineHeight = 26f
        };
        PdfTextLayout spaced = canvas.CreateText("Spaced letters\nand lines", font, fontSize: 18f, spacedOptions);

        // The layout knows its size before it is drawn.
        const float padding = 6f;
        float top = centered.Height + 20f;
        PdfPath frame = CreateRectangle(0f, top, spaced.Width + (2f * padding), spaced.Height + (2f * padding));
        canvas.DrawPath(frame, CreateStroke(1f, 0.1f, 0.35f, 0.7f));
        canvas.DrawText(spaced, new PdfPoint(padding, top + padding), textPaint);
    }

    /// <summary>
    /// Text drawn as an outline, and text as a clip.
    /// </summary>
    private static void DrawTextStyles(PdfCanvas canvas, PdfCanvasImage photo)
    {
        PdfSubstitutionInfo font = CreateFont("Helvetica", PdfSubstitutionInfo.BoldWeight);

        // The style of the paint decides whether text is filled, stroked or added to the clip.
        PdfTextLayout outlined = canvas.CreateText("Outline", font, fontSize: 52f);
        canvas.DrawText(outlined, new PdfPoint(0f, 0f), CreateStroke(1.5f, 0.8f, 0.1f, 0.2f));

        PdfTextLayout clip = canvas.CreateText("Photo", font, fontSize: 68f);
        PdfPaint imagePaint = new(PdfPaintStyle.Fill);

        canvas.Save();
        canvas.DrawText(clip, new PdfPoint(0f, 80f), new PdfPaint(PdfPaintStyle.Clip));
        canvas.DrawImage(photo, new PdfRectangle(0f, 80f, 200f, 170f), imagePaint);
        canvas.Restore();
    }

    /// <summary>
    /// One recording drawn several times, each under its own matrix.
    /// </summary>
    private static void DrawRepeatedRecording(PdfCanvas canvas)
    {
        const int petalCount = 12;

        // A layer is a canvas over a recorder of its own, sharing the resources of the canvas that creates it.
        PdfCommandRecorder petalRecording = new();
        PdfCanvas petal = canvas.CreateLayer(petalRecording);

        PdfPathBuilder petalBuilder = new();
        petalBuilder.AddOval(new PdfRectangle(20f, -12f, 80f, 12f));
        PdfPath petalPath = petalBuilder.ToPath();
        petal.DrawPath(petalPath, CreateFill(0.9f, 0.4f, 0.6f).WithAlpha(0.5f));
        petal.DrawPath(petalPath, CreateStroke(1f, 0.6f, 0.1f, 0.3f));

        for (int petalIndex = 0; petalIndex < petalCount; petalIndex++)
        {
            // The matrix concatenated last applies first: the petal is turned, then moved to the center.
            canvas.Save();
            canvas.Concat(PdfMatrix.CreateTranslation(CellWidth / 2f, CellHeight / 2f));
            canvas.Concat(PdfMatrix.CreateRotationDegrees(petalIndex * 360f / petalCount));
            canvas.DrawRecording(petalRecording);
            canvas.Restore();
        }
    }

    /// <summary>
    /// The difference between fading every shape and fading a layer.
    /// </summary>
    private static void DrawLayers(PdfCanvas canvas)
    {
        const float alpha = 0.5f;

        // Two translucent shapes show through each other where they overlap.
        canvas.DrawPath(CreateRectangle(0f, 20f, 60f, 80f), CreateFill(0.9f, 0.2f, 0.2f).WithAlpha(alpha));
        canvas.DrawPath(CreateRectangle(30f, 60f, 60f, 80f), CreateFill(0.2f, 0.3f, 0.9f).WithAlpha(alpha));

        // A layer is composited first, with opaque shapes here, and only the result is translucent.
        PdfCommandRecorder layerRecording = new();
        PdfCanvas layer = canvas.CreateLayer(layerRecording);
        layer.DrawPath(CreateRectangle(110f, 20f, 60f, 80f), CreateFill(0.9f, 0.2f, 0.2f));
        layer.DrawPath(CreateRectangle(140f, 60f, 60f, 80f), CreateFill(0.2f, 0.3f, 0.9f));

        // Only the alpha, blend mode and color conversion of this paint are used, not its color.
        PdfPaint layerPaint = new PdfPaint(PdfPaintStyle.Fill).WithAlpha(alpha);
        canvas.DrawLayer(layerRecording, layerPaint);
    }

    /// <summary>
    /// The same bars over a photo in four blend modes.
    /// </summary>
    private static void DrawBlendModes(PdfCanvas canvas, PdfCanvasImage photo)
    {
        PdfPaint imagePaint = new(PdfPaintStyle.Fill);
        canvas.DrawImage(photo, new PdfRectangle(0f, 0f, CellWidth, CellHeight), imagePaint);

        PdfBlendMode[] blendModes = [PdfBlendMode.Multiply, PdfBlendMode.Screen, PdfBlendMode.Difference, PdfBlendMode.Luminosity];
        PdfPaint barPaint = CreateFill(0.2f, 0.7f, 0.9f);

        for (int modeIndex = 0; modeIndex < blendModes.Length; modeIndex++)
        {
            // The blend mode decides how the color mixes with what is already there.
            canvas.DrawPath(CreateRectangle(10f + (modeIndex * 47f), 20f, 38f, 130f), barPaint.WithBlendMode(blendModes[modeIndex]));
        }
    }

    /// <summary>
    /// A photo fading out along a gradient.
    /// </summary>
    private static void DrawLuminosityMask(PdfCanvas canvas, PdfCanvasImage photo)
    {
        PdfColorSpaceConverter gray = PdfDeviceGrayColorSpaceConverter.Instance;
        PdfRectangle bounds = new(0f, 0f, CellWidth, CellHeight);

        // White shows and black hides, with everything between translucent.
        PdfAxialGradient gradient = new(
            new PdfPoint(0f, 0f),
            new PdfPoint(CellWidth, 0f),
            new PdfRange(0f, 1f),
            extendStart: true,
            extendEnd: true);
        PdfShading whiteToBlack = CreateShading(PdfShadingType.Axial, gradient, gray, [1f], [0f]);

        PdfCommandRecorder maskRecording = new();
        PdfCanvas mask = canvas.CreateLayer(maskRecording);
        mask.DrawShading(whiteToBlack, new PdfPaint(PdfPaintStyle.Fill).WithColorSpace(gray));

        // Like the clip, the mask is part of the state.
        PdfPaint imagePaint = new(PdfPaintStyle.Fill);
        canvas.Save();
        canvas.SetSoftMask(maskRecording, bounds, PdfSoftMaskSubtype.Luminosity);
        canvas.DrawImage(photo, bounds, imagePaint);
        canvas.Restore();
    }

    /// <summary>
    /// A photo seen through translucent circles.
    /// </summary>
    private static void DrawAlphaMask(PdfCanvas canvas, PdfCanvasImage photo)
    {
        const int circleCount = 4;
        PdfRectangle bounds = new(0f, 0f, CellWidth, CellHeight);

        // The alpha of the mask counts here and its colors do not.
        PdfCommandRecorder maskRecording = new();
        PdfCanvas mask = canvas.CreateLayer(maskRecording);

        for (int circleIndex = 0; circleIndex < circleCount; circleIndex++)
        {
            PdfPathBuilder circleBuilder = new();
            circleBuilder.AddCircle(new PdfPoint(35f + (circleIndex * 43f), 45f + (circleIndex * 27f)), 35f);
            mask.DrawPath(circleBuilder.ToPath(), CreateFill(0f, 0f, 0f).WithAlpha((circleIndex + 1f) / circleCount));
        }

        // ClearSoftMask removes the mask without restoring the rest of the state.
        PdfPaint imagePaint = new(PdfPaintStyle.Fill);
        canvas.SetSoftMask(maskRecording, bounds, PdfSoftMaskSubtype.Alpha);
        canvas.DrawImage(photo, bounds, imagePaint);
        canvas.ClearSoftMask();
    }

    /// <summary>
    /// Draws one cell of the grid: its content, from its own top-left corner, and its title.
    /// </summary>
    /// <param name="canvas">The canvas of the whole picture.</param>
    /// <param name="cellIndex">Position in the grid, row by row.</param>
    /// <param name="title">Title written below the content.</param>
    /// <param name="drawContent">Draws the content of the cell.</param>
    private static void DrawCell(PdfCanvas canvas, int cellIndex, string title, Action<PdfCanvas> drawContent)
    {
        float left = Margin + (cellIndex % ColumnCount * ColumnStep);
        float top = Margin + (cellIndex / ColumnCount * RowStep);

        // Save and Restore keep the matrix, clip and mask of one cell away from the next.
        canvas.Save();

        try
        {
            canvas.Concat(PdfMatrix.CreateTranslation(left, top));
            drawContent(canvas);

            PdfSubstitutionInfo titleFont = CreateFont("Helvetica", PdfSubstitutionInfo.NormalWeight);
            PdfTextLayout titleLayout = canvas.CreateText(title, titleFont, fontSize: 12f);
            canvas.DrawText(titleLayout, new PdfPoint(0f, CellHeight + 8f), CreateFill(0.35f, 0.35f, 0.35f));
        }
        finally
        {
            canvas.Restore();
        }
    }

    /// <summary>
    /// Draws the recording to a PNG.
    /// </summary>
    /// <param name="recording">The recorded picture.</param>
    /// <param name="memoryPool">Pool the surface rents its working memory from.</param>
    /// <param name="scale">Factor applied to the size of the picture.</param>
    /// <param name="outputFileName">Name of the PNG written to the output folder.</param>
    private static void Render(PdfCommandRecorder recording, PdfMemoryPool memoryPool, float scale, string outputFileName)
    {
        int width = (int)(PageWidth * scale);
        int height = (int)(PageHeight * scale);

        // The pixels the picture is drawn onto: 8-bit red, green, blue and alpha, premultiplied.
        PdfImageChannel[] rgbaChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];
        PdfImageSamples pixels = new(width, height, PdfImageSampleFormat.Integer, 8, rgbaChannels, isPremultiplied: true);

        // No document is involved, so the context needs only the rendering options and an observer, which can cancel a
        // long render.
        IPdfExecutionObserver executionObserver = new PdfCancellationExecutionObserver(CancellationToken.None);
        PdfCommandExecutionParameters executionParameters = new();
        PdfCommandExecutionContext executionContext = new(executionParameters, executionObserver);

        // Snap blends in DeviceRGB and keeps the glyphs it rasterizes in the cache.
        PdfSnapCache snapCache = new();
        PdfSnapSurfaceParameters surfaceParameters = new(PdfDeviceRgbColorSpaceConverter.Instance, memoryPool, snapCache);
        using PdfSnapSurface surface = new(pixels, surfaceParameters, executionContext, NullLogger<PdfSnapSurface>.Instance);

        surface.Process(SaveStateCommand.Instance);

        try
        {
            surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateScale(scale, scale)));
            recording.Replay(surface);
        }
        finally
        {
            surface.Process(RestoreStateCommand.Instance);
        }

        string outputPath = ExamplePaths.Output(Format, outputFileName);
        using FileStream output = File.Create(outputPath);
        pixels.WritePng(output, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageSamplesPngOptions.Default);

        Console.WriteLine($"[Canvas]   {width}x{height} -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Creates an image from a file of the input folder.
    /// </summary>
    private static PdfCanvasImage LoadImage(PdfCanvas canvas, string inputFormat, string fileName, PdfCanvasImageFormat imageFormat)
    {
        // The image copies the file and decodes it when it is drawn, so the stream can be closed at once.
        using FileStream file = File.OpenRead(ExamplePaths.Input(inputFormat, fileName));

        return canvas.CreateImage(file, imageFormat);
    }

    /// <summary>
    /// Creates an image of a few RGB pixels made in memory.
    /// </summary>
    private static PdfCanvasImage CreatePixelImage(PdfCanvas canvas, PdfImageInterpolation interpolation)
    {
        const int size = 4;
        PdfImageChannel[] rgbChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2)];
        PdfImageSamples samples = new(size, size, PdfImageSampleFormat.Integer, 8, rgbChannels, isPremultiplied: false);

        for (int rowIndex = 0; rowIndex < size; rowIndex++)
        {
            Span<byte> row = samples.GetRow(rowIndex);

            for (int columnIndex = 0; columnIndex < size; columnIndex++)
            {
                int offset = columnIndex * rgbChannels.Length;
                row[offset] = (byte)(columnIndex * 85);
                row[offset + 1] = (byte)(rowIndex * 85);
                row[offset + 2] = (byte)((rowIndex + columnIndex) % 2 * 255);
            }
        }

        PdfCanvasImageOptions options = new() { Interpolation = interpolation };

        return canvas.CreateImage(samples, PdfDeviceRgbColorSpaceConverter.Instance, options);
    }

    /// <summary>
    /// Creates a gradient running evenly from one color to another.
    /// </summary>
    private static PdfShading CreateShading(
        PdfShadingType shadingType,
        PdfShadingContent geometry,
        PdfColorSpaceConverter colorSpace,
        float[] startColor,
        float[] endColor)
    {
        // The function gives the color for every position between 0 and 1; exponent 1 is linear.
        PdfRange unitDomain = new(0f, 1f);
        ExponentialPdfFunction colorFunction = new(startColor, endColor, exponent: 1f, unitDomain, range: null);
        PdfShadingFunction shadingFunction = new([colorFunction]);

        return new PdfShading(
            shadingType,
            colorSpace,
            shadingFunction,
            background: null,
            boundingBox: null,
            antiAlias: false,
            geometry);
    }

    private static void DrawSwatches(PdfCanvas canvas, float top, PdfPaint fill, PdfColorSpaceConverter colorSpace, float[][] colors)
    {
        for (int colorIndex = 0; colorIndex < colors.Length; colorIndex++)
        {
            PdfColor color = new(colors[colorIndex]);
            canvas.DrawPath(CreateRectangle(colorIndex * 51f, top, 46f, 50f), fill.WithSolidColor(colorSpace, color));
        }
    }

    private static PdfPath CreateStar(in PdfPoint center, float radius, PdfPathFillType fillType)
    {
        const int pointCount = 5;
        PdfPathBuilder builder = new();

        for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
        {
            // Joining every second corner of a pentagon makes a star that crosses itself.
            double angle = (pointIndex * 2 * 2 * Math.PI / pointCount) - (Math.PI / 2);
            PdfPoint corner = new(center.X + (radius * (float)Math.Cos(angle)), center.Y + (radius * (float)Math.Sin(angle)));

            if (pointIndex == 0)
            {
                builder.MoveTo(corner);
            }
            else
            {
                builder.LineTo(corner);
            }
        }

        builder.Close();

        return builder.ToPath(fillType);
    }

    private static PdfPath CreateRectangle(float left, float top, float width, float height)
    {
        PdfPathBuilder builder = new();
        builder.AddRect(new PdfRectangle(left, top, left + width, top + height));

        return builder.ToPath();
    }

    private static PdfSubstitutionInfo CreateFont(string family, int weight)
        => new(family, weight, PdfSubstitutionInfo.NormalWidth, italicAngle: 0f);

    private static PdfPaint CreateFill(float red, float green, float blue)
        => new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, CreateRgb(red, green, blue));

    private static PdfPaint CreateStroke(float lineWidth, float red, float green, float blue)
    {
        PdfStrokeStyle strokeStyle = new(lineWidth);

        return new PdfPaint(strokeStyle).WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, CreateRgb(red, green, blue));
    }

    private static PdfColor CreateRgb(float red, float green, float blue) => new([red, green, blue]);
}
