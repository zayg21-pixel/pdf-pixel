namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// The host's cache of <see cref="IPdfPanelRasterTarget"/>s: it hands out a target to draw on and takes it back for
/// reuse once it is no longer shown. Called on the UI thread.
/// </summary>
public interface IPdfPanelRasterTargetFactory
{
    /// <summary>
    /// Returns a target of <paramref name="width"/> by <paramref name="height"/> pixels, kept for reuse or new, its
    /// pixels undefined until written.
    /// </summary>
    /// <param name="width">The width of the target in pixels.</param>
    /// <param name="height">The height of the target in pixels.</param>
    IPdfPanelRasterTarget Rent(int width, int height);

    /// <summary>
    /// Takes back <paramref name="target"/>, rented with <see cref="Rent"/>, which the panel no longer draws on and
    /// the host no longer shows.
    /// </summary>
    /// <param name="target">The target returned.</param>
    void Release(IPdfPanelRasterTarget target);
}
