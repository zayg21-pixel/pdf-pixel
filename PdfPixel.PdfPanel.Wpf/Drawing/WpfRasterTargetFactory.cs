using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// Hands out <see cref="WpfPdfPanelRasterTarget"/>s, keeping the returned ones for reuse by size.
/// </summary>
internal sealed class WpfRasterTargetFactory : IPdfPanelRasterTargetFactory
{
    private readonly PdfPanelResourcePool<PdfIntegerSize, WpfPdfPanelRasterTarget> _pool = new();

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height)
    {
        WpfPdfPanelRasterTarget? target = _pool.Rent(new PdfIntegerSize(width, height));

        if (target == null)
        {
            target = new WpfPdfPanelRasterTarget(width, height);
        }

        return target;
    }

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target)
    {
        if (target is not WpfPdfPanelRasterTarget wpfTarget)
        {
            throw new ArgumentException("The target was not rented from this factory.", nameof(target));
        }

        _pool.Release(new PdfIntegerSize(wpfTarget.Width, wpfTarget.Height), wpfTarget);
    }
}
