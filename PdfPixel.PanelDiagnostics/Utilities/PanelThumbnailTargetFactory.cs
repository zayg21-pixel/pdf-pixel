using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// Hands out thumbnail targets that keep no pixels, saving each thumbnail written as a PNG file when given a
/// directory.
/// </summary>
internal sealed class PanelThumbnailTargetFactory : IPdfPanelRasterTargetFactory
{
    private readonly string? _outputDirectory;
    private int _writtenCount;

    /// <summary>
    /// Initializes the factory, saving the thumbnails into <paramref name="outputDirectory"/> when it is given.
    /// </summary>
    public PanelThumbnailTargetFactory(string? outputDirectory) => _outputDirectory = outputDirectory;

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height) => new PanelThumbnailTarget(this, width, height);

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target)
    {
    }

    /// <summary>
    /// Returns the path the next written thumbnail is saved to, or <see langword="null"/> when none are saved.
    /// </summary>
    public string? NextOutputPath()
    {
        if (_outputDirectory == null)
        {
            return null;
        }

        _writtenCount++;

        return Path.Combine(_outputDirectory, $"thumbnail-{_writtenCount}.png");
    }
}
