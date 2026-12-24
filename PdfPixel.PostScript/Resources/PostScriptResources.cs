using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Resources;

/// <summary>
/// Named resources by their categories, the local definitions apart from the global ones.
/// A category itself is a global instance of the category Category.
/// </summary>
public sealed class PostScriptResources
{
    private static readonly PostScriptLiteralName _categoryCategory = PostScriptResourceCategory.Category.ToLiteralName();

    private static readonly PostScriptLiteralName _fontCategory = PostScriptResourceCategory.Font.ToLiteralName();

    private readonly PostScriptDictionary _systemDictionary;

    // Dictionaries of the instances by the names of their categories.
    private readonly PostScriptDictionary _globalDefinitions = new();

    // All fonts, local and global.
    private readonly PostScriptDictionary _fonts = new();

    /// <summary>
    /// Initializes the standard categories, and the font directories in the system dictionary.
    /// </summary>
    internal PostScriptResources(PostScriptDictionary systemDictionary)
    {
        _systemDictionary = systemDictionary;
        _globalDefinitions.SharedValue.IsGlobal = true;

        // PLRM, Table 3.7.
        AddCategory(PostScriptResourceCategory.Font, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.CIDFont, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.CMap, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.FontSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.Encoding, PostScriptTypeNames.Array);
        AddCategory(PostScriptResourceCategory.Form, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.Pattern, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.ProcSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.ColorSpace, PostScriptTypeNames.Array);
        AddCategory(PostScriptResourceCategory.Halftone, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.ColorRendering, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.IdiomSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.InkParams, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.TrapParams, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.OutputDevice, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.ControlLanguage, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.Localization, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.PDL, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.HWOptions, PostScriptTypeNames.Dictionary);

        // PLRM, Table 3.8.
        AddCategory(PostScriptResourceCategory.Filter, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategory.ColorSpaceFamily, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategory.Emulator, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategory.IODevice, PostScriptTypeNames.String);
        AddCategory(PostScriptResourceCategory.ColorRenderingType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.FMapType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.FontType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.FormType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.HalftoneType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.ImageType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.PatternType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.FunctionType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.ShadingType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategory.TrappingType, PostScriptTypeNames.Integer);

        // PLRM, Table 3.9.
        AddCategory(PostScriptResourceCategory.Category, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategory.Generic, instanceType: null);

        PostScriptToken globalFonts = GetDefinitions(_globalDefinitions, _fontCategory).WithAccess(PostScriptAccess.ReadOnly);
        _systemDictionary.SetValue(PostScriptSystemNames.GlobalFontDirectory, globalFonts);
        _systemDictionary.SetValue(PostScriptSystemNames.SharedFontDirectory, globalFonts);
        UpdateFontDirectory(isGlobalOnly: false);
    }

    /// <summary>
    /// Gets everything restoring local memory resets: dictionaries of the instances by the names of their categories.
    /// </summary>
    internal PostScriptDictionary LocalDefinitions { get; } = new();

    /// <summary>
    /// Returns whether a category exists.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    public bool HasCategory(PostScriptToken category) => FindCategory(category) != null;

    /// <summary>
    /// Adds a category unless it exists.
    /// </summary>
    /// <param name="standardCategory">The category.</param>
    /// <param name="instanceType">The name of the type of its instances; null for any type.</param>
    internal void AddCategory(PostScriptResourceCategory standardCategory, string? instanceType)
    {
        PostScriptLiteralName category = standardCategory.ToLiteralName();

        if (HasCategory(category))
        {
            return;
        }

        PostScriptDictionary implementation = new();
        implementation.SharedValue.IsGlobal = true;

        if (instanceType != null)
        {
            implementation.SetValue(PostScriptResourceKeys.InstanceType, new PostScriptLiteralName(instanceType));
        }

        implementation.SetValue(PostScriptResourceKeys.DefineResource, new PostScriptBuiltInOperator(PostScriptOperator.DefineInstance));
        implementation.SetValue(PostScriptResourceKeys.UndefineResource, new PostScriptBuiltInOperator(PostScriptOperator.UndefineInstance));
        implementation.SetValue(PostScriptResourceKeys.FindResource, new PostScriptBuiltInOperator(PostScriptOperator.FindInstance));
        implementation.SetValue(PostScriptResourceKeys.ResourceStatus, new PostScriptBuiltInOperator(PostScriptOperator.InstanceStatus));
        implementation.SetValue(PostScriptResourceKeys.ResourceForAll, new PostScriptBuiltInOperator(PostScriptOperator.InstanceForAll));

        Define(_categoryCategory, category, implementation, isGlobal: true);
    }

