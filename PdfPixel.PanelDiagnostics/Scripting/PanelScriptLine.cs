using PdfPixel.PdfPanel.Input;
using System.Globalization;

namespace PdfPixel.PanelDiagnostics.Scripting;

/// <summary>
/// One command of a panel script: its name and numeric arguments, the file path of an <c>open</c> or <c>screenshot</c>
/// command, the query of a <c>search</c> command, the side of a <c>fit</c> command, the field of a <c>click_field</c>
/// or <c>point_field</c> command, the key of a <c>key</c> command, the modifiers of a <c>hold</c> command or the text of a
/// <c>text</c> command.
/// </summary>
public sealed class PanelScriptLine
{
    private const string OpenCommand = "open";
    private const string ScreenshotCommand = "screenshot";
    private const string SearchCommand = "search";
    private const string ClickFieldCommand = "click_field";
    private const string PointFieldCommand = "point_field";
    private const string KeyCommand = "key";
    private const string HoldCommand = "hold";
    private const string EnterTextCommand = "text";
    private const string PasteCommand = "paste";
    private const string FitCommand = "fit";
    private const string FitWidth = "width";
    private const string FitHeight = "height";

    private static readonly Dictionary<string, int> ArgumentCounts = new()
    {
        ["size"] = 2,
        ["zoom"] = 1,
        ["scroll"] = 2,
        ["scroll_relative"] = 2,
        ["page"] = 1,
        ["click"] = 2,
        ["double_click"] = 2,
        ["sleep"] = 1,
        ["close"] = 0,
        ["gc"] = 0,
        ["thumbnails"] = 1,
        ["copy"] = 0,
        ["cut"] = 0,
        ["select_all"] = 0,
        ["undo"] = 0,
        ["redo"] = 0,
        ["thumbnails_scroll"] = 1,
    };

    private PanelScriptLine(string text, string name, float[] arguments)
    {
        Text = text;
        Name = name;
        Arguments = arguments;
    }

    /// <summary>
    /// The line as written in the script.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// The command name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The command arguments, in script order.
    /// </summary>
    public float[] Arguments { get; }

    /// <summary>
    /// The full path of the file an <c>open</c> command opens or a <c>screenshot</c> command saves, resolved against the
    /// script's directory; <see langword="null"/> for every other command.
    /// </summary>
    public string? Path { get; private init; }

    /// <summary>
    /// The text a <c>search</c> command searches for; <see langword="null"/> for every other command.
    /// </summary>
    public string? Query { get; private init; }

    /// <summary>
    /// Whether a <c>fit</c> command fits the pages to the panel's width rather than its height; <see langword="null"/>
    /// for every other command.
    /// </summary>
    public bool? FitsWidth { get; private init; }

    /// <summary>
    /// The full name of the form field of a <c>click_field</c> or <c>point_field</c> command; <see langword="null"/> for
    /// every other command.
    /// </summary>
    public string? FieldName { get; private init; }

    /// <summary>
    /// The key a <c>key</c> command presses; <see langword="null"/> for every other command.
    /// </summary>
    public PdfPanelKey? Key { get; private init; }

    /// <summary>
    /// The modifiers a <c>key</c> command holds while it presses <see cref="Key"/>, or a <c>hold</c> command holds from
    /// then on.
    /// </summary>
    public PdfPanelKeyModifiers KeyModifiers { get; private init; }

    /// <summary>
    /// The text a <c>text</c> or <c>paste</c> command enters, with the spaces at its end; <see langword="null"/> for every other command.
    /// </summary>
    public string? EnteredText { get; private init; }

    /// <summary>
    /// Reads every non-empty line of the script at <paramref name="path"/>.
    /// </summary>
    public static List<PanelScriptLine> ParseFile(string path)
    {
        string[] sourceLines = File.ReadAllLines(path);
        string scriptDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) ?? Environment.CurrentDirectory;
        List<PanelScriptLine> lines = [];

