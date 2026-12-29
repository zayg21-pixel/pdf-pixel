using System;
using System.Collections.Generic;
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
using PdfPixel.Imaging.Encoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Snap;

namespace PdfPixel.Examples;

/// <summary>
/// Working with the colorants of a PDF page, its process and spot inks: listing them, keeping them separate while the page
/// is drawn, showing only some of them, and extracting each one as a plate, as for printing.
/// </summary>
internal static class ColorantExamples
{
    private const string Format = "Colorants";
    private const string SourceFile = "spot-colorants.pdf";
    private const float Scale = 2f;

    /// <summary>
    /// Runs every colorant example.
    /// </summary>
    public static void Run()
    {
        Console.WriteLine($"[Colorants] Reading the colorants of {SourceFile}...");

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

        ListColorants(page);
        CompareSeparationModes(document, page);
        FilterColorants(document, page);
        WritePlates(document, page);
    }

    /// <summary>
    /// Lists the spot colorants the resources of a page declare.
    /// </summary>
    private static void ListColorants(IPdfPage page)
    {
        foreach (PdfNamedColorant colorant in page.Resources.GetSpotColorants())
        {
            Console.WriteLine($"[Colorants]   spot colorant: {colorant.Name}");
        }
    }

    /// <summary>
    /// Renders a page once in every separation mode. The modes differ most where the circles overlap: the blue one
    /// overprints the orange one, which shows only while the colorants are kept separate. The tints differ slightly, as
    /// separate colorants are mixed into RGB instead of being painted with their alternate colors.
    /// </summary>
    private static void CompareSeparationModes(IPdfDocument document, IPdfPage page)
    {
        // Spot colorants are painted with their alternate colors and overprint is ignored: blue replaces orange.
        PdfCommandExecutionParameters never = new() { ColorantSeparation = PdfColorantSeparation.Never };
        RenderPage("never separated", "separation-never.png", document, page, never);

        // Colorants are separated for a page that has spot colorants or overprints, as this one: blue prints over orange.
        PdfCommandExecutionParameters automatic = new() { ColorantSeparation = PdfColorantSeparation.Automatic };
        RenderPage("separated when the page needs it", "separation-automatic.png", document, page, automatic);

        // Colorants are separated for every page. This one looks as with Automatic, which separates it as well.
        PdfCommandExecutionParameters always = new() { ColorantSeparation = PdfColorantSeparation.Always };
        RenderPage("always separated", "separation-always.png", document, page, always);
    }

    /// <summary>
    /// Renders a page showing only its spot colorants, then only its process colorants.
    /// </summary>
    private static void FilterColorants(IPdfDocument document, IPdfPage page)
    {
        // The names of the spot colorants the page declares.
        List<PdfString> spotColorants = [];

        foreach (PdfNamedColorant colorant in page.Resources.GetSpotColorants())
        {
            if (colorant.Name is PdfString name)
            {
                spotColorants.Add(name);
            }
        }

        // The names of the process colorants, reserved by the PDF specification.
        PdfString[] processColorants =
        [
            PdfTintColorSpaceConverter.CyanColorantName,
            PdfTintColorSpaceConverter.MagentaColorantName,
            PdfTintColorSpaceConverter.YellowColorantName,
            PdfTintColorSpaceConverter.BlackColorantName
        ];

        // Colorants can be left out only while they are separate, so keep them apart until they are mixed into RGB.
        PdfCommandExecutionParameters spotOnly = new()
        {
            ColorantSeparation = PdfColorantSeparation.Always,
            VisibleColorants = spotColorants
        };
        RenderPage("the spot colorants", "visible-spot.png", document, page, spotOnly);

        PdfCommandExecutionParameters processOnly = new()
        {
            ColorantSeparation = PdfColorantSeparation.Always,
            VisibleColorants = processColorants
        };
        RenderPage("the process colorants", "visible-process.png", document, page, processOnly);
    }