    /// <summary>
    /// Returns the implementation dictionary of a category. Throws when it does not exist.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    internal PostScriptDictionary GetCategory(PostScriptToken category)
    {
        if (PostScriptDictionary.GetKey(category) is not PostScriptLiteralName)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "resource category is not a name: " + category);
        }

        return FindCategory(category) ?? throw new PostScriptException(PostScriptError.Undefined, "resource category not found: " + category);
    }

    /// <summary>
    /// Finds an instance: a local definition first, unless only the global ones are visible.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="isGlobalOnly">Whether local definitions are ignored.</param>
    /// <returns>The instance; null when there is none.</returns>
    public PostScriptToken? Find(PostScriptToken category, PostScriptToken key, bool isGlobalOnly)
    {
        PostScriptToken? localInstance = isGlobalOnly ? null : FindDefinitions(LocalDefinitions, category)?.Find(key);
        return localInstance ?? FindDefinitions(_globalDefinitions, category)?.Find(key);
    }

    /// <summary>
    /// Returns a new dictionary of all visible instances of a category, empty when there are none.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    /// <param name="isGlobalOnly">Whether local definitions are ignored.</param>
    public PostScriptDictionary GetInstances(PostScriptToken category, bool isGlobalOnly)
    {
        PostScriptDictionary instances = new();
        PostScriptDictionary? globalInstances = FindDefinitions(_globalDefinitions, category);
        PostScriptDictionary? localInstances = isGlobalOnly ? null : FindDefinitions(LocalDefinitions, category);

        if (globalInstances != null)
        {
            instances.CopyFrom(globalInstances);
        }

        // A local definition hides the global one of the same key.
        if (localInstances != null)
        {
            instances.CopyFrom(localInstances);
        }

        return instances;
    }

    /// <summary>
    /// Makes an object a read-only instance of a category. A global definition replaces a local one, too.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="instance">The object.</param>
    /// <param name="isGlobal">Whether the instance is defined in global memory, which can hold only global and simple objects.</param>
    /// <returns>The read-only instance.</returns>
    /// <exception cref="PostScriptException">There is no such category, or the instance cannot be stored.</exception>
    public PostScriptToken Define(PostScriptToken category, PostScriptToken key, PostScriptToken instance, bool isGlobal)
    {
        if (category == null)
        {
            throw new ArgumentNullException(nameof(category));
        }

        if (instance == null)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        bool isCategory = category.EqualsToken(_categoryCategory);

        if (!isCategory)
        {
            GetCategory(category);
        }

        if (isCategory && !isGlobal)
        {
            throw new PostScriptException(PostScriptError.InvalidAccess, "resource category defined in local memory: " + key);
        }

        PostScriptDictionary definitions = GetDefinitions(isGlobal ? _globalDefinitions : LocalDefinitions, category);
        definitions.EnsureCanStore(key, instance);

        if (isCategory && instance is PostScriptDictionary implementation)
        {
            // The dictionary of an existing category is read-only and cannot get another name.
            implementation.EnsureAccess(PostScriptAccessOperation.Modify);
            implementation.Store(new PostScriptLiteralName(PostScriptResourceKeys.Category), PostScriptDictionary.GetKey(key));
        }

        PostScriptToken readOnlyInstance = instance.WithAccess(PostScriptAccess.ReadOnly);
        definitions.Store(key, readOnlyInstance);

        if (isGlobal)
        {
            FindDefinitions(LocalDefinitions, category)?.Discard(key);
        }

        if (category.EqualsToken(_fontCategory))
        {
            UpdateFonts();
        }

        return readOnlyInstance;
    }

    /// <summary>
    /// Removes the local definition of an instance and, when asked for, the global one. Does nothing when there is none.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="isGlobal">Whether the global definition is removed, too.</param>
    public void Undefine(PostScriptToken category, PostScriptToken key, bool isGlobal)
    {
        if (category == null)
        {
            throw new ArgumentNullException(nameof(category));
        }

        FindDefinitions(LocalDefinitions, category)?.Discard(key);

        if (isGlobal)
        {
            FindDefinitions(_globalDefinitions, category)?.Discard(key);
        }

        if (category.EqualsToken(_fontCategory))
        {
            UpdateFonts();
        }
    }

    /// <summary>
    /// Sets FontDirectory to the visible fonts, after the allocation mode has changed or local memory is restored.
    /// </summary>
    /// <param name="isGlobalOnly">Whether only global fonts are visible.</param>
    internal void UpdateFontDirectory(bool isGlobalOnly)
    {
        UpdateFonts();

        PostScriptDictionary fonts = isGlobalOnly ? GetDefinitions(_globalDefinitions, _fontCategory) : _fonts;
        _systemDictionary.Store(new PostScriptLiteralName(PostScriptSystemNames.FontDirectory), fonts);
    }

    // A program can keep the dictionary, so its entries are replaced and not the dictionary.
    private void UpdateFonts()
    {
        PostScriptDictionary fonts = GetInstances(_fontCategory, isGlobalOnly: false);
        fonts.WithAccess(PostScriptAccess.ReadOnly);
        _fonts.SharedValue.Restore(fonts.SharedValue);
    }

    private PostScriptDictionary? FindCategory(PostScriptToken category)
        => FindDefinitions(_globalDefinitions, _categoryCategory)?.Find(category) as PostScriptDictionary;

    private static PostScriptDictionary? FindDefinitions(PostScriptDictionary allDefinitions, PostScriptToken category)
        => allDefinitions.Find(category) as PostScriptDictionary;

    // A category has a dictionary of its instances only after the first one, and restoring local memory can remove it.
    private static PostScriptDictionary GetDefinitions(PostScriptDictionary allDefinitions, PostScriptToken category)
    {
        PostScriptDictionary? definitions = FindDefinitions(allDefinitions, category);

        if (definitions == null)
        {
            definitions = new PostScriptDictionary();
            definitions.SharedValue.IsGlobal = allDefinitions.IsGlobal;
            allDefinitions.Store(category, definitions);
        }

        return definitions;
    }
}
