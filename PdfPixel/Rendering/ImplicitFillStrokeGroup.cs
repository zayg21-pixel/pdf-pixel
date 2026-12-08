using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Transparency;

namespace PdfPixel.Rendering;

/// <summary>
/// The implicit group of a combined fill and stroke (ISO 32000-2 11.7.4.4): fill and stroke are drawn into
/// <see cref="Target"/> between <see cref="Begin"/> and <see cref="End"/>, with the paints of the graphics state as
/// they stand in between.
/// </summary>
internal sealed class ImplicitFillStrokeGroup
{
    private static readonly PdfTransparencyGroupContext KnockoutGroup = new(null, isolated: false, knockout: true);
    private static readonly PdfTransparencyGroupContext OverprintGroup = new(null, isolated: false, knockout: false);
    private static readonly PdfPaint KnockoutGroupPaint = new(PdfPaintStyle.Fill);

    private readonly IPdfCommandProcessor _processor;
    private readonly PdfGraphicsState _state;
    private readonly PdfCommandRecorder? _recorder;
    private readonly bool _overprints;
    private readonly PdfPaint _fillPaint;
    private readonly PdfPaint _strokePaint;

    private ImplicitFillStrokeGroup(IPdfCommandProcessor processor, PdfGraphicsState state, PdfCommandRecorder? recorder, bool overprints)
    {
        _processor = processor;
        _state = state;
        _recorder = recorder;
        _overprints = overprints;
        _fillPaint = state.FillPaint;
        _strokePaint = state.StrokePaint;

        if (recorder == null)
        {
            Target = processor;
        }
        else
        {
            Target = recorder;
        }
    }

    /// <summary>
    /// Gets the processor fill and stroke are drawn into: the group's recording, or the processor itself when drawing
    /// them there gives the group's result.
    /// </summary>
    public IPdfCommandProcessor Target { get; }

    /// <summary>
    /// Opens the group for the fill and stroke of <paramref name="state"/>. Under overprint for both, with equal alphas,
    /// it is a non-isolated, non-knockout group the fill and stroke paint with alpha 1 and the Normal blend mode, drawn
    /// directly when it composites with alpha 1, Normal and no soft mask; otherwise it is a non-isolated knockout group
    /// holding the soft mask, drawn directly when an opaque stroke with Normal and no soft mask replaces the fill.
    /// </summary>
    public static ImplicitFillStrokeGroup Begin(IPdfCommandProcessor processor, PdfGraphicsState state)
    {
        PdfPaint fillPaint = state.FillPaint;
        PdfPaint strokePaint = state.StrokePaint;

        if (fillPaint.Overprint && strokePaint.Overprint && fillPaint.Alpha == strokePaint.Alpha)
        {
            if (state.SoftMask == null && fillPaint.Alpha == 1 && IsNormal(fillPaint.BlendMode))
            {
                return new ImplicitFillStrokeGroup(processor, state, recorder: null, overprints: true);
            }
            else
            {
                state.FillPaint = fillPaint.WithAlpha(1).WithBlendMode(PdfBlendMode.Normal);
                state.StrokePaint = strokePaint.WithAlpha(1).WithBlendMode(PdfBlendMode.Normal);

                return new ImplicitFillStrokeGroup(processor, state, new PdfCommandRecorder(), overprints: true);
            }
        }
        else if (state.SoftMask == null
            && strokePaint.Alpha == 1
            && IsNormal(strokePaint.BlendMode)
            && !strokePaint.Overprint
            && !strokePaint.IsPattern)
        {
            return new ImplicitFillStrokeGroup(processor, state, recorder: null, overprints: false);
        }
        else
        {
            PdfCommandRecorder recorder = new();

            if (state.SoftMask != null)
            {
                recorder.Process(new SetSoftMaskCommand(state.SoftMask));
            }

            return new ImplicitFillStrokeGroup(processor, state, recorder, overprints: false);
        }
    }

    /// <summary>
    /// Restores the paints of the graphics state and paints the recorded group: with the fill's alpha and blend mode
    /// under overprint, otherwise with Normal, alpha 1 and no soft mask.
    /// </summary>
    public void End()
    {
        _state.FillPaint = _fillPaint;
        _state.StrokePaint = _strokePaint;

        if (_recorder == null)
        {
            // Fill and stroke were drawn directly.
        }
        else if (_overprints)
        {
            PdfGroupSource source = new(new DrawRecordingCommand(_recorder), OverprintGroup, null, null, []);
            _processor.Process(new DrawGroupCommand(source, _fillPaint));
        }
        else
        {
            PdfGroupSource source = new(new DrawRecordingCommand(_recorder), KnockoutGroup, null, null, []);
            DrawGroupCommand command = new(source, KnockoutGroupPaint);

            if (_state.SoftMask != null)
            {
                _processor.Process(SaveStateCommand.Instance);
                _processor.Process(ClearSoftMaskCommand.Instance);
                _processor.Process(command);
                _processor.Process(RestoreStateCommand.Instance);
            }
            else
            {
                _processor.Process(command);
            }
        }
    }

    private static bool IsNormal(PdfBlendMode blendMode)
    {
        return blendMode == PdfBlendMode.Normal
            || blendMode == PdfBlendMode.Compatible;
    }
}
