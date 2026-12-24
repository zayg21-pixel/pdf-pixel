using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Encryption;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Gold.Manifest;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.OptionalContent;
using PdfPixel.Snap;

namespace PdfPixel.Gold.Utilities;

/// <summary>
/// Opens corpus PDFs and renders their pages the same way the console demo does.
/// </summary>
internal static class PdfUtilities
{
    // Snapshots are only comparable when every run renders at the same size, so a page is rendered at
    // its own size unless it has more pixels than this, 8 megabytes of RGBA output, when it is scaled
    // down to fit.
    private const int MaximumPixelCount = 1 << 21;

    // Each output sample is one byte, as the PNG snapshots store them.
    private const int OutputBitsPerComponent = 8;

    // Each output pixel holds RGB followed by alpha.
    private const int OutputChannelCount = 4;

    /// <summary>
    /// Renders the pages <paramref name="entry"/> selects one at a time, or every page when it selects none, with the
    /// Snap rasterizer, as opaque 8-bit RGBA samples, with the entry's password and overprint setting. Fonts not
    /// embedded in the PDF are substituted from <paramref name="fontSubstitutor"/>, and device colors the PDF defines
    /// no profile for convert through what <paramref name="workingMapping"/> maps them to. The document and the pages
    /// rent from <paramref name="memoryPool"/>; a page's samples are valid until the next page is requested.
    /// </summary>
    public static IEnumerable<(int PageNumber, PdfImageSamples Samples)> RenderPages(PdfMemoryPool memoryPool, PdfFontSubstitutor fontSubstitutor, PdfDeviceColorMapping workingMapping, string pdfPath, GoldEntry entry)
    {
        IReadOnlyList<int> pageNumbers = entry.Pages;
        string? password = entry.Password;
        bool applyOverprint = entry.Overprint != false;

        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException($"{pdfPath} is not downloaded; run setup first.", pdfPath);
        }

        // PdfDocumentReader is the entry point for parsing PDF files.
        PdfDocumentReader reader = new(NullLoggerFactory.Instance, fontSubstitutor, memoryPool);

        // The reader parses lazily from the stream it is given, so the whole document is read into
        // memory first and never touches the disk again while it renders.
        using MemoryStream documentStream = new(File.ReadAllBytes(pdfPath));
        using IPdfDocument document = reader.Read(documentStream, request => (request.Reason == PdfCredentialRequestReason.CredentialRequired && password != null) ? new PdfPasswordCredential(password) : null);

        // Checked before anything is rendered, so that a bad page number costs nothing and leaves
        // no half-written output behind.
        foreach (int requestedPage in pageNumbers)
        {
            if (requestedPage > document.Pages.Count)
            {
                throw new InvalidOperationException($"the document has {document.Pages.Count} page(s), which does not cover the requested page {requestedPage}.");
            }
        }

        // Glyph stencils and color converters reused across every page of this document, dropped with it.
        PdfSnapCache snapCache = new();

        // Snap surfaces drawing RGB into the document's memory pool.
        PdfSnapSurfaceParameters surfaceParameters = new(PdfDeviceRgbColorSpaceConverter.Instance, document.MemoryPool, snapCache);

        // Pages sharing their PDF's mapping share the mapping they render with, so the cache keeps its converters.
        Dictionary<PdfDeviceColorMapping, PdfDeviceColorMapping> pageMappings = [];

