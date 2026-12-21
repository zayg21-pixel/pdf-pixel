using PdfPixel.Commands;
using PdfPixel.OptionalContent;
using PdfPixel.Tagging;
using System;
using System.Collections.Generic;

namespace PdfPixel.Content;

/// <summary>
/// Tracks scopes during command execution and evaluates whether content should be rendered based on optional
/// content group visibility, and whether it belongs to the content tree.
/// Both are recalculated on push/pop and cached for fast per-command checks.
/// </summary>
public sealed class PdfContentScopeState
{
    private readonly PdfOptionalContentStates _groupStates;
    private readonly Stack<PdfScope> _stack = [];
    private bool _isContentVisible = true;
    private bool _addsToContentTree = true;

    /// <summary>
    /// Initializes a new <see cref="PdfContentScopeState"/> with the ON/OFF states of the optional content groups that
    /// take part in visibility; groups not listed have no effect.
    /// </summary>
    public PdfContentScopeState(PdfOptionalContentStates groupStates) => _groupStates = groupStates;

    /// <summary>
    /// Whether content at the current scope should be rendered.
    /// Recalculated when the stack changes.
    /// </summary>
    public bool IsContentVisible => _isContentVisible;

    /// <summary>
    /// Whether content at the current scope belongs to the content tree: not inside a Type 3 glyph description, a soft
    /// mask or a tiling pattern cell, which only paint the content they belong to.
    /// Recalculated when the stack changes.
    /// </summary>
    public bool AddsToContentTree => _addsToContentTree;

    /// <summary>
    /// The open scopes, the innermost first.
    /// </summary>
    public IReadOnlyCollection<PdfScope> Scopes => _stack;

    /// <summary>
    /// Clears the open scopes.
    /// </summary>
    public void Reset()
    {
        _stack.Clear();
        _isContentVisible = true;
        _addsToContentTree = true;
    }

    /// <summary>
    /// Pushes a scope and recalculates visibility and whether content belongs to the content tree.
    /// </summary>
    public void Push(PdfScope scope)
    {
        if (scope == null)
        {
            throw new ArgumentNullException(nameof(scope));
        }

        _stack.Push(scope);
        RecalculateStates();
    }

    /// <summary>
    /// Pops the most recent scope and recalculates visibility and whether content belongs to the content tree; returns
    /// the scope, or <see langword="null"/> when none is open.
    /// </summary>
    public PdfScope? Pop()
    {
        if (_stack.Count == 0)
        {
            return null;
        }

        PdfScope scope = _stack.Pop();
        RecalculateStates();

        return scope;
    }

    /// <summary>
    /// Returns true if the given command should be executed.
    /// Begin/end scope commands always execute to maintain stack balance.
    /// </summary>
    public bool ShouldExecute(IPdfCommand command)
    {
        if (command is BeginScopeCommand || command is EndScopeCommand)
        {
            return true;
        }

        return _isContentVisible;
    }

    private void RecalculateStates()
    {
        _isContentVisible = true;
        _addsToContentTree = true;

        foreach (PdfScope scope in _stack)
        {
            if (scope is PdfContentScope contentScope
                && contentScope.OptionalContent != null
                && !_groupStates.IsVisible(contentScope.OptionalContent))
            {
                _isContentVisible = false;
            }

            if (scope is PdfContentStreamScope contentStreamScope && PaintsOwningContent(contentStreamScope.StreamType))
            {
                _addsToContentTree = false;
            }
        }
    }

    /// <summary>
    /// Returns whether a content stream of <paramref name="streamType"/> only paints the content it belongs to.
    /// </summary>
    private static bool PaintsOwningContent(PdfContentStreamType streamType)
    {
        switch (streamType)
        {
            case PdfContentStreamType.Form:
            {
                return false;
            }
            case PdfContentStreamType.Type3Glyph:
            case PdfContentStreamType.SoftMask:
            case PdfContentStreamType.Pattern:
            {
                return true;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(streamType), streamType, "Unknown content stream type.");
            }
        }
    }
}
