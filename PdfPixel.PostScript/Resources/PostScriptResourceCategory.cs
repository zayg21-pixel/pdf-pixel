namespace PdfPixel.PostScript.Resources;

/// <summary>
/// Standard resource categories (PLRM, Tables 3.7 to 3.9), spelled as in PostScript.
/// </summary>
public enum PostScriptResourceCategory
{
    /// <summary>
    /// Font dictionaries.
    /// </summary>
    Font,

    /// <summary>
    /// Dictionaries of CID-keyed fonts.
    /// </summary>
    CIDFont,

    /// <summary>
    /// Character code mappings of composite fonts.
    /// </summary>
    CMap,

    /// <summary>
    /// Sets of fonts defined together.
    /// </summary>
    FontSet,

    /// <summary>
    /// Encoding arrays of fonts.
    /// </summary>
    Encoding,

    /// <summary>
    /// Form dictionaries.
    /// </summary>
    Form,

    /// <summary>
    /// Pattern dictionaries.
    /// </summary>
    Pattern,

    /// <summary>
    /// Dictionaries of procedures.
    /// </summary>
    ProcSet,

    /// <summary>
    /// Color space arrays.
    /// </summary>
    ColorSpace,

    /// <summary>
    /// Halftone dictionaries.
    /// </summary>
    Halftone,

    /// <summary>
    /// Color rendering dictionaries.
    /// </summary>
    ColorRendering,

    /// <summary>
    /// Procedures and the ones that replace them when a procedure is bound.
    /// </summary>
    IdiomSet,

    /// <summary>
    /// Dictionaries of ink properties.
    /// </summary>
    InkParams,

    /// <summary>
    /// Dictionaries of trapping parameters.
    /// </summary>
    TrapParams,

    /// <summary>
    /// Dictionaries of the capabilities of output devices.
    /// </summary>
    OutputDevice,

    /// <summary>
    /// Control languages.
    /// </summary>
    ControlLanguage,

    /// <summary>
    /// Natural languages of messages.
    /// </summary>
    Localization,

    /// <summary>
    /// Page description languages.
    /// </summary>
    PDL,

    /// <summary>
    /// Hardware options.
    /// </summary>
    HWOptions,

    /// <summary>
    /// Names of filters.
    /// </summary>
    Filter,

    /// <summary>
    /// Names of color space families.
    /// </summary>
    ColorSpaceFamily,

    /// <summary>
    /// Names of language emulators.
    /// </summary>
    Emulator,

    /// <summary>
    /// Names of input and output devices, as strings.
    /// </summary>
    IODevice,

    /// <summary>
    /// Supported types of color rendering dictionaries.
    /// </summary>
    ColorRenderingType,

    /// <summary>
    /// Supported mapping algorithms of composite fonts.
    /// </summary>
    FMapType,

    /// <summary>
    /// Supported font types.
    /// </summary>
    FontType,

    /// <summary>
    /// Supported form types.
    /// </summary>
    FormType,

    /// <summary>
    /// Supported halftone types.
    /// </summary>
    HalftoneType,

    /// <summary>
    /// Supported image types.
    /// </summary>
    ImageType,

    /// <summary>
    /// Supported pattern types.
    /// </summary>
    PatternType,

    /// <summary>
    /// Supported function types.
    /// </summary>
    FunctionType,

    /// <summary>
    /// Supported shading types.
    /// </summary>
    ShadingType,

    /// <summary>
    /// Supported trapping types.
    /// </summary>
    TrappingType,

    /// <summary>
    /// The resource categories themselves.
    /// </summary>
    Category,

    /// <summary>
    /// The category new ones are made from, with instances of any type.
    /// </summary>
    Generic
}
