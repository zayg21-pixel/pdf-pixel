using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Resources;

/// <summary>
/// Named resources by their categories, the local definitions apart from the global ones.
/// A category itself is a global instance of the category Category.
/// </summary>
internal sealed class PostScriptResources
{
    public const string FontCategory = "Font";

    private const string CategoryCategory = "Category";
    private const string InstanceTypeKey = "InstanceType";

    private const string DictionaryType = "dicttype";
    private const string ArrayType = "arraytype";
    private const string NameType = "nametype";
    private const string StringType = "stringtype";
    private const string IntegerType = "integertype";

    private static readonly PostScriptLiteralName _categoryCategory = new(CategoryCategory);

    // Dictionaries of the instances by the names of their categories.
    private readonly PostScriptDictionary _globalDefinitions = new();

    public PostScriptResources()
    {
        _globalDefinitions.SharedValue.IsGlobal = true;

        // PLRM, Table 3.7.
        AddCategory(FontCategory, DictionaryType);
        AddCategory("CIDFont", DictionaryType);
        AddCategory("CMap", DictionaryType);
        AddCategory("FontSet", DictionaryType);
        AddCategory("Encoding", ArrayType);
        AddCategory("Form", DictionaryType);
        AddCategory("Pattern", DictionaryType);
        AddCategory("ProcSet", DictionaryType);
        AddCategory("ColorSpace", ArrayType);
        AddCategory("Halftone", DictionaryType);
        AddCategory("ColorRendering", DictionaryType);
        AddCategory("IdiomSet", DictionaryType);
        AddCategory("InkParams", DictionaryType);
        AddCategory("TrapParams", DictionaryType);
        AddCategory("OutputDevice", DictionaryType);
        AddCategory("ControlLanguage", DictionaryType);
        AddCategory("Localization", DictionaryType);
        AddCategory("PDL", DictionaryType);
        AddCategory("HWOptions", DictionaryType);

        // PLRM, Table 3.8.
        AddCategory("Filter", NameType);
        AddCategory("ColorSpaceFamily", NameType);
        AddCategory("Emulator", NameType);
        AddCategory("IODevice", StringType);
        AddCategory("ColorRenderingType", IntegerType);
        AddCategory("FMapType", IntegerType);
        AddCategory("FontType", IntegerType);
        AddCategory("FormType", IntegerType);
        AddCategory("HalftoneType", IntegerType);
        AddCategory("ImageType", IntegerType);
        AddCategory("PatternType", IntegerType);
        AddCategory("FunctionType", IntegerType);
        AddCategory("ShadingType", IntegerType);
        AddCategory("TrappingType", IntegerType);

        // PLRM, Table 3.9.
        AddCategory(CategoryCategory, DictionaryType);
        AddCategory("Generic", instanceType: null);

        PostScriptLiteralName fontCategory = new(FontCategory);
        LocalFonts = GetDefinitions(LocalDefinitions, fontCategory);
        LocalFonts.WithAccess(PostScriptAccess.ReadOnly);
        GlobalFonts = GetDefinitions(_globalDefinitions, fontCategory);
        GlobalFonts.WithAccess(PostScriptAccess.ReadOnly);
    }

    /// <summary>
    /// Gets everything restoring local memory resets: dictionaries of the instances by the names of their categories.
    /// </summary>
    public PostScriptDictionary LocalDefinitions { get; } = new();

    /// <summary>
    /// Gets the fonts defined in local memory. Programs can only read the dictionary.
    /// </summary>
    public PostScriptDictionary LocalFonts { get; }

    /// <summary>
    /// Gets the fonts defined in global memory. Programs can only read the dictionary.
    /// </summary>
    public PostScriptDictionary GlobalFonts { get; }

    public bool HasCategory(PostScriptToken category) => FindCategory(category) != null;

