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
    private static readonly PostScriptLiteralName _categoryCategory = new(PostScriptResourceCategories.Category);

    private static readonly PostScriptLiteralName _fontCategory = new(PostScriptResourceCategories.Font);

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
        AddCategory(PostScriptResourceCategories.Font, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.CidFont, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.CMap, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.FontSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.Encoding, PostScriptTypeNames.Array);
        AddCategory(PostScriptResourceCategories.Form, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.Pattern, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.ProcedureSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.ColorSpace, PostScriptTypeNames.Array);
        AddCategory(PostScriptResourceCategories.Halftone, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.ColorRendering, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.IdiomSet, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.InkParameters, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.TrapParameters, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.OutputDevice, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.ControlLanguage, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.Localization, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.PageDescriptionLanguage, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.HardwareOptions, PostScriptTypeNames.Dictionary);

        // PLRM, Table 3.8.
        AddCategory(PostScriptResourceCategories.Filter, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategories.ColorSpaceFamily, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategories.Emulator, PostScriptTypeNames.Name);
        AddCategory(PostScriptResourceCategories.IODevice, PostScriptTypeNames.String);
        AddCategory(PostScriptResourceCategories.ColorRenderingType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.FMapType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.FontType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.FormType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.HalftoneType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.ImageType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.PatternType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.FunctionType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.ShadingType, PostScriptTypeNames.Integer);
        AddCategory(PostScriptResourceCategories.TrappingType, PostScriptTypeNames.Integer);

        // PLRM, Table 3.9.
        AddCategory(PostScriptResourceCategories.Category, PostScriptTypeNames.Dictionary);
        AddCategory(PostScriptResourceCategories.Generic, instanceType: null);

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
    /// <param name="name">The name of the category.</param>
    /// <param name="instanceType">The name of the type of its instances; null for any type.</param>
    internal void AddCategory(string name, string? instanceType)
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
            implementation.SetValue(PostScriptResourceKeys.InstanceType, new PostScriptLiteralName(instanceType));
        }

        Define(_categoryCategory, category, implementation, isGlobal: true);
    }

    /// <summary>
    /// Returns the name of the type the instances of a category must have; null when they can have any type.
    /// </summary>
    /// <param name="category">The name of the category.</param>
    internal PostScriptToken? FindInstanceType(PostScriptToken category) => FindCategory(category)?.Find(PostScriptResourceKeys.InstanceType);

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
            EnsureCategory(category);
        }

        if (isCategory && !isGlobal)
        {
            throw new PostScriptException(PostScriptError.InvalidAccess, "resource category defined in local memory: " + key);
        }

        PostScriptDictionary definitions = GetDefinitions(isGlobal ? _globalDefinitions : LocalDefinitions, category);
        definitions.EnsureCanStore(key, instance);

        if (isCategory && instance is PostScriptDictionary implementation)
        {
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

    /// <summary>
    /// Throws when a category does not exist.
    /// </summary>
    internal void EnsureCategory(PostScriptToken category)
    {
        if (!HasCategory(category))
        {
            throw new PostScriptException(PostScriptError.Undefined, "resource category not found: " + category);
        }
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
