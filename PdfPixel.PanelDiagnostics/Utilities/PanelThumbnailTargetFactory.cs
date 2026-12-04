using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// Hands out thumbnail targets that keep their pixels, keeping the returned ones for reuse by size as a host does,
/// saving each thumbnail written as a PNG file when given a directory.
/// </summary>
internal sealed class PanelThumbnailTargetFactory : IPdfPanelRasterTargetFactory
{
    private readonly string? _outputDirectory;
    private readonly PdfPanelResourcePool<PdfIntegerSize, PanelThumbnailTarget> _pool = new();
    private int _writtenCount;

    /// <summary>
    /// Initializes the factory, saving the thumbnails into <paramref name="outputDirectory"/> when it is given.
    /// </summary>
    public PanelThumbnailTargetFactory(string? outputDirectory) => _outputDirectory = outputDirectory;

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height)
    {
        PanelThumbnailTarget? target = _pool.Rent(new PdfIntegerSize(width, height));

        if (target == null)
        {
            target = new PanelThumbnailTarget(this, width, height);
        }

        return target;
    }

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target)
    {
        if (target is not PanelThumbnailTarget thumbnailTarget)
        {
            throw new ArgumentException("The target was not rented from this factory.", nameof(target));
        }

        _pool.Release(new PdfIntegerSize(thumbnailTarget.Width, thumbnailTarget.Height), thumbnailTarget);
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
