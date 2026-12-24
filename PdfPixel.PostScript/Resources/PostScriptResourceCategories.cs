namespace PdfPixel.PostScript.Resources;

/// <summary>
/// Names of the standard resource categories (PLRM, Tables 3.7 to 3.9).
/// </summary>
public static class PostScriptResourceCategories
{
    /// <summary>
    /// Font dictionaries.
    /// </summary>
    public const string Font = "Font";

    /// <summary>
    /// Dictionaries of CID-keyed fonts.
    /// </summary>
    public const string CidFont = "CIDFont";

    /// <summary>
    /// Character code mappings of composite fonts.
    /// </summary>
    public const string CMap = "CMap";

    /// <summary>
    /// Sets of fonts defined together.
    /// </summary>
    public const string FontSet = "FontSet";

    /// <summary>
    /// Encoding arrays of fonts.
    /// </summary>
    public const string Encoding = "Encoding";

    /// <summary>
    /// Form dictionaries.
    /// </summary>
    public const string Form = "Form";

    /// <summary>
    /// Pattern dictionaries.
    /// </summary>
    public const string Pattern = "Pattern";

    /// <summary>
    /// Dictionaries of procedures.
    /// </summary>
    public const string ProcedureSet = "ProcSet";

    /// <summary>
    /// Color space arrays.
    /// </summary>
    public const string ColorSpace = "ColorSpace";

    /// <summary>
    /// Halftone dictionaries.
    /// </summary>
    public const string Halftone = "Halftone";

    /// <summary>
    /// Color rendering dictionaries.
    /// </summary>
    public const string ColorRendering = "ColorRendering";

    /// <summary>
    /// Procedures and the ones that replace them when a procedure is bound.
    /// </summary>
    public const string IdiomSet = "IdiomSet";

    /// <summary>
    /// Dictionaries of ink properties.
    /// </summary>
    public const string InkParameters = "InkParams";

    /// <summary>
    /// Dictionaries of trapping parameters.
    /// </summary>
    public const string TrapParameters = "TrapParams";

    /// <summary>
    /// Dictionaries of the capabilities of output devices.
    /// </summary>
    public const string OutputDevice = "OutputDevice";

    /// <summary>
    /// Control languages.
    /// </summary>
    public const string ControlLanguage = "ControlLanguage";

    /// <summary>
    /// Natural languages of messages.
    /// </summary>
    public const string Localization = "Localization";

    /// <summary>
    /// Page description languages.
    /// </summary>
    public const string PageDescriptionLanguage = "PDL";

    /// <summary>
    /// Hardware options.
    /// </summary>
    public const string HardwareOptions = "HWOptions";

    /// <summary>
    /// Names of filters.
    /// </summary>
    public const string Filter = "Filter";

    /// <summary>
    /// Names of color space families.
    /// </summary>
    public const string ColorSpaceFamily = "ColorSpaceFamily";

    /// <summary>
    /// Names of language emulators.
    /// </summary>
    public const string Emulator = "Emulator";

    /// <summary>
    /// Names of input and output devices, as strings.
    /// </summary>
    public const string IODevice = "IODevice";

    /// <summary>
    /// Supported types of color rendering dictionaries.
    /// </summary>
    public const string ColorRenderingType = "ColorRenderingType";

    /// <summary>
    /// Supported mapping algorithms of composite fonts.
    /// </summary>
    public const string FMapType = "FMapType";

    /// <summary>
    /// Supported font types.
    /// </summary>
    public const string FontType = "FontType";

    /// <summary>
    /// Supported form types.
    /// </summary>
    public const string FormType = "FormType";

    /// <summary>
    /// Supported halftone types.
    /// </summary>
    public const string HalftoneType = "HalftoneType";

    /// <summary>
    /// Supported image types.
    /// </summary>
    public const string ImageType = "ImageType";

    /// <summary>
    /// Supported pattern types.
    /// </summary>
    public const string PatternType = "PatternType";

    /// <summary>
    /// Supported function types.
    /// </summary>
    public const string FunctionType = "FunctionType";

    /// <summary>
    /// Supported shading types.
    /// </summary>
    public const string ShadingType = "ShadingType";

    /// <summary>
    /// Supported trapping types.
    /// </summary>
    public const string TrappingType = "TrappingType";

    /// <summary>
    /// The resource categories themselves.
    /// </summary>
    public const string Category = "Category";

    /// <summary>
    /// The category new ones are made from, with instances of any type.
    /// </summary>
    public const string Generic = "Generic";
}
