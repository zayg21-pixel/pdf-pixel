using System;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.Memory;
using PdfPixel.Pwg;
using PdfPixel.Snap;

namespace PdfPixel.Examples;

/// <summary>
/// Exporting one PDF page with spot inks to three formats: an RGB image (PNG), a CMYK page for a printer (PWG Raster), and
/// a CMYK image keeping the spot inks (PSD). The channels drawn onto decide what happens to a spot ink: with a channel of
/// its own it is kept, without one it is mixed into the others.
/// </summary>
internal static class ExportExamples
{
    private const string Format = "Export";
    private const string SourceFile = "spot-colorants.pdf";
    private const int Resolution = 144;
    private const float PointsPerInch = 72f;
    private const float Scale = Resolution / PointsPerInch;
    private const int BandHeight = 128;

    /// <summary>
    /// Runs every export example.
    /// </summary>
    public static void Run()
    {
        Console.WriteLine($"[Export] Exporting {SourceFile}...");

        // PdfDocumentReader needs a logger factory, a font substitutor and a memory pool; see the PDF examples.
        ILoggerFactory loggerFactory = NullLoggerFactory.Instance;
        using PdfFontSubstitutor fontSubstitutor = PdfFontSubstitutorFactory.Create(loggerFactory);
        using PdfMemoryPool memoryPool = new();
        PdfDocumentReader reader = new(loggerFactory, fontSubstitutor, memoryPool);

        // The reader parses lazily from the stream it is handed, so give it the whole file in memory.
        byte[] fileBytes = File.ReadAllBytes(ExamplePaths.Input("Pdf", SourceFile));
        using MemoryStream pdfStream = new(fileBytes);
        using IPdfDocument document = reader.Read(pdfStream);
        IPdfPage page = document.Pages[0];

        // The content is recorded once and drawn for every format.
        PdfCommandRecorder pageContent = new();
        PdfRenderingParameters renderingParameters = new();
        page.Render(pageContent, renderingParameters, new PdfCancellationExecutionObserver(CancellationToken.None));

        ExportPng(document, page, pageContent);
        ExportPwg(document, page, pageContent);
        ExportPsd(document, page, pageContent);
    }

