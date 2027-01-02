using PdfPixel.Diagnostics;
using PdfPixel.PanelDiagnostics.Commands;
using System.CommandLine;

namespace PdfPixel.PanelDiagnostics;

internal sealed class Program
{
    private static int Main(string[] args)
    {
        Argument<FileInfo> pdfArgument = new("pdf")
        {
            Description = "Path to the PDF to open in the panel."
        };

        Argument<FileInfo> scriptArgument = new("script")
        {
            Description = "Path to the script to replay, one command per line: size <w> <h>, zoom <scale>, fit width|height, scroll <x> <y>, scroll_relative <dx> <dy> (as the mouse wheel does), page <n>, click <x> <y> and double_click <x> <y> (in panel pixels), click_field <widget number> <field name> (the widget of the field on the visible pages, counted from 1), point_field <widget number> <field name> (moves the pointer there), hold <modifiers> (control, shift or none, for the next clicks), key <key> (tab, shift+tab, space, enter, escape, up, down, left, right, home, end, backspace, delete), text <text> (enters it with the spaces at its end), select_all and copy (in the focused text field, or the text of the page), cut, paste <text>, undo, redo (in the focused text field; copy and cut log the text), screenshot <png path, relative to the script>, sleep <seconds>, close (closes the document and reports what its memory pool still holds), open <pdf path, relative to the script>."
        };

        Option<ProfileMode> profileOption = new("--profile")
        {
            Description = "Profiles the replay: 'cpu' reports the methods the time went to, 'memory' the types allocated and the peak memory, 'heap' what the panel holds at the end.",
            DefaultValueFactory = _ => ProfileMode.None
        };

        Option<bool> placeholdersOption = new("--placeholders")
        {
            Description = "Requests the thumbnails of the visible pages after every render, as a host drawing them as placeholders does."
        };

        Option<DirectoryInfo?> saveThumbnailsOption = new("--save-thumbnails")
        {
            Description = "Saves every produced thumbnail as a PNG file into this directory."
        };

        RootCommand rootCommand = new("Replays a script of user interactions against a PDF panel, logging frames and blocked time.")
        {
            pdfArgument,
            scriptArgument,
            profileOption,
            placeholdersOption,
            saveThumbnailsOption
        };

        rootCommand.SetAction(parseResult =>
        {
            FileInfo? pdfFile = parseResult.GetValue(pdfArgument);
            FileInfo? scriptFile = parseResult.GetValue(scriptArgument);

            if (pdfFile == null || scriptFile == null)
            {
                return 1;
            }

            ReplayCommand.Run(pdfFile, scriptFile, parseResult.GetValue(profileOption), parseResult.GetValue(placeholdersOption), parseResult.GetValue(saveThumbnailsOption));

            return 0;
        });

        return rootCommand.Parse(args).Invoke();
    }
}
