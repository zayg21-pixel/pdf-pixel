using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Transparency;

namespace PdfPixel.Rendering;

/// <summary>
/// Passes the commands of a content stream on, holding back those of a text object under text knockout until it ends,
/// to begin it with the knockout group it is composited as (ISO 32000-2 9.3.8) when one of its elements would composite
/// differently in it: one that is not opaque with the Normal blend mode, or under a soft mask, overlapping an element
/// painted before it in the same text object.
/// </summary>
internal sealed class PdfTextObjectBuffer : IPdfCommandProcessor
{
    private readonly IPdfCommandProcessor _processor;
    private readonly PdfValueList<IPdfCommand> _commands = new();
    private readonly PdfValueList<TextObjectState> _savedStates = new();
    private readonly PdfValueList<PdfRectangle?> _elementBounds = new();
    private bool _isBuffering;
    private TextObjectState _state;
    private bool _needsGroup;

    /// <summary>
    /// Initializes the buffer passing commands on to <paramref name="processor"/>.
    /// </summary>
    public PdfTextObjectBuffer(IPdfCommandProcessor processor) => _processor = processor;

    /// <inheritdoc />
    public void Process(IPdfCommand command)
    {
        if (_isBuffering)
        {
            _commands.Add(command);
            Track(command);
        }
        else
        {
            _processor.Process(command);
        }
    }

    /// <summary>
    /// Begins a text object, passing on one left open; under text knockout its commands are held back until it ends.
    /// </summary>
    /// <param name="knockout">The text knockout parameter (TK) in effect.</param>
    /// <param name="hasSoftMask">Whether a soft mask is in effect.</param>
    public void BeginTextObject(bool knockout, bool hasSoftMask)
    {
        if (_isBuffering)
        {
            Flush();
        }

        if (knockout)
        {
            _isBuffering = true;
            _state = new TextObjectState(PdfMatrix.Identity, hasSoftMask);
        }
        else
        {
            _processor.Process(BeginTextObjectCommand.Instance);
        }
    }

    /// <summary>
    /// Ends the text object, passing on what was held back of it.
    /// </summary>
    public void EndTextObject()
    {
        if (_isBuffering)
        {
            Flush();
        }

        _processor.Process(EndTextObjectCommand.Instance);
    }

    /// <summary>
    /// Passes on what is held back of a text object the content stream left open.
    /// </summary>
    public void Finish()
    {
        if (_isBuffering)
        {
            Flush();
        }
    }

