using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using System.CommandLine;
using System.Diagnostics;
using System.Linq;
using PdfPixel.Commands.Execution;
using PdfPixel.OptionalContent;
using PdfPixel.Text;
using PdfPixel.Encryption;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Snap;

namespace PdfPixel.Diagnostics;

internal sealed class Program
{
    // Each output sample is one byte, as the PNG snapshot reads them.
    private const int OutputBitsPerComponent = 8;

    // The white paper the page is drawn on.
    private static readonly PdfPaint PaperPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, PdfColors.RgbWhite);

    private static int Main(string[] args)
    {
        Argument<FileInfo> pdfArgument = new("pdf")
        {
            Description = "Path to the PDF to process."
        };

        Option<float> scaleOption = new("--scale", "-s")
        {
            Description = "Multiplies the page size before rendering; above 1 gives a sharper image.",
            DefaultValueFactory = _ => 1f
        };

        Option<int> iterationsOption = new("--iterations", "-n")
        {
            Description = "Times each page is processed, to get a stable average.",
            DefaultValueFactory = _ => 10
        };

        Option<int> minPageOption = new("--min-page", "-f")
        {
            Description = "First page to process, 1-based.",
            DefaultValueFactory = _ => 1
        };

        Option<int?> maxPageOption = new("--max-page", "-l")
        {
            Description = "Last page to process, 1-based. Defaults to the final page."
        };

        Option<bool> rasterizeOption = new("--rasterize")
        {
            Description = "Replay the recorded page with Snap, which decodes and rasterizes it. Use --rasterize:false to measure recording alone.",
            DefaultValueFactory = _ => true
        };

        Option<bool> savePngOption = new("--save-png")
        {
            Description = "Write a PNG snapshot of each page. Requires rasterization.",
            DefaultValueFactory = _ => true
        };

        Option<bool> dumpCommandsOption = new("--dump-commands")
        {
            Description = "Print every recorded drawing command."
        };

        Option<string?> passwordOption = new("--password")
        {
            Description = "Password used to decrypt the PDF, when it is encrypted."
        };

        Option<ProfileMode> profileOption = new("--profile")
        {
            Description = "Profiles the run: 'cpu' reports the methods the time went to, 'memory' the types allocated.",
            DefaultValueFactory = _ => ProfileMode.None
        };

        Option<bool> textOnlyOption = new("--text-only")
        {
            Description = "Extracts text from every page in range without rendering, timing the whole range as one run."
        };

        Option<int?> viewportOption = new("--viewport")
        {
            Description = "Renders only a centered square of this many pixels of the scaled page, the way a viewer draws its visible area."
        };

        Option<bool> listColorantsOption = new("--list-colorants")
        {
            Description = "Prints the colorants of each page in range, without rendering."
        };

        Option<string[]> colorantOption = new("--colorant")
        {
            Description = "Name of a colorant to show, as --list-colorants prints it; repeat it for more. The others are left out. Shows all by default."
        };

        RootCommand rootCommand = new("Records and replays a PDF page, reporting decode and rasterization timings.")
        {
            pdfArgument,
            scaleOption,
            iterationsOption,
            minPageOption,
            maxPageOption,
            rasterizeOption,
            savePngOption,
            dumpCommandsOption,
            passwordOption,
            profileOption,
            textOnlyOption,
            viewportOption,
            listColorantsOption,
            colorantOption
        };

        rootCommand.SetAction(parseResult =>
        {
            Run(
                parseResult.GetValue(pdfArgument),
                parseResult.GetValue(scaleOption),
                parseResult.GetValue(iterationsOption),
                parseResult.GetValue(minPageOption),
                parseResult.GetValue(maxPageOption),
                parseResult.GetValue(rasterizeOption),
                parseResult.GetValue(savePngOption),
                parseResult.GetValue(dumpCommandsOption),
                parseResult.GetValue(passwordOption),
                parseResult.GetValue(profileOption),
                parseResult.GetValue(textOnlyOption),
                parseResult.GetValue(viewportOption),
                parseResult.GetValue(listColorantsOption),
                parseResult.GetValue(colorantOption) ?? []);

            return 0;
        });

        return rootCommand.Parse(args).Invoke();
    }

    private static void Run(
        FileInfo? pdfFile,
        float scale,
        int iterationCount,
        int minPage,
        int? maxPage,
        bool rasterize,
        bool savePng,
        bool dumpCommands,
        string? password,
        ProfileMode profile,
        bool textOnly,
        int? viewport,
        bool listColorants,
        string[] colorantNames)
    {
        if (pdfFile == null)
        {
            return;
        }

        string pdfPath = pdfFile.FullName;

        // PdfDocumentReader needs a logger factory for diagnostics during parsing and rendering.
        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        ILogger logger = loggerFactory.CreateLogger<Program>();

        // ...and a font substitutor, used to substitute system fonts for fonts not embedded in the PDF.
        using PdfFontSubstitutor fontSubstitutor = PdfFontSubstitutorFactory.Create(loggerFactory);

        // ...and a memory pool, which the documents it reads rent their working memory from.
        using PdfMemoryPool memoryPool = new();

        // PdfDocumentReader is the entry point for parsing PDF files.
        PdfDocumentReader reader = new(loggerFactory, fontSubstitutor, memoryPool);

        // Each PDF gets its own output subfolder, named after the source file, under pdfs/.
        string outputDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pdfs", Path.GetFileNameWithoutExtension(pdfPath));
        Directory.CreateDirectory(outputDirectory);

        int pageCount = GetPageCount(reader, pdfPath, password);
        int firstPage = Math.Max(1, minPage);
        int lastPage = Math.Min(maxPage ?? pageCount, pageCount);

        if (firstPage > lastPage)
        {
            logger.LogError("Page range {FirstPage}-{LastPage} is empty; the document has {PageCount} page(s).", firstPage, lastPage, pageCount);
            return;
        }

        if (listColorants)
        {
            ListColorants(reader, pdfPath, firstPage, lastPage, password);
            return;
        }

        // Per-page timings of every iteration, indexed [page - firstPage][iteration], for the per-page summary.
        double[][] recordMilliseconds = new double[lastPage - firstPage + 1][];
        double[][] renderMilliseconds = new double[lastPage - firstPage + 1][];

        for (int pageIndex = 0; pageIndex < recordMilliseconds.Length; pageIndex++)
        {
            recordMilliseconds[pageIndex] = new double[iterationCount];
            renderMilliseconds[pageIndex] = new double[iterationCount];
        }

        void ProcessPages()
        {
            for (int iteration = 0; iteration < iterationCount; iteration++)
            {
                MeasureIteration(
                    reader,
                    loggerFactory,
                    logger,
                    pdfPath,
                    outputDirectory,
                    firstPage,
                    lastPage,
                    iteration,
                    iterationCount,
                    scale,
                    rasterize,
                    savePng,
                    dumpCommands,
                    password,
                    profile,
                    textOnly,
                    viewport,
                    colorantNames,
                    recordMilliseconds,
                    renderMilliseconds);

                if (profile == ProfileMode.Memory)
                {
                    Profiler.PrintPoolStatistics($"Iteration {iteration,-3}", memoryPool.GetStatistics());
                }
            }

            for (int pageNumber = firstPage; pageNumber <= lastPage; pageNumber++)
            {
                double[] pageRecordMilliseconds = recordMilliseconds[pageNumber - firstPage];
                double[] pageRenderMilliseconds = renderMilliseconds[pageNumber - firstPage];
                double[] pageTotalMilliseconds = pageRecordMilliseconds.Zip(pageRenderMilliseconds, (record, render) => record + render).ToArray();

                logger.LogInformation(
                    "Page {PageNumber} x{IterationCount} at scale {Scale}: total avg {TotalAverage:F1} ms (min {TotalMin:F1} ms) = record avg {RecordAverage:F1} ms (min {RecordMin:F1} ms) + render avg {RenderAverage:F1} ms (min {RenderMin:F1} ms)",
                    pageNumber,
                    iterationCount,
                    scale,
                    pageTotalMilliseconds.Average(),
                    pageTotalMilliseconds.Min(),
                    pageRecordMilliseconds.Average(),
                    pageRecordMilliseconds.Min(),
                    pageRenderMilliseconds.Average(),
                    pageRenderMilliseconds.Min());
            }
        }

        if (profile == ProfileMode.None || profile == ProfileMode.Heap)
        {
            ProcessPages();

            return;
        }

        Profiler.Collect(profile, outputDirectory, memoryPool, ProcessPages);
    }

    private static int GetPageCount(PdfDocumentReader reader, string pdfPath, string? password)
    {
        using MemoryStream documentStream = new(File.ReadAllBytes(pdfPath));
        using IPdfDocument document = reader.Read(documentStream, request => (request.Reason == PdfCredentialRequestReason.CredentialRequired && password != null) ? new PdfPasswordCredential(password) : null);
        return document.Pages.Count;
    }

    // Prints the names --colorant takes: Cyan, Magenta, Yellow and Black, then the page's spot colorants.
    private static void ListColorants(PdfDocumentReader reader, string pdfPath, int firstPage, int lastPage, string? password)
    {
        using MemoryStream documentStream = new(File.ReadAllBytes(pdfPath));
        using IPdfDocument document = reader.Read(documentStream, request => (request.Reason == PdfCredentialRequestReason.CredentialRequired && password != null) ? new PdfPasswordCredential(password) : null);

        for (int pageNumber = firstPage; pageNumber <= lastPage; pageNumber++)
        {
            Console.WriteLine($"Page {pageNumber}:");

            foreach (PdfImageChannel channel in PdfImageChannel.FromPage(document.Pages[pageNumber - 1]))
            {
                Console.WriteLine($"\t{channel}");
            }
        }
    }

    private static void MeasureIteration(
        PdfDocumentReader reader,
        ILoggerFactory loggerFactory,
        ILogger logger,
        string pdfPath,
        string outputDirectory,
        int firstPage,
        int lastPage,
        int iteration,
        int iterationCount,
        float scale,
        bool rasterize,
        bool savePng,
        bool dumpCommands,
        string? password,
        ProfileMode profile,
        bool textOnly,
        int? viewport,
        string[] colorantNames,
        double[][] recordMilliseconds,
        double[][] renderMilliseconds)
    {
        // Re-open and re-parse the document every iteration so no per-document decode cache
        // (e.g. IPdfDocument.ImageCache) can mask real decode cost on later iterations.
        // Pages within one iteration share the document, the same way a viewer reads it.
        // The file is read into memory before the clock starts, so disk access stays out of the timings.
        using MemoryStream documentStream = new(File.ReadAllBytes(pdfPath));
        Stopwatch iterationStopwatch = Stopwatch.StartNew();
        using IPdfDocument document = reader.Read(documentStream,request => (request.Reason == PdfCredentialRequestReason.CredentialRequired && password != null) ? new PdfPasswordCredential(password) : null);

        // Glyph stencils and color converters reused across every replay of this document, dropped with it.
        PdfSnapCache snapCache = new();

        // Snap surfaces drawing RGB into the document's memory pool.
        PdfSnapSurfaceParameters surfaceParameters = new(PdfDeviceRgbColorSpaceConverter.Instance, document.MemoryPool, snapCache);

        // Optional content groups are the PDF's layers; the default states render every layer in its default visibility state.
        PdfOptionalContentStates optionalContentStates = document.OptionalContentProperties.GetDefaultStates();

        // Lets a long-running render be cancelled cooperatively; CancellationToken.None never cancels.
        IPdfExecutionObserver executionObserver = new PdfCancellationExecutionObserver(CancellationToken.None);

        // Text-only suppresses everything that draws and keeps text extraction alone.
        PdfRenderingParameters renderingParameters = new();

        if (textOnly)
        {
            renderingParameters.ProcessPaths = false;
            renderingParameters.ProcessImages = false;
            renderingParameters.ProcessShadings = false;
            renderingParameters.RenderContent = false;
        }

        double iterationRecordMilliseconds = 0;
        double iterationRenderMilliseconds = 0;
        long iterationCharacterCount = 0;

        // Every page's extracted text stays alive until the whole range is read, the way a search keeps it.
        List<PdfPageText> pageTexts = [];
        PdfTextExtractor textExtractor = new();
        PdfTextExtractionProperties textExtractionProperties = new();

        for (int pageNumber = firstPage; pageNumber <= lastPage; pageNumber++)
        {
            IPdfPage page = document.Pages[pageNumber - 1];

            Stopwatch recordStopwatch = Stopwatch.StartNew();
            Stopwatch replayStopwatch = new();
            Stopwatch resolveStopwatch = new();

            // Pass 1: record the page's drawing commands without executing them. No canvas exists
            // yet at this point; PdfCommandRecorder just collects the commands for later replay.
            // Content and annotations are recorded into separate recorders so they can be dumped
            // and replayed independently.
            PdfCommandRecorder contentRecorder = new();
            page.Render(contentRecorder, renderingParameters, executionObserver);

            PdfCommandRecorder annotationRecorder = new();

            // Annotations (comments, stamps, links, etc.) are recorded separately from page content.
            // Text-only reads page content alone, so annotation text never mixes into the page's characters.
            if (!textOnly)
            {
                foreach (PdfPageAnnotation annotation in page.GetAnnotations())
                {
                    // Skip annotations excluded from on-screen and print rendering.
                    if ((annotation.Content.Flags & (PdfAnnotationFlags.Hidden | PdfAnnotationFlags.NoView)) != 0)
                    {
                        continue;
                    }

                    annotation.Render(annotationRecorder, PdfAnnotationVisualStateKind.Normal, renderingParameters, executionObserver);
                }
            }

            if (dumpCommands && iteration == 0)
            {
                Console.WriteLine($"Page {page.PageNumber} content commands:");
                DumpCommands(contentRecorder.Commands);

                Console.WriteLine($"Page {page.PageNumber} annotation commands:");
                DumpCommands(annotationRecorder.Commands);
            }

            recordStopwatch.Stop();

            PdfPageText? text = null;

            // Pass 2: replay the recorded commands with Snap. Images are decoded and the page is
            // rasterized during this replay; resolving the surface into RGBA is timed apart from it.
            if (rasterize || textOnly)
            {
                // CropBox is the visible page area in PDF units; scale it to get the output image size.
                int pageWidth = (int)(page.CropBox.Width * scale);
                int pageHeight = (int)(page.CropBox.Height * scale);

                // The visible area: the whole page, or a centered viewport square of it.
                PdfIntegerRectangle bounds = new(0, 0, pageWidth, pageHeight);
                PdfRectangle? visibleRegion = null;

                if (viewport != null)
                {
                    int viewportWidth = Math.Min(viewport.Value, pageWidth);
                    int viewportHeight = Math.Min(viewport.Value, pageHeight);
                    int viewportLeft = (pageWidth - viewportWidth) / 2;
                    int viewportTop = (pageHeight - viewportHeight) / 2;
                    bounds = new PdfIntegerRectangle(viewportLeft, viewportTop, viewportLeft + viewportWidth, viewportTop + viewportHeight);
                    // The surface is translated by the viewport's top-left corner, so in its device space the viewport starts at the origin.
                    visibleRegion = new PdfRectangle(0, 0, viewportWidth, viewportHeight);
                }

                // Text-only replays onto a single pixel, so nothing is drawn while the content tree is built.
                if (textOnly)
                {
                    bounds = new PdfIntegerRectangle(0, 0, 1, 1);
                }

                PdfCommandExecutionParameters executionParameters = new() { OutputIntent = page.GetOutputIntentColorSpace() };

                // Colorants can only be left out while they are separate, before they are mixed into RGB.
                if (colorantNames.Length > 0)
                {
                    executionParameters.ColorantSeparation = PdfColorantSeparation.Always;
                    executionParameters.VisibleColorants = Array.ConvertAll(colorantNames, PdfString.FromString);
                }

                // Bundles the rendering options and the objects above into the state every drawing
                // command reads from while the recordings are replayed.
                PdfCommandExecutionContext executionContext = new(
                    executionParameters,
                    optionalContentStates,
                    PdfAnnotationStates.Empty,
                    executionObserver,
                    visibleRegion);

                replayStopwatch.Start();

                using PdfSnapSurface surface = new(bounds.Width, bounds.Height, surfaceParameters, executionContext, loggerFactory.CreateLogger<PdfSnapSurface>());
                surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(-bounds.Left, -bounds.Top)));

                // Scales the whole page up or down to the requested output resolution, then translates and flips it:
                // PDF content is authored with the origin at the bottom-left and Y increasing upward, while the canvas
                // has the origin at the top-left and Y increasing downward.
                surface.ApplyPageTransformations(page.CropBox, scale: scale, clipToBounds: false);

                // The page content is composited as the page group onto the paper, the annotations over it.
                surface.Process(page.CreatePageGroup(contentRecorder, PaperPaint));
                surface.Process(new DrawGroupCommand(annotationRecorder));

                replayStopwatch.Stop();

                // Replay built the page's content tree; extract its text in reading order.
                text = textExtractor.ExtractText(executionContext.ContentTree.Root, PdfMatrix.Identity, textExtractionProperties);

                if (!textOnly)
                {
                    PdfImageChannel[] channels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];
                    PdfImageSamples samples = new(bounds.Width, bounds.Height, PdfImageSampleFormat.Integer, OutputBitsPerComponent, channels, isPremultiplied: true);

                    resolveStopwatch.Start();
                    surface.ToImageSamples(samples);
                    resolveStopwatch.Stop();

                    if (savePng && iteration == 0)
                    {
                        SavePageSnapshot(logger, samples, outputDirectory, page.PageNumber);
                    }
                }
            }

            int characterCount = 0;

            if (text != null)
            {
                characterCount = text.CharacterCount;
                pageTexts.Add(text);
            }

            double renderElapsedMilliseconds = replayStopwatch.Elapsed.TotalMilliseconds + resolveStopwatch.Elapsed.TotalMilliseconds;

            recordMilliseconds[pageNumber - firstPage][iteration] = recordStopwatch.Elapsed.TotalMilliseconds;
            renderMilliseconds[pageNumber - firstPage][iteration] = renderElapsedMilliseconds;
            iterationRecordMilliseconds += recordStopwatch.Elapsed.TotalMilliseconds;
            iterationRenderMilliseconds += renderElapsedMilliseconds;
            iterationCharacterCount += characterCount;

            Console.WriteLine(
                $"Iteration {iteration,-3} page {pageNumber,-5}"
                    + $" total {recordStopwatch.Elapsed.TotalMilliseconds + renderElapsedMilliseconds,9:F1} ms"
                    + $" record {recordStopwatch.Elapsed.TotalMilliseconds,9:F1} ms"
                    + $" replay {replayStopwatch.Elapsed.TotalMilliseconds,9:F1} ms"
                    + $" resolve {resolveStopwatch.Elapsed.TotalMilliseconds,9:F1} ms"
                    + $" characters {characterCount,7}");
        }

        // Wall time from opening the document to the last page's characters being stored.
        iterationStopwatch.Stop();

        if (profile == ProfileMode.Heap && iteration == iterationCount - 1)
        {
            Profiler.CollectHeapDump(outputDirectory);
        }

        // Measured with the document still open and every page's characters still held.
        long liveBytes = GC.GetTotalMemory(forceFullCollection: true);
        using Process currentProcess = Process.GetCurrentProcess();

        Console.WriteLine(
            $"Iteration {iteration,-3} pages {lastPage - firstPage + 1,-5}"
                + $" wall {iterationStopwatch.Elapsed.TotalMilliseconds,9:F1} ms"
                + $" record {iterationRecordMilliseconds,9:F1} ms"
                + $" render {iterationRenderMilliseconds,9:F1} ms"
                + $" characters {iterationCharacterCount,7}"
                + $" live {liveBytes / 1048576.0,8:F1} MB"
                + $" private {currentProcess.PrivateMemorySize64 / 1048576.0,8:F1} MB"
                + $" peak private {currentProcess.PeakPagedMemorySize64 / 1048576.0,8:F1} MB");

        GC.KeepAlive(pageTexts);
        snapCache.Clear();
    }

    private static void SavePageSnapshot(ILogger logger, PdfImageSamples samples, string outputDirectory, int pageNumber)
    {
        string outputPath = Path.Combine(outputDirectory, $"{pageNumber}.png");

        using FileStream output = File.Create(outputPath);
        samples.WritePng(output, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageSamplesPngOptions.Default);

        logger.LogInformation("Exported page {PageNumber} to {OutputPath}", pageNumber, outputPath);
    }

    // Prints every command in order; the nested recording of a DrawGroupCommand, and of each
    // glyph of a DrawType3TextCommand, is dumped recursively, indented one tab further per level.
    private static void DumpCommands(IReadOnlyList<IPdfCommand> commands, int depth = 0)
    {
        string indent = new('\t', depth);

        foreach (IPdfCommand command in commands)
        {
            Console.WriteLine($"{indent}{command}");

            if (command is DrawGroupCommand groupCommand)
            {
                DumpCommands(groupCommand.Recording.Commands, depth + 1);
            }
            else if (command is DrawType3TextCommand type3TextCommand)
            {
                foreach (PdfType3Glyph glyph in type3TextCommand.Glyphs)
                {
                    Console.WriteLine($"{indent}\t{glyph.CharacterCode} {glyph.Group}");
                    DumpCommands(glyph.Recording.Commands, depth + 2);
                }
            }
        }
    }
}
