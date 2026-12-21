using PdfPixel.Color.Paint;
using System.Collections.Generic;

namespace PdfPixel.Commands;

/// <summary>
/// Gathers whether recorded commands paint with overprint; the paint of an uncolored group in place of its commands,
/// soft masks excluded.
/// </summary>
internal sealed class PdfOverprintCollector
{
    private readonly HashSet<PdfCommandRecorder> _recorders = [];

    public bool UsesOverprint { get; private set; }

    public void AddRecording(PdfCommandRecorder? recorder)
    {
        if (recorder != null && _recorders.Add(recorder))
        {
            foreach (IPdfCommand command in recorder.Commands)
            {
                AddCommand(command);
            }
        }
    }

    private void AddCommand(IPdfCommand command)
    {
        switch (command)
        {
            case DrawGroupCommand group:
            {
                AddPaint(group.Paint);
                AddGroupContent(group.Recording, group.Group);
                break;
            }
            case DrawType3TextCommand type3Text:
            {
                AddPaint(type3Text.Paint);

                foreach (PdfType3Glyph glyph in type3Text.Glyphs)
                {
                    AddGroupContent(glyph.Recording, glyph.Group);
                }

                break;
            }
            case DrawAnnotationCommand annotation:
            {
                AddRecording(annotation.Normal);
                AddRecording(annotation.Rollover);
                AddRecording(annotation.Down);
                break;
            }
            case DrawPathCommand pathCommand:
            {
                AddPaint(pathCommand.Paint);
                AddPaint(pathCommand.StrokePaint);
                break;
            }
            case DrawShapedTextCommand textCommand:
            {
                AddPaint(textCommand.Paint);
                AddPaint(textCommand.StrokePaint);
                break;
            }
            case IPaintCommand paintCommand:
            {
                AddPaint(paintCommand.Paint);
                break;
            }
        }
    }

    private void AddGroupContent(PdfCommandRecorder recording, PdfGroup group)
    {
        if (!group.Uncolored)
        {
            AddRecording(recording);
        }
    }

    private void AddPaint(PdfPaint? paint)
    {
        if (paint != null && paint.Style != PdfPaintStyle.Clip)
        {
            UsesOverprint |= paint.Overprint;

            if (paint.PatternContent is PdfTilingPatternContent tilingContent)
            {
                AddGroupContent(tilingContent.Recording, tilingContent.Group);
            }
        }
    }
}