    /// <summary>
    /// Returns whether <paramref name="command"/> paints an element that is not opaque with the Normal blend mode, or
    /// whose content does.
    /// </summary>
    private static bool PaintsTransparently(IPdfCommand command)
    {
        switch (command)
        {
            case DrawType3TextCommand type3Text:
            {
                if (IsTransparent(type3Text.Paint))
                {
                    return true;
                }

                foreach (PdfType3Glyph glyph in type3Text.Glyphs)
                {
                    if (PaintsTransparently(glyph.Recording))
                    {
                        return true;
                    }
                }

                return false;
            }
            case DrawGroupCommand group:
            {
                return IsTransparent(group.Paint)
                    || (group.Group.TransparencyGroup == null && PaintsTransparently(group.Recording));
            }
            case DrawShapedTextCommand text:
            {
                return IsTransparent(text.Paint)
                    || IsTransparent(text.StrokePaint);
            }
            case DrawPathCommand path:
            {
                return IsTransparent(path.Paint)
                    || IsTransparent(path.StrokePaint);
            }
            case IPaintCommand paintCommand:
            {
                return IsTransparent(paintCommand.Paint);
            }
            default:
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Returns whether a command of <paramref name="recording"/> sets a soft mask or paints transparently.
    /// </summary>
    private static bool PaintsTransparently(PdfCommandRecorder recording)
    {
        foreach (IPdfCommand command in recording.Commands)
        {
            if (command.Kind == PdfCommandKind.SetSoftMask || PaintsTransparently(command))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="paint"/> paints with an alpha below 1 or a blend mode other than Normal.
    /// </summary>
    private static bool IsTransparent(PdfPaint? paint)
    {
        return paint != null
            && paint.Style != PdfPaintStyle.Clip
            && !paint.IsOpaqueNormal;
    }

    /// <summary>
    /// Follows the state of the held-back text object through <paramref name="command"/> and records the element it
    /// paints.
    /// </summary>
    private void Track(IPdfCommand command)
    {
        switch (command.Kind)
        {
            case PdfCommandKind.SaveState:
            {
                _savedStates.Add(_state);
                break;
            }
            case PdfCommandKind.RestoreState:
            {
                if (_savedStates.Count > 0)
                {
                    _state = _savedStates.RemoveLast(1)[0];
                }

                break;
            }
            case PdfCommandKind.ConcatMatrix:
            {
                _state = new TextObjectState(_state.Matrix.PreConcat(((ConcatMatrixCommand)command).Matrix), _state.HasSoftMask);
                break;
            }
            case PdfCommandKind.SetSoftMask:
            {
                _state = new TextObjectState(_state.Matrix, hasSoftMask: true);
                break;
            }
            case PdfCommandKind.ClearSoftMask:
            {
                _state = new TextObjectState(_state.Matrix, hasSoftMask: false);
                break;
            }
            default:
            {
                if (command is IPaintCommand paintCommand
                    && paintCommand.Paint?.Style != PdfPaintStyle.Clip
                    && paintCommand.Bounds?.IsEmpty != true)
                {
                    AddElement(command, paintCommand.Bounds);
                }

                break;
            }
        }
    }

    /// <summary>
    /// Records the element <paramref name="command"/> paints within <paramref name="commandBounds"/>, noting that the
    /// text object needs its knockout group when the element composites differently in it.
    /// </summary>
    private void AddElement(IPdfCommand command, PdfRectangle? commandBounds)
    {
        PdfRectangle? bounds = null;

        if (commandBounds != null)
        {
            bounds = _state.Matrix.MapRect(commandBounds.Value);
        }

        if (!_needsGroup
            && (_state.HasSoftMask || PaintsTransparently(command))
            && OverlapsEarlierElement(bounds))
        {
            _needsGroup = true;
        }

        _elementBounds.Add(bounds);
    }

    /// <summary>
    /// Returns whether an element within <paramref name="bounds"/>, <see langword="null"/> when not bounded, overlaps
    /// one recorded before it.
    /// </summary>
    private bool OverlapsEarlierElement(PdfRectangle? bounds)
    {
        foreach (PdfRectangle? earlierBounds in _elementBounds.Items)
        {
            if (bounds == null
                || earlierBounds == null
                || PdfRectangle.IntersectsWith(bounds.Value, earlierBounds.Value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the area the elements of the text object paint, <see langword="null"/> when one is not bounded.
    /// </summary>
    private PdfRectangle? GetBounds()
    {
        PdfRectangle bounds = PdfRectangle.Empty;
        var hasBounds = false;

        foreach (PdfRectangle? elementBounds in _elementBounds.Items)
        {
            if (elementBounds == null)
            {
                return null;
            }

            if (hasBounds)
            {
                bounds = PdfRectangle.Union(bounds, elementBounds.Value);
            }
            else
            {
                bounds = elementBounds.Value;
                hasBounds = true;
            }
        }

        return bounds;
    }

    /// <summary>
    /// Passes on the beginning of the held-back text object, with its knockout group when it needs one, then its
    /// commands, and stops holding back.
    /// </summary>
    private void Flush()
    {
        if (_needsGroup)
        {
            _processor.Process(new BeginTextObjectCommand(new PdfTextKnockoutGroup(GetBounds())));
        }
        else
        {
            _processor.Process(BeginTextObjectCommand.Instance);
        }

        foreach (IPdfCommand command in _commands.Items)
        {
            _processor.Process(command);
        }

        _isBuffering = false;
        _needsGroup = false;
        _commands.Clear();
        _savedStates.Clear();
        _elementBounds.Clear();
    }

    /// <summary>
    /// The state of a held-back text object: the matrix from the space its commands are in to the one it began in,
    /// and whether a soft mask is in effect.
    /// </summary>
    private readonly struct TextObjectState
    {
        public TextObjectState(in PdfMatrix matrix, bool hasSoftMask)
        {
            Matrix = matrix;
            HasSoftMask = hasSoftMask;
        }

        public PdfMatrix Matrix { get; }

        public bool HasSoftMask { get; }
    }
}
