using PdfPixel.Geometry;

namespace PdfPixel.Shading;

/// <summary>
/// The geometry of a function-based (Type 1) shading (ISO 32000-2 8.7.4.5.2): the rectangle of function inputs it is
/// defined over and the matrix that maps it into shading space.
/// </summary>
public sealed class PdfFunctionDomain : PdfShadingContent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfFunctionDomain"/> class.
    /// </summary>
    /// <param name="domain">The rectangle of function inputs (Domain).</param>
    /// <param name="matrix">The matrix that maps the domain into shading space (Matrix).</param>
    public PdfFunctionDomain(in PdfRectangle domain, in PdfMatrix matrix)
        : base(matrix.MapRect(domain))
    {
        Domain = domain;
        Matrix = matrix;
    }

    /// <summary>
    /// Gets the rectangle of function inputs (Domain).
    /// </summary>
    public PdfRectangle Domain { get; }

    /// <summary>
    /// Gets the matrix that maps the domain into shading space (Matrix).
    /// </summary>
    public PdfMatrix Matrix { get; }
}
