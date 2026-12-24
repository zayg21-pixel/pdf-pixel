using PdfPixel.Geometry;

namespace PdfPixel.PostScript.Graphics;

/// <summary>
/// Graphics state of a program: the parameters the gsave operator saves and the grestore operator brings back.
/// </summary>
internal sealed class PostScriptGraphicsState
{
    /// <summary>
    /// Initializes the state a program starts with.
    /// </summary>
    public PostScriptGraphicsState()
    {
    }

    private PostScriptGraphicsState(PostScriptGraphicsState source) => Matrix = source.Matrix;

    /// <summary>
    /// Gets the matrix from default user space to device space.
    /// There is no output device, so both are the same space.
    /// </summary>
    public static PdfMatrix DefaultMatrix => PdfMatrix.Identity;

    /// <summary>
    /// Gets or sets the current transformation matrix, from user space to device space.
    /// </summary>
    public PdfMatrix Matrix { get; set; } = DefaultMatrix;

    /// <summary>
    /// Creates a state with the same parameters, which changes of this one leave as it is.
    /// </summary>
    /// <returns>The new state.</returns>
    public PostScriptGraphicsState Copy() => new(this);
}
