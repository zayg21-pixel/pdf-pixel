using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;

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

    private bool TryProcessResourceOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            case PostScriptOperator.FindResource:
            {
                    PostScriptToken category = stack.Pop();
                    PostScriptToken resourceName = stack.Pop();
                    PostScriptToken categoryResource = _resources.GetValue(category);

                if (categoryResource is PostScriptDictionary dict)
                {
                        PostScriptToken resource = dict.GetValue(resourceName);
                    stack.Push(resource);
                }
                else
                {
                    _logger?.LogWarning("Resource category not found: {Category}", category);
                }

                return true;
            }
            case PostScriptOperator.DefineFont:
            {
                PostScriptToken value = stack.Pop();
                PostScriptToken key = stack.Pop();

                if (value is not PostScriptDictionary)
                {
                    EnsureUnsupportedResult(value);
                }

                DefineResource(FontResourceCategory, key, value);
                stack.Push(value);

                return true;
            }
            case PostScriptOperator.DefineResource:
            {
                PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
                PostScriptToken value = stack.Pop();
                PostScriptToken key = stack.Pop();

                DefineResource(category.Name, key, value);
                stack.Push(value);

                return true;
            }
            case PostScriptOperator.UndefineResource:
            {
                PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
                PostScriptToken key = stack.Pop();
                PostScriptDictionary? instances = GetResourceCategory(category.Name);

                if (instances != null)
                {
                    if (!instances.Remove(key))
                    {
                        _logger?.LogWarning("Resource '{ResourceName}' not found in category '{Category}' for undefineresource.", key, category.Name);
                    }
                }
                else
                {
                    _logger?.LogWarning("Resource category not found: {Category} for undefineresource.", category.Name);
                }

                return true;
            }
            case PostScriptOperator.ResourceStatus:
            {
                stack.Ensure(2);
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
                return true;
            }
            case PostScriptOperator.ResourceForAll:
            {
                _logger?.LogWarning("resourceforall operator is not implemented.");
                return true;
            }
        }

        return false;
    }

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

    private void DefineResource(string category, PostScriptToken key, PostScriptToken value)
    {
        PostScriptDictionary instances = GetResourceCategory(category)
            ?? throw new InvalidOperationException("undefined: resource category " + category);

        instances.SetValue(key, value);
        value.SetAccessLevel(PostScriptAccess.ReadOnly);

        // An instance of the Category category makes a new category.
        if (category == CategoryResourceCategory && _resources.Find(key) == null)
        {
            _resources.SetValue(key, new PostScriptDictionary());
        }
    }
}
