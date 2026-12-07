namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// A shape whose coverage can be produced into a sink, one row at a time, top to bottom.
/// </summary>
internal interface ISnapCoverageSource
{
    /// <summary>
    /// Hands the coverage of the shape to <paramref name="sink"/>.
    /// </summary>
    void Rasterize<TSink>(ref TSink sink)
        where TSink : ISnapCoverageSink;
}
