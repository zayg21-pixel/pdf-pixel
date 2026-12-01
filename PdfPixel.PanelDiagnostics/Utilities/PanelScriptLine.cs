using System.Globalization;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// One command of a panel script: its name and numeric arguments, or the file path of an <c>open</c> command.
/// </summary>
internal sealed class PanelScriptLine
{
    private const string OpenCommand = "open";

    private static readonly Dictionary<string, int> ArgumentCounts = new()
    {
        ["size"] = 2,
        ["zoom"] = 1,
        ["scroll"] = 2,
        ["scroll_relative"] = 2,
        ["page"] = 1,
        ["sleep"] = 1,
        ["close"] = 0,
    };

    private PanelScriptLine(string text, string name, float[] arguments, string? path)
    {
        Text = text;
        Name = name;
        Arguments = arguments;
        Path = path;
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
    /// The full path of the file an <c>open</c> command opens, resolved against the script's directory; <see langword="null"/>
    /// for every other command.
    /// </summary>
    public string? Path { get; }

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

            if (name == OpenCommand)
            {
                string filePath = text[OpenCommand.Length..].Trim();

                if (filePath.Length == 0)
                {
                    throw new FormatException($"Line {lineIndex + 1}: '{name}' takes a file path.");
                }

                lines.Add(new PanelScriptLine(text, name, [], System.IO.Path.GetFullPath(filePath, scriptDirectory)));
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

            lines.Add(new PanelScriptLine(text, name, arguments, path: null));
        }

        return lines;
    }
}
