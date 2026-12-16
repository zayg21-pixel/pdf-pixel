using PdfPixel.Color.ColorSpace;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Gold.Manifest;
using PdfPixel.Gold.Utilities;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using System.Diagnostics;

namespace PdfPixel.Gold.Commands;

/// <summary>
/// Renders the selected PDFs and rewrites their golden snapshots.
/// </summary>
internal static class GenerateCommand
{
    /// <summary>
    /// Rewrites the goldens of every entry and returns the process exit code: 0 when none failed.
    /// </summary>
    public static int Run(GoldPaths paths, PdfFontSubstitutor fontSubstitutor, PdfDeviceColorMapping workingMapping, List<GoldEntry> entries, RunOptions options)
    {
        Stopwatch runStopwatch = Stopwatch.StartNew();
        int failedCount = 0;

        // One pool for the whole run, so the documents reuse what the ones before them rented.
        using PdfMemoryPool memoryPool = new();

        foreach (GoldEntry entry in entries)
        {
            try
            {
                Generate(paths, memoryPool, fontSubstitutor, workingMapping, entry);
            }
            catch (Exception exception)
            {
                failedCount++;
                ConsoleUtilities.Write(ConsoleColor.Magenta, $"{entry.Name,-60} FAILED {exception.Message}");
            }
        }

        runStopwatch.Stop();

        string summary = $"Generated {options.Scope} snapshots for {entries.Count - failedCount} of {entries.Count} PDF(s) in {runStopwatch.Elapsed.TotalSeconds:F1} s; {failedCount} failed.";
        ConsoleUtilities.Write(failedCount == 0 ? ConsoleColor.Green : ConsoleColor.Red, summary);

        return failedCount == 0 ? 0 : 1;
    }

    private static void Generate(GoldPaths paths, PdfMemoryPool memoryPool, PdfFontSubstitutor fontSubstitutor, PdfDeviceColorMapping workingMapping, GoldEntry entry)
    {
        string snapshotDirectory = paths.GetSnapshotDirectory(entry.Name);
        Directory.CreateDirectory(snapshotDirectory);

        int pageCount = 0;

        foreach ((int PageNumber, PdfImageSamples Samples) renderedPage in PdfUtilities.RenderPages(memoryPool, fontSubstitutor, workingMapping, paths.GetSourcePath(entry.Name), entry))
        {
            ImageUtilities.SavePng(renderedPage.Samples, Path.Combine(snapshotDirectory, $"{renderedPage.PageNumber}_source.png"));

            // The previous run's comparison output describes the snapshot that was just replaced.
            File.Delete(Path.Combine(snapshotDirectory, $"{renderedPage.PageNumber}_result.png"));
            pageCount++;
        }

        ConsoleUtilities.Write(ConsoleColor.Green, $"{entry.Name,-60} {pageCount} page(s)");
    }
}
