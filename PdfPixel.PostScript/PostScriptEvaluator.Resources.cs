using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    /// <summary>
    /// The PostScript resource category name used when registering and looking up font resources
    /// via the definefont and findresource operators.
    /// </summary>
    public const string FontResourceCategory = "Font";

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
                    PostScriptLiteralName resourceName = stack.PopOfType<PostScriptLiteralName>();

                SetResourceValue(FontResourceCategory, resourceName.Name, value);

                value.SetAccessLevel(PostScriptAccess.ReadOnly);

                stack.Push(value);

                return true;
            }
            case PostScriptOperator.DefineResource:
            {
                    PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
                    PostScriptToken value = stack.Pop();
                    PostScriptLiteralName resourceName = stack.PopOfType<PostScriptLiteralName>();

                SetResourceValue(category.Name, resourceName.Name, value);

                value.SetAccessLevel(PostScriptAccess.ReadOnly);

                stack.Push(value);

                return true;
            }
            case PostScriptOperator.UndefineResource:
            {
                    PostScriptLiteralName category = stack.PopOfType<PostScriptLiteralName>();
                    PostScriptLiteralName resourceName = stack.PopOfType<PostScriptLiteralName>();

                if (_resources.Entries.TryGetValue(category.Name, out PostScriptToken? categoryToken) && categoryToken is PostScriptDictionary categoryDict)
                {
                    if (categoryDict.Entries.Remove(resourceName.Name))
                    {
                        // Resource removed
                    }
                    else
                    {
                        _logger?.LogWarning("Resource '{ResourceName}' not found in category '{Category}' for undefineresource.", resourceName.Name, category.Name);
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
                _logger?.LogWarning("resourcestatus operator is not implemented.");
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

        if (!_resources.Entries.TryGetValue(category, out PostScriptToken? categoryToken) || categoryToken is not PostScriptDictionary categoryDict)
        {
            categoryDict = new PostScriptDictionary();
            _resources.Entries[category] = categoryDict;
        }

        categoryDict.Entries[name] = value;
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

        if (_resources.Entries.TryGetValue(category, out PostScriptToken? categoryToken)
            && categoryToken is PostScriptDictionary categoryDict
            && categoryDict.Entries.TryGetValue(name, out PostScriptToken? resourceValue))
        {
            return resourceValue;
        }

        return null;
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

        if (_resources.Entries.TryGetValue(category, out PostScriptToken? categoryToken) && categoryToken is PostScriptDictionary categoryDict)
        {
            return categoryDict;
        }

        return null;
    }
}