    /// <summary>
    /// Adds a category unless it exists.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="instanceType">The name of the type of its instances; null for any type.</param>
    public void AddCategory(string name, string? instanceType)
    {
        PostScriptLiteralName category = new(name);

        if (HasCategory(category))
        {
            return;
        }

        PostScriptDictionary implementation = new();
        implementation.SharedValue.IsGlobal = true;

        if (instanceType != null)
        {
            implementation.SetValue(InstanceTypeKey, new PostScriptLiteralName(instanceType));
        }

        Define(_categoryCategory, category, implementation, isGlobal: true);
    }

    /// <summary>
    /// Returns the name of the type the instances of a category must have; null when they can have any type.
    /// </summary>
    public PostScriptToken? FindInstanceType(PostScriptToken category) => FindCategory(category)?.Find(InstanceTypeKey);

    /// <summary>
    /// Finds an instance: a local definition first, unless only the global ones are visible.
    /// </summary>
    public PostScriptToken? Find(PostScriptToken category, PostScriptToken key, bool isGlobalOnly)
    {
        PostScriptToken? localInstance = isGlobalOnly ? null : FindDefinition(LocalDefinitions, category, key);
        return localInstance ?? FindDefinition(_globalDefinitions, category, key);
    }

    /// <summary>
    /// Returns a new dictionary of all visible instances of a category.
    /// </summary>
    public PostScriptDictionary GetInstances(PostScriptToken category, bool isGlobalOnly)
    {
        PostScriptDictionary instances = new();
        instances.CopyFrom(GetDefinitions(_globalDefinitions, category));

        if (!isGlobalOnly)
        {
            // A local definition hides the global one of the same key.
            instances.CopyFrom(GetDefinitions(LocalDefinitions, category));
        }

        return instances;
    }

    /// <summary>
    /// Makes an object a read-only instance of an existing category. A global definition replaces a local one, too.
    /// </summary>
    /// <returns>The read-only instance.</returns>
    public PostScriptToken Define(PostScriptToken category, PostScriptToken key, PostScriptToken instance, bool isGlobal)
    {
        bool isCategory = category.EqualsToken(_categoryCategory);

        if (isCategory && !isGlobal)
        {
            throw new PostScriptException(PostScriptError.InvalidAccess, "resource category defined in local memory: " + key);
        }

        PostScriptDictionary definitions = GetDefinitions(isGlobal ? _globalDefinitions : LocalDefinitions, category);
        definitions.EnsureCanStore(key, instance);

        if (isCategory && instance is PostScriptDictionary implementation)
        {
            implementation.Store(_categoryCategory, PostScriptDictionary.GetKey(key));
        }

        PostScriptToken readOnlyInstance = instance.WithAccess(PostScriptAccess.ReadOnly);
        definitions.Store(key, readOnlyInstance);

        if (isGlobal)
        {
            GetDefinitions(LocalDefinitions, category).Discard(key);
        }

        return readOnlyInstance;
    }

    /// <summary>
    /// Removes the local definition of an instance and, when asked for, the global one.
    /// </summary>
    public void Undefine(PostScriptToken category, PostScriptToken key, bool isGlobal)
    {
        GetDefinitions(LocalDefinitions, category).Discard(key);

        if (isGlobal)
        {
            GetDefinitions(_globalDefinitions, category).Discard(key);
        }
    }

    private PostScriptDictionary? FindCategory(PostScriptToken category)
        => FindDefinition(_globalDefinitions, _categoryCategory, category) as PostScriptDictionary;

    private static PostScriptToken? FindDefinition(PostScriptDictionary allDefinitions, PostScriptToken category, PostScriptToken key)
        => (allDefinitions.Find(category) as PostScriptDictionary)?.Find(key);

    // Restoring local memory can remove the local dictionary of a category that still exists.
    private static PostScriptDictionary GetDefinitions(PostScriptDictionary allDefinitions, PostScriptToken category)
    {
        if (allDefinitions.Find(category) is not PostScriptDictionary definitions)
        {
            definitions = new PostScriptDictionary();
            definitions.SharedValue.IsGlobal = allDefinitions.IsGlobal;
            allDefinitions.Store(category, definitions);
        }

        return definitions;
    }
}
