using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Resources;

/// <summary>
/// Template for the keys of resources: * stands for any characters, ? for a single one, and \ makes
/// the character after it an ordinary one.
/// </summary>
internal sealed class PostScriptResourceTemplate
{
    private const char AnyCharacters = '*';
    private const char AnyCharacter = '?';
    private const char Escape = '\\';

    private readonly string _template;

    public PostScriptResourceTemplate(string template) => _template = template;

    /// <summary>
    /// Returns whether the template matches a key. A key that is not a name matches only a single *.
    /// </summary>
    public bool IsMatch(PostScriptToken key)
    {
        if (key is not PostScriptLiteralName name)
        {
            return _template.Length == 1 && _template[0] == AnyCharacters;
        }

        return IsMatch(name.Name);
    }

    private bool IsMatch(string text)
    {
        int templatePosition = 0;
        int textPosition = 0;

        // Where to continue with one more character for the last *.
        int? retryTemplatePosition = null;
        int retryTextPosition = 0;

        while (textPosition < text.Length)
        {
            if (templatePosition < _template.Length && _template[templatePosition] == AnyCharacters)
            {
                templatePosition++;
                retryTemplatePosition = templatePosition;
                retryTextPosition = textPosition;
            }
            else if (IsCharacterMatch(templatePosition, text[textPosition]))
            {
                templatePosition += GetElementLength(templatePosition);
                textPosition++;
            }
            else if (retryTemplatePosition != null)
            {
                retryTextPosition++;
                templatePosition = retryTemplatePosition.Value;
                textPosition = retryTextPosition;
            }
            else
            {
                return false;
            }
        }

        while (templatePosition < _template.Length && _template[templatePosition] == AnyCharacters)
        {
            templatePosition++;
        }

        return templatePosition == _template.Length;
    }

    private bool IsCharacterMatch(int templatePosition, char character)
    {
        if (templatePosition >= _template.Length)
        {
            return false;
        }

        // The last character of an element is the one it stands for.
        int length = GetElementLength(templatePosition);
        char element = _template[templatePosition + length - 1];

        return element == character || (length == 1 && element == AnyCharacter);
    }

    // An escape character at the end of the template is an ordinary one.
    private int GetElementLength(int templatePosition)
        => (_template[templatePosition] == Escape && templatePosition + 1 < _template.Length) ? 2 : 1;
}
