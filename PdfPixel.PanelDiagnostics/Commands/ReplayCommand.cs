using Microsoft.Extensions.Logging;
using PdfPixel.Diagnostics;
using PdfPixel.Memory;
using PdfPixel.PanelDiagnostics.Utilities;
using PdfPixel.PdfPanel;
using PdfPixel.Fonts.Substitution;
using System.Diagnostics;

namespace PdfPixel.PanelDiagnostics.Commands;

/// <summary>
/// Replays a script of user interactions against a <see cref="PdfPanelContext"/>, logging script commands,
/// tile changes and the time the panel thread is blocked.
/// </summary>
internal static class ReplayCommand
{
    private const int DefaultPanelWidth = 1280;
    private const int DefaultPanelHeight = 960;
    private const long MemoryPoolCapacity = 32 * 1024 * 1024;

    /// <summary>
    /// Opens <paramref name="pdfFile"/> in a panel and replays <paramref name="scriptFile"/> against it, profiled as
    /// <paramref name="profile"/> asks, the trace written next to the script. Every document the script opens is read
    /// through one reader and memory pool, trimmed to 32 megabytes before each, as the WPF demo's tab reads them. With <paramref name="placeholders"/>, the
    /// thumbnails of the visible pages are requested after every render, as a host drawing them as placeholders does.
    /// Every produced thumbnail is saved as a PNG file into <paramref name="thumbnailDirectory"/> when it is given.
    /// </summary>
    public static void Run(FileInfo pdfFile, FileInfo scriptFile, ProfileMode profile, bool placeholders, DirectoryInfo? thumbnailDirectory)
    {
        List<PanelScriptLine> script = PanelScriptLine.ParseFile(scriptFile.FullName);

        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        using PdfMemoryPool memoryPool = new();
        PdfDocumentReader reader = new(loggerFactory, PdfFontSubstitutorFactory.Create(loggerFactory), memoryPool);

        Stopwatch clock = Stopwatch.StartNew();
        using PanelSynchronizationContext synchronizationContext = new(clock);
        SynchronizationContext.SetSynchronizationContext(synchronizationContext);

        PanelOpenDocument? openDocument = null;
        float panelWidth = DefaultPanelWidth;
        float panelHeight = DefaultPanelHeight;

        void Open(string path, string text)
        {
            TimeSpan start = clock.Elapsed;
            Console.WriteLine($"{start.TotalMilliseconds,10:F1} ms  > {text}");
            openDocument = new PanelOpenDocument(path, reader, loggerFactory, clock, synchronizationContext, placeholders, thumbnailDirectory);
            openDocument.Context.PanelWidth = panelWidth;
            openDocument.Context.PanelHeight = panelHeight;
            openDocument.Render();
            TimeSpan end = clock.Elapsed;
            Console.WriteLine($"{end.TotalMilliseconds,10:F1} ms  < {text} took {(end - start).TotalMilliseconds:F1} ms");
        }

        void Close(string text)
        {
            Console.WriteLine($"{clock.Elapsed.TotalMilliseconds,10:F1} ms  > {text}");

            if (openDocument == null)
            {
                Console.WriteLine("no document is open");
                return;
            }

            openDocument.Dispose();
            openDocument = null;

            // Notifications posted before the close are still delivered, as the host's thread would deliver them.
            synchronizationContext.Run(TimeSpan.FromSeconds(1));
            ReportMemoryPool(memoryPool);
        }

        void Replay()
        {
            Open(pdfFile.FullName, $"open {pdfFile.Name}");

            long[] peakSizes = new long[memoryPool.CategorySizes.Length];

            foreach (PanelScriptLine line in script)
            {
                // TODO: temporary peak per category for the document unload leak investigation, remove when done.
                for (int category = 0; category < peakSizes.Length; category++)
                {
                    peakSizes[category] = Math.Max(peakSizes[category], memoryPool.CategorySizes[category]);
                }

                if (line.Name == "close" || line.Name == "open")
                {
                    for (int category = 0; category < peakSizes.Length; category++)
                    {
                        if (peakSizes[category] != 0)
                        {
                            Console.WriteLine($"memory: category {category} peaked at {peakSizes[category] / 1048576.0:F1} MB");
                        }
                    }

                    Array.Clear(peakSizes);
                }

                switch (line.Name)
                {
                    case "sleep":
                        Console.WriteLine($"{clock.Elapsed.TotalMilliseconds,10:F1} ms  > {line.Text}");
                        synchronizationContext.Run(TimeSpan.FromSeconds(line.Arguments[0]));
                        break;
                    case "open":
                        if (openDocument != null)
                        {
                            Close("close");
                        }

                        memoryPool.Trim(MemoryPoolCapacity);

                        if (line.Path != null)
                        {
                            Open(line.Path, line.Text);
                        }

                        break;
                    case "close":
                        Close(line.Text);
                        break;
                    case "size":
                        panelWidth = line.Arguments[0];
                        panelHeight = line.Arguments[1];
                        ExecuteLine(openDocument, clock, line);
                        break;
                    default:
                        ExecuteLine(openDocument, clock, line);
                        break;
                }
            }
        }

        string outputDirectory = scriptFile.DirectoryName ?? Environment.CurrentDirectory;

        if (profile == ProfileMode.None || profile == ProfileMode.Heap)
        {
            Replay();
        }
        else
        {
            Profiler.Collect(profile, outputDirectory, memoryPool, Replay);
        }

        if (profile == ProfileMode.Heap)
        {
            Profiler.CollectHeapDump(outputDirectory);
        }

        openDocument?.Dispose();
    }

