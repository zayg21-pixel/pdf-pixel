using PdfPixel.Diagnostics;
using PdfPixel.PanelDiagnostics.Utilities;

namespace PdfPixel.PanelDiagnostics.Commands;

/// <summary>
/// Replays a script of user interactions against a bare panel context, logging script commands, tile changes, what
/// the panel shows and the memory of the process.
/// </summary>
internal static class ReplayCommand
{
    /// <summary>
    /// Opens <paramref name="pdfFile"/> in a panel and replays <paramref name="scriptFile"/> against it, profiled as
    /// <paramref name="profile"/> asks, the trace written next to the script. With <paramref name="placeholders"/>, the
    /// thumbnails of the visible pages are requested after every render, saved as PNG files into
    /// <paramref name="thumbnailDirectory"/> when it is given.
    /// </summary>
    public static void Run(FileInfo pdfFile, FileInfo scriptFile, ProfileMode profile, bool placeholders, DirectoryInfo? thumbnailDirectory)
    {
        using PanelContextScriptExecutor executor = new(placeholders, thumbnailDirectory);
        executor.Run(pdfFile.FullName, scriptFile.FullName, profile);
    }
}
