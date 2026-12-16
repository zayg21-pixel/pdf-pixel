using PdfPixel.Color.ColorSpace;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Gold.Manifest;
using PdfPixel.Gold.Utilities;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using System.Diagnostics;

namespace PdfPixel.Gold.Commands;

/// <summary>
/// Renders the selected PDFs and compares every page against its golden snapshot. A differing page
/// is written next to its golden as "{page number}_result.png".
/// </summary>
internal static class CompareCommand
{
    /// <summary>
    /// Compares every entry and returns the process exit code: 0 when all of them match.
    /// </summary>
    public static int Run(GoldPaths paths, PdfFontSubstitutor fontSubstitutor, PdfDeviceColorMapping workingMapping, List<GoldEntry> entries, RunOptions options)
    {
        // Every differing page found by this run is collected flat into "Inspect", starting from a
        // clean slate, so a previous run's leftovers never get mixed in with this one's.
        if (options.Inspect)
        {
            if (Directory.Exists(paths.InspectDirectory))
            {
                Directory.Delete(paths.InspectDirectory, recursive: true);
            }

            Directory.CreateDirectory(paths.InspectDirectory);
        }

        Stopwatch runStopwatch = Stopwatch.StartNew();
        int differentCount = 0;
        int failedCount = 0;

        // One pool for the whole run, so the documents reuse what the ones before them rented.
        using PdfMemoryPool memoryPool = new();

        foreach (GoldEntry entry in entries)
        {
            try
            {
                if (!Compare(paths, memoryPool, fontSubstitutor, workingMapping, entry, options.Inspect))
                {
                    differentCount++;
                }
            }
            catch (Exception exception)
            {
                failedCount++;
                ConsoleUtilities.Write(ConsoleColor.Magenta, $"{entry.Name,-60} FAILED {exception.Message}");
            }
        }

        runStopwatch.Stop();

        int problemCount = differentCount + failedCount;
        string summary = $"{entries.Count - problemCount} of {entries.Count} PDF(s) match in the {options.Scope} run in {runStopwatch.Elapsed.TotalSeconds:F1} s; {differentCount} differ, {failedCount} failed.";
        ConsoleUtilities.Write(problemCount == 0 ? ConsoleColor.Green : ConsoleColor.Red, summary);

        return problemCount == 0 ? 0 : 1;
    }

    private static bool Compare(GoldPaths paths, PdfMemoryPool memoryPool, PdfFontSubstitutor fontSubstitutor, PdfDeviceColorMapping workingMapping, GoldEntry entry, bool inspect)
    {
        string pdfPath = paths.GetSourcePath(entry.Name);
        string snapshotDirectory = paths.GetSnapshotDirectory(entry.Name);
        Directory.CreateDirectory(snapshotDirectory);

        bool matched = true;

        foreach ((int PageNumber, PdfImageSamples Samples) renderedPage in PdfUtilities.RenderPages(memoryPool, fontSubstitutor, workingMapping, pdfPath, entry))
        {
            PdfImageSamples page = renderedPage.Samples;
            int pageNumber = renderedPage.PageNumber;
            string sourcePath = Path.Combine(snapshotDirectory, $"{pageNumber}_source.png");
            string resultPath = Path.Combine(snapshotDirectory, $"{pageNumber}_result.png");

            if (!File.Exists(sourcePath))
            {
                ImageUtilities.SavePng(page, resultPath);
                ConsoleUtilities.Write(ConsoleColor.Yellow, $"{entry.Name,-60} page {pageNumber} NO GOLDEN SNAPSHOT");
                matched = false;

                continue;
            }

            PdfImageSamples golden = ImageUtilities.LoadPng(sourcePath);

            if (golden.Width != page.Width || golden.Height != page.Height)
            {
                ImageUtilities.SavePng(page, resultPath);
                ConsoleUtilities.Write(ConsoleColor.Red, $"{entry.Name,-60} page {pageNumber} SIZE {page.Width}x{page.Height}, golden {golden.Width}x{golden.Height}");
                matched = false;

                if (inspect)
                {
                    CopyToInspect(paths.InspectDirectory, pdfPath, entry.Name, pageNumber, sourcePath, resultPath);
                }

                continue;
            }

            int differentPixels = ImageUtilities.CountDifferentPixels(golden, page);

            if (differentPixels == 0)
            {
                File.Delete(resultPath);
                ConsoleUtilities.Write(ConsoleColor.Green, $"{entry.Name,-60} page {pageNumber} OK");

                continue;
            }

            ImageUtilities.SavePng(page, resultPath);

            double differentPercentage = differentPixels * 100.0 / ((long)page.Width * page.Height);
            ConsoleUtilities.Write(ConsoleColor.Red, $"{entry.Name,-60} page {pageNumber} DIFF {differentPixels} pixel(s), {differentPercentage:F2}%");
            matched = false;

            if (inspect)
            {
                CopyToInspect(paths.InspectDirectory, pdfPath, entry.Name, pageNumber, sourcePath, resultPath);

                PdfImageSamples diff = ImageUtilities.CreateDiffImage(golden, page);
                ImageUtilities.SavePng(diff, Path.Combine(paths.InspectDirectory, $"{Path.GetFileNameWithoutExtension(entry.Name)}_{pageNumber}_diff.png"));
            }
        }

        return matched;
    }

    // Gathers what is needed to eyeball one differing page - the source PDF and its golden and result
    // images - flat into the inspect folder, named by PDF and page so files from different PDFs never
    // collide.
    private static void CopyToInspect(string inspectDirectory, string pdfPath, string pdfName, int pageNumber, string sourcePath, string resultPath)
    {
        string stem = Path.GetFileNameWithoutExtension(pdfName);

        File.Copy(pdfPath, Path.Combine(inspectDirectory, pdfName), overwrite: true);
        File.Copy(sourcePath, Path.Combine(inspectDirectory, $"{stem}_{pageNumber}_source.png"), overwrite: true);
        File.Copy(resultPath, Path.Combine(inspectDirectory, $"{stem}_{pageNumber}_result.png"), overwrite: true);
    }
}