    /// <summary>
    /// Renders a page to an RGB image, its colorants mixed as on screen.
    /// </summary>
    /// <param name="description">Text naming this variant on the console.</param>
    /// <param name="outputFileName">Name of the PNG written to the output folder.</param>
    /// <param name="document">Document of the page.</param>
    /// <param name="page">Page to render.</param>
    /// <param name="executionParameters">How colorants are kept apart and which of them are shown.</param>
    private static void RenderPage(
        string description,
        string outputFileName,
        IPdfDocument document,
        IPdfPage page,
        PdfCommandExecutionParameters executionParameters)
    {
        // The pixels the page is drawn onto: 8-bit red, green and blue.
        PdfImageChannel[] rgbChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2)];
        PdfImageSamples pixels = CreateSamples(page, rgbChannels);

        // White paper under the page, so the image is opaque.
        PdfPaint paperPaint = new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, PdfColors.RgbWhite);

        DrawPage(document, page, pixels, PdfDeviceRgbColorSpaceConverter.Instance, executionParameters, paperPaint);

        string outputPath = ExamplePaths.Output(Format, outputFileName);
        File.WriteAllBytes(outputPath, PdfImageSamplesPngEncoder.Encode(pixels));

        Console.WriteLine($"[Colorants]   {description} -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Draws a page onto one channel per colorant, unmixed, and writes each channel as a grayscale PNG: black where the
    /// colorant is solid, white where there is none.
    /// </summary>
    private static void WritePlates(IPdfDocument document, IPdfPage page)
    {
        // One channel per colorant, by name: Cyan, Magenta, Yellow and Black, then the spot colorants of the page. A spot
        // colorant without a channel of its own would be painted with its alternate color, into the first four.
        PdfImageChannel[] colorantChannels = PdfImageChannel.FromPage(page);
        PdfImageSamples separations = CreateSamples(page, colorantChannels);

        // Channels naming spot colorants need the colorants kept separate.
        PdfCommandExecutionParameters executionParameters = new() { ColorantSeparation = PdfColorantSeparation.Always };

        // The paper is no colorant, so nothing is painted under the page: samples at 0 hold no ink.
        DrawPage(document, page, separations, PdfDeviceCmykColorSpaceConverter.Instance, executionParameters, paperPaint: null);

        for (int channelIndex = 0; channelIndex < colorantChannels.Length; channelIndex++)
        {
            // A plate holds a single channel; the converter picks it out of all the others by its name.
            PdfImageChannel[] plateChannels = [colorantChannels[channelIndex]];
            PdfImageSamples plate = CreateSamples(page, plateChannels);
            PdfImageSamplesConverter converter = new(separations, plate);

            // Converts row by row, as when sending the plate to a device; the whole plate is kept here only for the PNG.
            for (int rowIndex = 0; rowIndex < plate.Height; rowIndex++)
            {
                Span<byte> plateRow = plate.GetRow(rowIndex);
                converter.Convert(separations.GetRow(rowIndex), plateRow);

                // A sample is the amount of ink, where a grayscale PNG stores the amount of light.
                for (int column = 0; column < plateRow.Length; column++)
                {
                    plateRow[column] = (byte)(byte.MaxValue - plateRow[column]);
                }
            }

            // Colorant names may hold any character, so the file is numbered in channel order.
            string outputPath = ExamplePaths.Output(Format, $"plate-{channelIndex}.png");
            File.WriteAllBytes(outputPath, PdfImageSamplesPngEncoder.Encode(plate));

            Console.WriteLine($"[Colorants]   plate of {colorantChannels[channelIndex]} -> {ExamplePaths.Relative(outputPath)}");
        }
    }

    /// <summary>
    /// Returns empty 8-bit samples of the size of the scaled page, holding the given channels.
    /// </summary>
    private static PdfImageSamples CreateSamples(IPdfPage page, PdfImageChannel[] channels)
    {
        PdfSize outputSize = page.CropBox.GetTransformedSize(rotation: 0, Scale);

        return new PdfImageSamples((int)outputSize.Width, (int)outputSize.Height, PdfImageSampleFormat.Integer, 8, channels, isPremultiplied: false);
    }

    /// <summary>
    /// Draws the content of a page onto samples.
    /// </summary>
    /// <param name="document">Document of the page.</param>
    /// <param name="page">Page to draw.</param>
    /// <param name="samples">Samples to draw onto.</param>
    /// <param name="colorSpace">Color space of the samples.</param>
    /// <param name="executionParameters">How colorants are kept apart and which of them are shown.</param>
    /// <param name="paperPaint">Paint of the paper under the page, or null for none.</param>
    private static void DrawPage(
        IPdfDocument document,
        IPdfPage page,
        PdfImageSamples samples,
        PdfColorSpaceConverter colorSpace,
        PdfCommandExecutionParameters executionParameters,
        PdfPaint? paperPaint)
    {
        // The execution state, cache and surface are those of the PDF examples, with the given color space.
        IPdfExecutionObserver executionObserver = new PdfCancellationExecutionObserver(CancellationToken.None);
        PdfCommandExecutionContext executionContext = new(
            executionParameters,
            document.OptionalContentProperties.GetDefaultStates(),
            PdfAnnotationStates.Empty,
            executionObserver);
        PdfSnapCache snapCache = new();
        PdfSnapSurfaceParameters surfaceParameters = new(colorSpace, document.MemoryPool, snapCache);
        using PdfSnapSurface surface = new(samples, surfaceParameters, executionContext, NullLogger<PdfSnapSurface>.Instance);

        surface.Process(SaveStateCommand.Instance);

        try
        {
            surface.ApplyPageTransformations(page.CropBox, rotation: 0, Scale);

            // Records the page content, then draws it as the page group, which holds the colorants of the page.
            PdfRenderingParameters renderingParameters = new();
            PdfCommandRecorder pageContent = new();
            page.Render(pageContent, renderingParameters, executionObserver);
            surface.Process(page.CreatePageGroup(pageContent, paperPaint));
        }
        finally
        {
            surface.Process(RestoreStateCommand.Instance);
        }
    }
}
