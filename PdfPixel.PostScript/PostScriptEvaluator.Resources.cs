using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    /// <summary>
    /// The PostScript resource category name used when registering and looking up font resources
    /// via the definefont and findresource operators.
    /// </summary>
    public const string FontResourceCategory = "Font";

    private const string CategoryResourceCategory = "Category";

    // PLRM, Tables 3.7 to 3.9.
    private static readonly string[] _standardCategories =
    [
        FontResourceCategory,
        "CIDFont",
        "CMap",
        "FontSet",
        "Encoding",
        "Form",
        "Pattern",
        "ProcSet",
        "ColorSpace",
        "Halftone",
        "ColorRendering",
        "IdiomSet",
        "InkParams",
        "TrapParams",
        "OutputDevice",
        "ControlLanguage",
        "Localization",
        "PDL",
        "HWOptions",
        "Filter",
        "ColorSpaceFamily",
        "Emulator",
        "IODevice",
        "ColorRenderingType",
        "FMapType",
        "FontType",
        "FormType",
        "HalftoneType",
        "ImageType",
        "PatternType",
        "FunctionType",
        "ShadingType",
        "TrappingType",
        CategoryResourceCategory,
        "Generic"
    ];

    /// <summary>
    /// Add or override a resource value in the Resources dictionary.
    /// </summary>
    public void SetResourceValue(string category, string name, PostScriptToken value)
    {
        if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (_resources.Find(category) is not PostScriptDictionary categoryDict)
        {
            categoryDict = new PostScriptDictionary();
            _resources.SetValue(category, categoryDict);
        }

        categoryDict.SetValue(name, value);
    }

    /// <summary>
    /// Retrieves a resource value from the Resources dictionary or null if not found.
    /// </summary>
    public PostScriptToken? GetResourceValue(string category, string name)
    {
        if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return GetResourceCategory(category)?.Find(name);
    }

    /// <summary>
    /// Returns the entire resource category dictionary or null if not found.
    /// </summary>
    public PostScriptDictionary? GetResourceCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        return _resources.Find(category) as PostScriptDictionary;
    }

    private void FindResourceOperator(PostScriptOperandStack stack)
    {
        PostScriptToken category = stack.Pop();
        PostScriptToken key = stack.Pop();

        if (_resources.GetValue(category) is not PostScriptDictionary instances)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "resource category is not a dictionary: " + category);
        }

        stack.Push(instances.Find(key) ?? throw new PostScriptException(PostScriptError.UndefinedResource, "resource not found: " + key));
    }

    private void DefineFontOperator(PostScriptOperandStack stack)
    {
        PostScriptToken value = stack.Pop();
        PostScriptToken key = stack.Pop();

        if (value is not PostScriptDictionary)
        {
            EnsureUnsupportedResult(value);
        }

        stack.Push(DefineResource(FontResourceCategory, key, value));
    }

    private void DefineResourceOperator(PostScriptOperandStack stack)
    {
        PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
        PostScriptToken value = stack.Pop();
        PostScriptToken key = stack.Pop();

        stack.Push(DefineResource(category.Name, key, value));
    }

    private void UndefineResourceOperator(PostScriptOperandStack stack)
    {
        PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
        PostScriptToken key = stack.Pop();
        bool isRemoved = GetResourceCategory(category.Name)?.Remove(key) ?? false;

        if (!isRemoved)
        {
            _logger.LogWarning("Resource '{ResourceName}' not found in category '{Category}' for undefineresource.", key, category.Name);
        }
    }

    private void ResourceStatusOperator(PostScriptOperandStack stack)
    {
        PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
        PostScriptToken key = stack.Pop();
        bool exists = GetResourceCategory(category.Name)?.Find(key) != null;

        if (exists)
        {
            // Status 0 is a resource defined explicitly, size -1 an unknown size.
            stack.Push(new PostScriptInteger(0));
            stack.Push(new PostScriptInteger(-1));
        }

        stack.Push(new PostScriptBoolean(exists));
    }

    private PostScriptToken DefineResource(string category, PostScriptToken key, PostScriptToken value)
    {
        PostScriptDictionary instances = GetResourceCategory(category)
            ?? throw new PostScriptException(PostScriptError.Undefined, "resource category not found: " + category);

        PostScriptToken instance = value.WithAccess(PostScriptAccess.ReadOnly);
        instances.SetValue(key, instance);

        // An instance of the Category category makes a new category.
        if (category == CategoryResourceCategory && _resources.Find(key) == null)
        {
            _resources.SetValue(key, new PostScriptDictionary());
        }

        return instance;
    }
}
