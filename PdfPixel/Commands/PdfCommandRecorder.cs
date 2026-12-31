using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace PdfPixel.Commands;

/// <summary>
/// Records commands for later replay instead of executing them immediately.
/// </summary>
public sealed class PdfCommandRecorder : IPdfCommandProcessor
{
    private readonly List<IPdfCommand> _commands = [];
    private readonly Stack<PdfMatrix> _savedMatrices = [];
    private PdfMatrix _matrix = PdfMatrix.Identity;
    private PdfRectangle? _paintedBounds;
    private bool _isUnbounded;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Process(IPdfCommand command)
    {
        if (command == null)
        {
            throw new ArgumentNullException(nameof(command));
        }

        _commands.Add(command);
        Features |= GetFeatures(command);
        TrackBounds(command);
    }

    /// <summary>
    /// Gets the list of recorded commands.
    /// </summary>
    public IReadOnlyList<IPdfCommand> Commands => _commands;

    /// <summary>
    /// Gets what the recorded commands paint with.
    /// </summary>
    public PdfRecordingFeatures Features { get; private set; }

    /// <summary>
    /// Gets the area the recorded commands paint, in the space they are recorded in: the union of the area of every
    /// paint command and nested recording, each mapped through the matrix in effect where it is recorded.
    /// <see cref="PdfRectangle.Empty"/> when nothing is painted, <see langword="null"/> when a command is not bounded.
    /// </summary>
    public PdfRectangle? Bounds
    {
        get
        {
            if (_isUnbounded)
            {
                return null;
            }
            else if (_paintedBounds != null)
            {
                return _paintedBounds;
            }
            else
            {
                return PdfRectangle.Empty;
            }
        }
    }

