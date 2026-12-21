namespace PdfPixel.Parsing;

/// <summary>
/// Kind of a content stream token.
/// </summary>
internal enum PdfContentStreamValueKind : byte
{
    /// <summary>
    /// An integer.
    /// </summary>
    Integer,

    /// <summary>
    /// A real number.
    /// </summary>
    Real,

    /// <summary>
    /// The keyword true or false.
    /// </summary>
    Boolean,

    /// <summary>
    /// The keyword null.
    /// </summary>
    Null,

    /// <summary>
    /// An operator.
    /// </summary>
    Operator,

    /// <summary>
    /// A name, string, array or dictionary, held as its extent in the data of the <see cref="PdfParseContext"/>.
    /// </summary>
    Value,

    /// <summary>
    /// The entries of an inline image, the keys and values between its BI and ID operators, held as their extent in the
    /// data of the <see cref="PdfParseContext"/>.
    /// </summary>
    InlineImageEntries,

    /// <summary>
    /// The data of an inline image, between its ID and EI operators, held as its extent in the data of the
    /// <see cref="PdfParseContext"/>.
    /// </summary>
    InlineImageData
}