    /// <summary>
    /// Writes a page as a PNG file, its colorants mixed into RGB.
    /// </summary>
    private static void ExportPng(IPdfDocument document, IPdfPage page, PdfCommandRecorder pageContent)
    {
        PdfDeviceRgbColorSpaceConverter colorSpace = PdfDeviceRgbColorSpaceConverter.Instance;
        PdfImageChannel[] channels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2)];
        PdfImageSamples pixels = CreatePageSamples(page, channels);

        // White paper under the page, so the image is opaque.
        PdfPaint paperPaint = new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(colorSpace, PdfColors.RgbWhite);

        using PdfSnapSurface surface = CreateSurface(document, pixels, colorSpace);
        DrawPage(page, pageContent, paperPaint, surface, top: 0);

        string outputPath = ExamplePaths.Output(Format, "page.png");
        using FileStream output = File.Create(outputPath);
        pixels.WritePng(output, colorSpace, PdfImageSamplesPngOptions.Default);

        Console.WriteLine($"[Export]   PNG, colorants mixed into RGB -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Writes a page as a PWG Raster file, its colorants mixed into cyan, magenta, yellow and black. The page is drawn and
    /// written in bands, so it is never in memory as a whole.
    /// </summary>
    private static void ExportPwg(IPdfDocument document, IPdfPage page, PdfCommandRecorder pageContent)
    {
        PdfSize pageSize = page.CropBox.GetTransformedSize(rotation: 0, Scale);
        PwgPageInfo info = new()
        {
            Width = (int)pageSize.Width,
            Height = (int)pageSize.Height,
            ColorType = PwgColorType.Cmyk,
            HorizontalResolution = Resolution,
            VerticalResolution = Resolution
        };

        // One band is drawn again for each part of the page. The last time it reaches below the page, which the writer
        // ignores.
        PdfImageChannel[] channels =
        [
            PdfImageChannel.Component(0),
            PdfImageChannel.Component(1),
            PdfImageChannel.Component(2),
            PdfImageChannel.Component(3)
        ];
        PdfImageSamples band = new(info.Width, BandHeight, PdfImageSampleFormat.Integer, info.BitDepth, channels, isPremultiplied: false);
        using PdfSnapSurface surface = CreateSurface(document, band, PdfDeviceCmykColorSpaceConverter.Instance);

        string outputPath = ExamplePaths.Output(Format, "page.pwg");
        using FileStream output = File.Create(outputPath);

        PwgWritingParameters parameters = new() { TotalPageCount = 1 };
        PwgWriter writer = new(output, parameters);
        writer.BeginPage(info);

        for (int top = 0; top < info.Height; top += BandHeight)
        {
            // The paper is no ink, so nothing is painted under the page: the band starts without any.
            band.Clear();
            DrawPage(page, pageContent, paperPaint: null, surface, top);
            writer.WriteBand(band);
        }

        writer.EndPage();

        Console.WriteLine($"[Export]   PWG Raster, colorants mixed into CMYK -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Writes a page as a PSD file with a channel for each of its colorants, none of them mixed.
    /// </summary>
    private static void ExportPsd(IPdfDocument document, IPdfPage page, PdfCommandRecorder pageContent)
    {
        // Cyan, Magenta, Yellow and Black, then the spot colorants of the page, all without ink.
        PdfImageSamples separations = CreatePageSamples(page, PdfImageChannel.FromPage(page));
        separations.Clear();

        using PdfSnapSurface surface = CreateSurface(document, separations, PdfDeviceCmykColorSpaceConverter.Instance);
        DrawPage(page, pageContent, paperPaint: null, surface, top: 0);

        // The spot colorants give each spot channel the color it is displayed in; one not listed is left out of the file.
        PdfImageSamplesPsdOptions options = new()
        {
            SpotColorants = page.Resources.GetSpotColorants(),
            Resolution = Resolution
        };

        string outputPath = ExamplePaths.Output(Format, "page.psd");
        using FileStream output = File.Create(outputPath);

        // Every channel is named, so there is no color space to give.
        separations.WritePsd(output, colorSpace: null, options);

        Console.WriteLine($"[Export]   PSD, {string.Join(", ", separations.Channels)} -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Returns 8-bit samples of the size of the scaled page, holding the given channels.
    /// </summary>
    private static PdfImageSamples CreatePageSamples(IPdfPage page, PdfImageChannel[] channels)
    {
        PdfSize pageSize = page.CropBox.GetTransformedSize(rotation: 0, Scale);

        return new PdfImageSamples((int)pageSize.Width, (int)pageSize.Height, PdfImageSampleFormat.Integer, 8, channels, isPremultiplied: false);
    }

    /// <summary>
    /// Returns a surface drawing onto samples, which keeps colorants separate until they reach the samples.
    /// </summary>
    private static PdfSnapSurface CreateSurface(IPdfDocument document, PdfImageSamples samples, PdfColorSpaceConverter colorSpace)
    {
        // Blue overprints orange on this page, which shows only while the colorants are separate.
        PdfCommandExecutionParameters executionParameters = new() { ColorantSeparation = PdfColorantSeparation.Always };
        PdfCommandExecutionContext executionContext = new(
            executionParameters,
            document.OptionalContentProperties.GetDefaultStates(),
            PdfAnnotationStates.Empty,
            new PdfCancellationExecutionObserver(CancellationToken.None));
        PdfSnapSurfaceParameters surfaceParameters = new(colorSpace, document.MemoryPool, new PdfSnapCache());

        return new PdfSnapSurface(samples, surfaceParameters, executionContext, NullLogger<PdfSnapSurface>.Instance);
    }

    /// <summary>
    /// Draws the part of a page a surface covers.
    /// </summary>
    /// <param name="page">Page to draw.</param>
    /// <param name="pageContent">Recorded content of the page.</param>
    /// <param name="paperPaint">Paint of the paper under the page, or null for none.</param>
    /// <param name="surface">Surface drawn onto.</param>
    /// <param name="top">Row of the page at the top of the surface.</param>
    private static void DrawPage(IPdfPage page, PdfCommandRecorder pageContent, PdfPaint? paperPaint, PdfSnapSurface surface, int top)
    {
        surface.Process(SaveStateCommand.Instance);

        try
        {
            surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(0, -top)));
            surface.ApplyPageTransformations(page.CropBox, rotation: 0, Scale);

            // The page group holds the colorants of the page.
            surface.Process(page.CreatePageGroup(pageContent, paperPaint));
        }
        finally
        {
            surface.Process(RestoreStateCommand.Instance);
        }
    }
}
