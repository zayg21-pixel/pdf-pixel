using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Snap.Transparency;
using PdfPixel.Tagging;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <inheritdoc />
    public void Process(IPdfCommand command)
    {
        if (command == null)
        {
            throw new ArgumentNullException(nameof(command));
        }

        _executionContext.ExecutionObserver.Notify();

        ExecuteCommand(command);
    }

    private void ExecuteCommand(IPdfCommand command)
    {
        if (!_executionContext.ContentScopes.ShouldExecute(command))
        {
            return;
        }

        try
        {
            ProcessInternal(command);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // Do not catch general exception types
        catch (Exception exception)
#pragma warning restore CA1031 // Do not catch general exception types
        {
            _logger.LogWarning(exception, "Command {CommandType} failed during execution.", command.GetType().Name);
        }
    }

    private void ProcessInternal(IPdfCommand command)
    {
        switch (command.Kind)
        {
            case PdfCommandKind.BeginScope:
            {
                PdfScope scope = ((BeginScopeCommand)command).Scope;
                _executionContext.ContentScopes.Push(scope);

                if (_executionContext.ContentScopes.AddsToContentTree && _executionContext.ContentScopes.IsContentVisible)
                {
                    _executionContext.ContentTree.OpenNode(scope);
                }

                break;
            }
            case PdfCommandKind.BeginTextObject:
            {
                BeginTextObject(((BeginTextObjectCommand)command).Knockout);
                break;
            }
            case PdfCommandKind.ClearSoftMask:
            {
                _state.SetSoftMask(null);
                break;
            }
            case PdfCommandKind.ConcatMatrix:
            {
                Concat(((ConcatMatrixCommand)command).Matrix);
                break;
            }
            case PdfCommandKind.Content:
            {
                if (_executionContext.ContentScopes.AddsToContentTree)
                {
                    _executionContext.ContentTree.AddContent((IPdfContentCommand)command, _state.DeviceMatrix);
                }

                break;
            }
            case PdfCommandKind.DrawGroup:
            {
                var groupCommand = (DrawGroupCommand)command;
                DrawGroup(groupCommand, ApplyGroupPaint(groupCommand.Paint));
                break;
            }
            case PdfCommandKind.DrawType3Text:
            {
                DrawType3Text((DrawType3TextCommand)command);
                break;
            }
            case PdfCommandKind.DrawImage:
            {
                var imageCommand = (DrawImageCommand)command;
                DrawImage(imageCommand.Image, ApplyGroupPaint(imageCommand.Paint));
                break;
            }
            case PdfCommandKind.DrawPath:
            {
                var pathCommand = (DrawPathCommand)command;
                PdfPaint paint = ApplyGroupPaint(pathCommand.Paint);

                if (pathCommand.StrokePaint == null)
                {
                    DrawPath(pathCommand.Path, paint, pathCommand.Bounds);
                }
                else
                {
                    SnapPathElement element = new(pathCommand.Path, pathCommand.Bounds);
                    DrawFillAndStroke(element, paint, ApplyGroupPaint(pathCommand.StrokePaint));
                }

                break;
            }
            case PdfCommandKind.DrawShading:
            {
                var shadingCommand = (DrawShadingCommand)command;
                DrawShading(shadingCommand, ApplyGroupPaint(shadingCommand.Paint));
                break;
            }
            case PdfCommandKind.DrawAnnotation:
            {
                ExecuteDrawAnnotation((DrawAnnotationCommand)command);
                break;
            }
            case PdfCommandKind.DrawShapedText:
            {
                var textCommand = (DrawShapedTextCommand)command;
                PdfPaint paint = ApplyGroupPaint(textCommand.Paint);

                if (textCommand.StrokePaint == null)
                {
                    DrawText(textCommand.ShapingResult, textCommand.Matrix, paint, textCommand.Bounds);
                }
                else
                {
                    SnapTextElement element = new(textCommand.ShapingResult, textCommand.Matrix, textCommand.Bounds);
                    DrawFillAndStroke(element, paint, ApplyGroupPaint(textCommand.StrokePaint));
                }

                break;
            }
            case PdfCommandKind.EndScope:
            {
                PdfScope? scope = _executionContext.ContentScopes.Pop();

                if (scope != null)
                {
                    _executionContext.ContentTree.CloseNode(scope);
                }

                break;
            }
            case PdfCommandKind.EndTextObject:
            {
                CloseTextObject();
                break;
            }
            case PdfCommandKind.RestoreState:
            {
                Restore();
                break;
            }
            case PdfCommandKind.SaveState:
            {
                Save();
                break;
            }
            case PdfCommandKind.SetSoftMask:
            {
                SetSoftMask(((SetSoftMaskCommand)command).Mask);
                break;
            }
            default:
            {
                ReportUnsupported(command.Kind);
                break;
            }
        }
    }

    /// <summary>
    /// Returns <paramref name="paint"/> with the group paint in effect applied: its alpha multiplied by the group's, its
    /// blend mode the group's when Normal.
    /// </summary>
    private PdfPaint ApplyGroupPaint(PdfPaint paint)
    {
        PdfPaint? groupPaint = _state.GroupPaint;

        if (groupPaint == null || (groupPaint.Alpha == 1 && SnapBlendFunctions.IsNormal(groupPaint.BlendMode)))
        {
            return paint;
        }
        else
        {
            PdfBlendMode blendMode = (SnapBlendFunctions.IsNormal(paint.BlendMode)) ? groupPaint.BlendMode : paint.BlendMode;

            return paint.WithAlpha(paint.Alpha * groupPaint.Alpha).WithBlendMode(blendMode);
        }
    }

    private void ReportUnsupported(PdfCommandKind kind)
    {
        if (_reportedUnsupportedKinds.Add(kind))
        {
            _logger.LogWarning("Snap does not draw {CommandKind} commands yet; they are skipped.", kind);
        }
    }

    private void RestoreTo(int saveCount)
    {
        while (_savedStates.Count > saveCount)
        {
            Restore();
        }
    }

    /// <summary>
    /// Replays the content of <paramref name="host"/>: its recording under its group's matrix concatenated to
    /// <paramref name="placement"/>, its content space the base of the patterns it paints with, device colors
    /// interpreted in its default color spaces, then the root mapping, its colors replaced by
    /// <paramref name="tintPaint"/>'s when it has one.
    /// </summary>
    private void ReplayHost(IPdfGroupContent host, in PdfMatrix placement, PdfPaint? tintPaint)
    {
        int savesAfterOwnSave = BeginHost(host.Group, placement, tintPaint);

        ReplayCommands(host.Recording, savesAfterOwnSave);

        EndDrawRecording(savesAfterOwnSave);
    }

    /// <summary>
    /// Saves the state and enters the content space of <paramref name="group"/>, placed by <paramref name="placement"/>,
    /// returning the save count its content starts at.
    /// </summary>
    private int BeginHost(PdfGroup group, in PdfMatrix placement, PdfPaint? tintPaint)
    {
        Save();

        _state.DeviceMatrix = placement.PreConcat(group.Matrix);
        EnterHost(group, tintPaint);

        return _savedStates.Count;
    }

    /// <summary>
    /// Makes the current device matrix the base of the patterns the host of <paramref name="group"/> paints with and
    /// interprets device colors in its default color spaces, then the root mapping, its colors replaced by
    /// <paramref name="tintPaint"/>'s when it has one. An uncolored host paints only in the tint, so the base stays the
    /// one of the host the tint comes from.
    /// </summary>
    private void EnterHost(PdfGroup group, PdfPaint? tintPaint)
    {
        if (!group.Uncolored)
        {
            _state.PatternBase = _state.DeviceMatrix;
        }

        _state.TintPaint = tintPaint;
        _state.DeviceColorMapping = GetHostMapping(group);
    }

    /// <summary>
    /// Returns the color spaces device colors in the host of <paramref name="group"/> are interpreted in: its default
    /// color spaces, then the root mapping.
    /// </summary>
    private PdfDeviceColorMapping GetHostMapping(PdfGroup group)
    {
        PdfDeviceColorMapping hostMapping = PdfDeviceColorMapping.None;

        if (group.Resources != null)
        {
            hostMapping = group.Resources.DeviceColorMapping;
        }

        return PdfDeviceColorMapping.Resolve(hostMapping, _executionContext.Parameters.DeviceColorMapping);
    }

    /// <summary>
    /// Replays the appearance of the annotation's visual state in the execution context's annotation states, under the
    /// state's matrix, unless the state hides it.
    /// </summary>
    private void ExecuteDrawAnnotation(DrawAnnotationCommand command)
    {
        PdfAnnotationState state = _executionContext.AnnotationStates.GetState(command.Annotation);

        if (state.IsHidden)
        {
            return;
        }

        PdfCommandRecorder? recording = command.GetRecording(state.VisualState);

        if (recording == null)
        {
            return;
        }

        Save();
        Concat(state.Matrix);
        _state.PatternBase = _state.DeviceMatrix;
        int savesAfterOwnSave = _savedStates.Count;

        ReplayCommands(recording, savesAfterOwnSave);

        EndDrawRecording(savesAfterOwnSave);
    }

    /// <summary>
    /// Replays the commands of <paramref name="recorder"/>; when the replay is cancelled, drops the text object the
    /// recording opened after <paramref name="savesAfterOwnSave"/> saves before passing the cancellation on.
    /// </summary>
    private void ReplayCommands(PdfCommandRecorder recorder, int savesAfterOwnSave)
    {
        try
        {
            foreach (IPdfCommand recordedCommand in recorder.Commands)
            {
                ExecuteCommand(recordedCommand);

                _executionContext.ExecutionObserver.Notify();
            }
        }
        catch (OperationCanceledException)
        {
            DiscardTextObject(savesAfterOwnSave);
            throw;
        }
    }

    /// <summary>
    /// Closes a text object the recording left open and restores to before the recording's own save.
    /// </summary>
    private void EndDrawRecording(int savesAfterOwnSave)
    {
        if (_textObject != null && _textObject.SaveCount >= savesAfterOwnSave)
        {
            CloseTextObject();
        }

        RestoreTo(savesAfterOwnSave);
        Restore();
    }
}
