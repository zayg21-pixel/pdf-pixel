using PdfPixel.Color.Paint;
using System.Collections.Generic;

namespace PdfPixel.Commands;

/// <summary>
/// Gathers whether recorded commands paint with overprint; a tint in place of what it tints, soft masks excluded.
/// </summary>
internal sealed class PdfOverprintCollector
{
    private readonly HashSet<PdfCommandRecorder> _recorders = [];

    public bool UsesOverprint { get; private set; }

    public void AddRecording(DrawRecordingCommand recording)
    {
        if (recording.TintPaint == null)
        {
            AddRecorder(recording.Recorder);
        }
        else
        {
            AddPaint(recording.TintPaint);
        }
    }

    private void AddRecorder(PdfCommandRecorder? recorder)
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
            case DrawRecordingCommand recording:
            {
                AddRecording(recording);
                break;
            }
            case DrawAnnotationCommand annotation:
            {
                AddRecorder(annotation.Normal);
                AddRecorder(annotation.Rollover);
                AddRecorder(annotation.Down);
                break;
            }
            case DrawGroupCommand group:
            {
                AddPaint(group.Paint);
                AddSource(group.Source);
                break;
            }
            case DrawImageCommand image:
            {
                AddPaint(image.Paint);
                AddSource(image.Source);
                break;
            }
            case DrawPathCommand path:
            {
                AddPaint(path.Paint);
                AddSource(path.Source);
                break;
            }
            case DrawShapedTextCommand text:
            {
                AddPaint(text.Paint);
                AddSource(text.Source);
                break;
            }
            case DrawShadingCommand shading:
            {
                AddPaint(shading.Paint);
                break;
            }
        }
    }

    private void AddSource(PdfGroupSource? source)
    {
        if (source != null)
        {
            UsesOverprint |= source.UsesOverprint;
        }
    }

    private void AddPaint(PdfPaint? paint)
    {
        if (paint != null && paint.Style != PdfPaintStyle.Clip)
        {
            UsesOverprint |= paint.Overprint;
        }
    }
}