        for (int lineIndex = 0; lineIndex < sourceLines.Length; lineIndex++)
        {
            string text = sourceLines[lineIndex].Trim();

            if (text.Length == 0)
            {
                continue;
            }

            string[] tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string name = tokens[0];

            if (name == OpenCommand || name == ScreenshotCommand)
            {
                string filePath = text[name.Length..].Trim();

                if (filePath.Length == 0)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes a file path.");
                }

                lines.Add(new PanelScriptLine(text, name, []) { Path = System.IO.Path.GetFullPath(filePath, scriptDirectory) });
                continue;
            }

            if (name == FitCommand)
            {
                if (tokens.Length != 2 || (tokens[1] != FitWidth && tokens[1] != FitHeight))
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes '{FitWidth}' or '{FitHeight}'.");
                }

                lines.Add(new PanelScriptLine(text, name, []) { FitsWidth = tokens[1] == FitWidth });
                continue;
            }

            if (name == SearchCommand)
            {
                string query = text[SearchCommand.Length..].Trim();

                if (query.Length == 0)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes a query.");
                }

                lines.Add(new PanelScriptLine(text, name, []) { Query = query });
                continue;
            }

            if (name == EnterTextCommand || name == PasteCommand)
            {
                string sourceLine = sourceLines[lineIndex].TrimStart();

                if (sourceLine.Length <= name.Length + 1)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes the text to enter.");
                }

                lines.Add(new PanelScriptLine(text, name, []) { EnteredText = sourceLine[(name.Length + 1)..] });
                continue;
            }

            if (name == ClickFieldCommand || name == PointFieldCommand)
            {
                string[] parts = text.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (parts.Length != 3)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes a widget number and a field name.");
                }

                lines.Add(new PanelScriptLine(text, name, [int.Parse(parts[1], CultureInfo.InvariantCulture)]) { FieldName = parts[2] });
                continue;
            }

            if (name == HoldCommand)
            {
                if (tokens.Length != 2)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes the modifiers, such as 'control' or 'none'.");
                }

                lines.Add(new PanelScriptLine(text, name, []) { KeyModifiers = ParseModifiers(tokens[1].Split('+'), lineIndex) });
                continue;
            }

            if (name == KeyCommand)
            {
                if (tokens.Length != 2)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes one key, such as 'shift+tab'.");
                }

                string[] keyNames = tokens[1].Split('+');
                PdfPanelKeyModifiers modifiers = ParseModifiers(keyNames[..^1], lineIndex);

                lines.Add(new PanelScriptLine(text, name, []) { Key = ParseKeyName<PdfPanelKey>(keyNames[^1], lineIndex), KeyModifiers = modifiers });
                continue;
            }

            if (!ArgumentCounts.TryGetValue(name, out int argumentCount))
            {
                throw new FormatException($"Line {lineIndex + 1}: unknown command '{name}'.");
            }

            if (tokens.Length - 1 != argumentCount)
            {
                throw new FormatException($"Line {lineIndex + 1}: '{name}' takes {argumentCount} argument(s).");
            }

            float[] arguments = new float[argumentCount];

            for (int argumentIndex = 0; argumentIndex < argumentCount; argumentIndex++)
            {
                arguments[argumentIndex] = float.Parse(tokens[argumentIndex + 1], CultureInfo.InvariantCulture);
            }

            lines.Add(new PanelScriptLine(text, name, arguments));
        }

        return lines;
    }

    private static PdfPanelKeyModifiers ParseModifiers(string[] names, int lineIndex)
    {
        var modifiers = PdfPanelKeyModifiers.None;

        foreach (string name in names)
        {
            modifiers |= ParseKeyName<PdfPanelKeyModifiers>(name, lineIndex);
        }

        return modifiers;
    }

    private static TEnum ParseKeyName<TEnum>(string name, int lineIndex)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(name, ignoreCase: true, out TEnum value) || !Enum.IsDefined(value))
        {
            throw new FormatException($"Line {lineIndex + 1}: unknown key '{name}'.");
        }

        return value;
    }
}