    /// <summary>
    /// Logs the live managed memory after a full collection, the bytes <paramref name="memoryPool"/> holds and every
    /// category that still has blocks rented.
    /// </summary>
    private static void ReportMemoryPool(PdfMemoryPool memoryPool)
    {
        long liveBytes = GC.GetTotalMemory(forceFullCollection: true);

        // TODO: temporary read of the pool's arrays for the document unload leak investigation, remove when done.
        System.Reflection.FieldInfo? arraysField = typeof(PdfMemoryPool).GetField("_arrays", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        System.Collections.IList? arrays = (System.Collections.IList?)arraysField?.GetValue(memoryPool);
        long poolBytes = 0;
        int arrayCount = 0;

        if (arrays != null)
        {
            foreach (object array in arrays)
            {
                byte[]? bytes = (byte[]?)array.GetType().GetProperty("Bytes")?.GetValue(array);

                if (bytes != null)
                {
                    poolBytes += bytes.Length;
                    Console.WriteLine($"memory: array {bytes.Length / 1048576} MB");
                }

                arrayCount++;
            }
        }

        Console.WriteLine($"memory: live {liveBytes / 1048576.0:F1} MB, pool holds {poolBytes / 1048576.0:F1} MB in {arrayCount} arrays");
        ReadOnlySpan<long> categorySizes = memoryPool.CategorySizes;

        for (int category = 0; category < categorySizes.Length; category++)
        {
            if (categorySizes[category] != 0)
            {
                Console.WriteLine($"memory: category {category} still rents {categorySizes[category]} bytes");
            }
        }
    }

    /// <summary>
    /// Applies <paramref name="line"/> to the panel of <paramref name="openDocument"/>, then synchronizes and renders it,
    /// logging the time it took.
    /// </summary>
    private static void ExecuteLine(PanelOpenDocument? openDocument, Stopwatch clock, PanelScriptLine line)
    {
        TimeSpan start = clock.Elapsed;
        Console.WriteLine($"{start.TotalMilliseconds,10:F1} ms  > {line.Text}");

        if (openDocument == null)
        {
            Console.WriteLine("no document is open");
            return;
        }

        Apply(openDocument.Context, line);
        openDocument.Render();

        TimeSpan end = clock.Elapsed;
        Console.WriteLine($"{end.TotalMilliseconds,10:F1} ms  < {line.Text} took {(end - start).TotalMilliseconds:F1} ms");
    }

    private static void Apply(PdfPanelContext context, PanelScriptLine line)
    {
        float[] arguments = line.Arguments;

        switch (line.Name)
        {
            case "size":
                context.PanelWidth = arguments[0];
                context.PanelHeight = arguments[1];
                break;
            case "zoom":
                context.Zoom(arguments[0], context.PanelWidth / 2, context.PanelHeight / 2);
                break;
            case "scroll":
                context.HorizontalOffset = arguments[0];
                context.VerticalOffset = arguments[1];
                break;
            case "scroll_relative":
                context.HorizontalOffset += arguments[0];
                context.VerticalOffset += arguments[1];
                break;
            case "page":
                context.ScrollToPage((int)arguments[0]);
                break;
            case "search":
                context.Text.ExtractText = true;
                context.Search.Query = line.Query;
                break;
        }
    }
}
