namespace PdfPixel.Imaging;

/// <summary>
/// How an image is resampled where it is drawn larger or smaller than its samples.
/// </summary>
public enum PdfImageInterpolation
{
    /// <summary>
    /// Enlarged without interpolation, each sample a block, and shrunk by averaging. 1-bit images are enlarged with
    /// smoothed edges. The mode of a PDF image without /Interpolate.
    /// </summary>
    Default,

    /// <summary>
    /// Enlarged linearly and shrunk by averaging. 1-bit images and stencil masks are drawn as with
    /// <see cref="Default"/>. The mode of a PDF image with /Interpolate true.
    /// </summary>
    Smooth,

    /// <summary>
    /// The nearest sample, enlarged or shrunk. Shrinking skips samples. The image is always decoded at its full size.
    /// </summary>
    Nearest,

    /// <summary>
    /// The linear blend of the nearest samples, enlarged or shrunk. Shrinking below half the size skips samples. The
    /// image is always decoded at its full size.
    /// </summary>
    Linear
}