    /// <summary>
    /// Returns the only elementary object the recorded commands paint (ISO 32000-2 11.4.4), nested recordings included,
    /// or <see langword="null"/> when they paint none or several.
    /// </summary>
    public IPaintCommand? GetSingleElement()
    {
        List<IPdfCommand> paintingCommands = GetPaintingCommands().Take(2).ToList();

        if (paintingCommands.Count == 1
            && paintingCommands[0].Kind != PdfCommandKind.DrawShapedText
            && paintingCommands[0].Kind != PdfCommandKind.DrawType3Text
            && paintingCommands[0] is IPaintCommand element)
        {
            return element;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Replays all recorded commands by submitting each one to <paramref name="processor"/>.
    /// Marked-content visibility and error handling are the responsibility of <paramref name="processor"/>'s
    /// own <see cref="IPdfCommandProcessor.Process"/>.
    /// </summary>
    /// <param name="processor">Processor each recorded command is submitted to.</param>
    public void Replay(IPdfCommandProcessor processor)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        foreach (IPdfCommand command in _commands)
        {
            processor.Process(command);
        }
    }

    /// <summary>
    /// Follows the matrix in effect through <paramref name="command"/> and adds the area it paints, mapped through that
    /// matrix, to the painted bounds; an annotation or an unbounded paint command leaves the recording unbounded.
    /// </summary>
    private void TrackBounds(IPdfCommand command)
    {
        switch (command.Kind)
        {
            case PdfCommandKind.SaveState:
            {
                _savedMatrices.Push(_matrix);
                break;
            }
            case PdfCommandKind.RestoreState:
            {
                if (_savedMatrices.Count > 0)
                {
                    _matrix = _savedMatrices.Pop();
                }

                break;
            }
            case PdfCommandKind.ConcatMatrix:
            {
                _matrix = _matrix.PreConcat(((ConcatMatrixCommand)command).Matrix);
                break;
            }
            case PdfCommandKind.DrawAnnotation:
            {
                _isUnbounded = true;
                break;
            }
            default:
            {
                if (command is IPaintCommand paintCommand && paintCommand.Paint?.Style != PdfPaintStyle.Clip)
                {
                    AddPaintedBounds(paintCommand.Bounds);
                }

                break;
            }
        }
    }

    /// <summary>
    /// Adds <paramref name="commandBounds"/>, mapped through the matrix in effect, to the painted bounds; leaves the
    /// recording unbounded when it is <see langword="null"/>.
    /// </summary>
    private void AddPaintedBounds(PdfRectangle? commandBounds)
    {
        if (commandBounds == null)
        {
            _isUnbounded = true;
        }
        else if (!_isUnbounded)
        {
            PdfRectangle mappedBounds = _matrix.MapRect(commandBounds.Value);

            if (_paintedBounds == null)
            {
                _paintedBounds = mappedBounds;
            }
            else
            {
                _paintedBounds = PdfRectangle.Union(_paintedBounds.Value, mappedBounds);
            }
        }
    }

    /// <summary>
    /// Returns the recorded commands that paint, those of nested groups without a transparency group in their place:
    /// paint commands other than clips, and annotations.
    /// </summary>
    private IEnumerable<IPdfCommand> GetPaintingCommands()
    {
        foreach (IPdfCommand command in _commands)
        {
            if (command is DrawGroupCommand { Group.TransparencyGroup: null } groupCommand)
            {
                foreach (IPdfCommand nestedCommand in groupCommand.Recording.GetPaintingCommands())
                {
                    yield return nestedCommand;
                }
            }
            else if (command.Kind == PdfCommandKind.DrawAnnotation
                || (command is IPaintCommand paintCommand && paintCommand.Paint?.Style != PdfPaintStyle.Clip))
            {
                yield return command;
            }
        }
    }

    /// <summary>
    /// Returns what <paramref name="command"/> paints with, the features of the recordings it holds included as its
    /// kind passes them on.
    /// </summary>
    public static PdfRecordingFeatures GetFeatures(IPdfCommand command)
    {
        switch (command)
        {
            case SetSoftMaskCommand:
            {
                return PdfRecordingFeatures.Transparency;
            }
            case DrawGroupCommand group:
            {
                return GetPaintFeatures(group.Paint)
                    | GetContentFeatures(group.Recording, group.Group, passesTransparency: group.Group.TransparencyGroup == null)
                    | (group.Recording.Features & PdfRecordingFeatures.Text);
            }
            case DrawType3TextCommand type3Text:
            {
                PdfRecordingFeatures features = PdfRecordingFeatures.Text | GetPaintFeatures(type3Text.Paint);

                foreach (PdfType3Glyph glyph in type3Text.Glyphs)
                {
                    features |= GetContentFeatures(glyph.Recording, glyph.Group, passesTransparency: true);
                }

                return features;
            }
            case DrawAnnotationCommand annotation:
            {
                return GetAppearanceFeatures(annotation.Recordings.Normal)
                    | GetAppearanceFeatures(annotation.Recordings.Rollover)
                    | GetAppearanceFeatures(annotation.Recordings.Down);
            }
            case DrawPathCommand path:
            {
                return GetPaintFeatures(path.Paint)
                    | GetPaintFeatures(path.StrokePaint);
            }
            case DrawShapedTextCommand text:
            {
                return PdfRecordingFeatures.Text
                    | GetPaintFeatures(text.Paint)
                    | GetPaintFeatures(text.StrokePaint);
            }
            case IPaintCommand paintCommand:
            {
                return GetPaintFeatures(paintCommand.Paint);
            }
            default:
            {
                return PdfRecordingFeatures.None;
            }
        }
    }

    /// <summary>
    /// Returns what <paramref name="paint"/> paints with, the cell of its tiling pattern included as a group without a
    /// transparency group; nothing for a clip.
    /// </summary>
    private static PdfRecordingFeatures GetPaintFeatures(PdfPaint? paint)
    {
        var features = PdfRecordingFeatures.None;

        if (paint != null && paint.Style != PdfPaintStyle.Clip)
        {
            if (paint.Overprint)
            {
                features |= PdfRecordingFeatures.Overprint;
            }

            if (!paint.BlendMode.IsNormal())
            {
                features |= PdfRecordingFeatures.NonNormalBlendMode;
            }

            if (!paint.IsOpaqueNormal)
            {
                features |= PdfRecordingFeatures.Transparency;
            }

            if (paint.Pattern is PdfTilingPattern tilingPattern)
            {
                features |= GetContentFeatures(tilingPattern.Recording, tilingPattern.Group, passesTransparency: false);
            }
        }

        return features;
    }

    /// <summary>
    /// Returns the features of the content of a group, a Type 3 glyph or a tiling pattern cell that its host takes on:
    /// its blend modes, its overprint unless the group is uncolored, its transparency when
    /// <paramref name="passesTransparency"/>.
    /// </summary>
    private static PdfRecordingFeatures GetContentFeatures(PdfCommandRecorder recording, PdfGroup group, bool passesTransparency)
    {
        var passed = PdfRecordingFeatures.NonNormalBlendMode;

        if (!group.Uncolored)
        {
            passed |= PdfRecordingFeatures.Overprint;
        }

        if (passesTransparency)
        {
            passed |= PdfRecordingFeatures.Transparency;
        }

        return recording.Features & passed;
    }

    /// <summary>
    /// Returns the features of an annotation appearance that the recording drawing it takes on: its overprint and blend
    /// modes.
    /// </summary>
    private static PdfRecordingFeatures GetAppearanceFeatures(PdfCommandRecorder? recording)
    {
        if (recording != null)
        {
            return recording.Features & (PdfRecordingFeatures.Overprint | PdfRecordingFeatures.NonNormalBlendMode);
        }
        else
        {
            return PdfRecordingFeatures.None;
        }
    }
}