        foreach (IPdfPage page in document.Pages)
        {
            if (pageNumbers.Count > 0 && !pageNumbers.Contains(page.PageNumber))
            {
                continue;
            }

            // Optional content groups are the PDF's layers; the default states render every layer in its
            // default visibility state.
            if (!pageMappings.TryGetValue(page.DeviceColorMapping, out PdfDeviceColorMapping? deviceColorMapping))
            {
                deviceColorMapping = PdfDeviceColorMapping.Resolve(page.DeviceColorMapping, workingMapping);
                pageMappings.Add(page.DeviceColorMapping, deviceColorMapping);
            }

            // CropBox is the visible page area in PDF units; scale it to get the output image size.
            float scale = GetScale(page.CropBox);
            int width = (int)(page.CropBox.Width * scale);
            int height = (int)(page.CropBox.Height * scale);

            if (width < 1 || height < 1)
            {
                throw new InvalidOperationException($"page {page.PageNumber} has an empty crop box: {page.CropBox.Width} x {page.CropBox.Height}.");
            }

            // The output pixels go back to the pool once the caller asks for the next page.
            using PdfMemoryBlock pixels = memoryPool.Rent(width * height * OutputChannelCount);

            yield return (page.PageNumber, RenderPage(surfaceParameters, page, scale, width, height, pixels.Segment, deviceColorMapping, document.OptionalContentProperties.GetDefaultStates(), applyOverprint));
        }
    }

    private static PdfImageSamples RenderPage(
        PdfSnapSurfaceParameters surfaceParameters,
        IPdfPage page,
        float scale,
        int width,
        int height,
        in Memory<byte> pixels,
        PdfDeviceColorMapping deviceColorMapping,
        PdfOptionalContentStates optionalContentStates,
        bool applyOverprint)
    {
        // Lets a long-running render be cancelled cooperatively; CancellationToken.None never cancels.
        IPdfExecutionObserver executionObserver = new PdfCancellationExecutionObserver(CancellationToken.None);

        PdfCommandExecutionParameters executionParameters = new()
        {
            DeviceColorMapping = deviceColorMapping,
            ApplyOverprint = applyOverprint
        };

        // Bundles the rendering options and the objects above into the state every drawing command
        // reads from while the page is replayed.
        PdfCommandExecutionContext executionContext = new(
            executionParameters,
            optionalContentStates,
            PdfAnnotationStates.Empty,
            executionObserver);

        return RenderWithSnap(page, scale, width, height, pixels, executionContext, executionObserver, surfaceParameters);
    }

    /// <summary>
    /// Returns the scale a page with <paramref name="cropBox"/> is rendered at: 1, or less when the page would have more
    /// than <see cref="MaximumPixelCount"/> pixels.
    /// </summary>
    private static float GetScale(PdfRectangle cropBox)
    {
        double pixelCount = (double)cropBox.Width * cropBox.Height;

        if (pixelCount <= MaximumPixelCount)
        {
            return 1f;
        }

        return (float)Math.Sqrt(MaximumPixelCount / pixelCount);
    }

    private static PdfImageSamples RenderWithSnap(
        IPdfPage page,
        float scale,
        int width,
        int height,
        in Memory<byte> pixels,
        PdfCommandExecutionContext executionContext,
        IPdfExecutionObserver executionObserver,
        PdfSnapSurfaceParameters surfaceParameters)
    {
        // The surface draws premultiplied RGBA straight onto the samples, the page group over white paper, which
        // covers whatever the pixels held before.
        PdfImageChannel[] channels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];
        PdfImageSamples samples = new(pixels, width, height, PdfImageSampleFormat.Integer, OutputBitsPerComponent, channels, isPremultiplied: true);
        using PdfSnapSurface surface = new(samples, surfaceParameters, executionContext, NullLogger<PdfSnapSurface>.Instance);
        PdfPaint paper = new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, PdfColors.RgbWhite);
        DrawPage(surface, page, scale, paper, executionObserver);

        return samples;
    }

    private static void DrawPage(IPdfCommandProcessor processor, IPdfPage page, float scale, PdfPaint paper, IPdfExecutionObserver executionObserver)
    {
        // Save the execution context's state before applying the page transform, so it can be restored afterwards.
        processor.Process(SaveStateCommand.Instance);

        // PDF content is authored with the origin at the bottom-left and Y increasing upward, while
        // the canvas has the origin at the top-left and Y increasing downward, so the page must be
        // translated and flipped vertically to land right-side-up in the output image.
        processor.ApplyPageTransformations(page.CropBox, scale: scale, clipToBounds: false);

        // Records the page content: paths, text, images, and shadings.
        PdfCommandRecorder pageContent = new();
        page.Render(pageContent, new PdfRenderingParameters(), executionObserver);

        // Draws the page content as the page group over the paper, which fills the page.
        processor.Process(page.CreatePageGroup(pageContent, paper));

        // Annotations (comments, stamps, links, etc.) are drawn over the page, outside the page group.
        foreach (PdfPageAnnotation annotation in page.GetAnnotations())
        {
            // Skip annotations excluded from on-screen and print rendering.
            if ((annotation.Content.Flags & (PdfAnnotationFlags.Hidden | PdfAnnotationFlags.NoView)) != 0)
            {
                continue;
            }

            annotation.Render(processor, PdfAnnotationVisualStateKind.Normal, new PdfRenderingParameters(), executionObserver);
        }

        // Undoes the scale/translate/flip applied above, leaving the execution context in its original state.
        processor.Process(RestoreStateCommand.Instance);
    }
}
