using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Steps of editing a text that can be undone and redone.
/// </summary>
internal sealed class PdfPanelTextHistory
{
    private const int MaximumStepCount = 100;

    private readonly List<PdfPanelTextState> _undoStates = [];
    private readonly Stack<PdfPanelTextState> _redoStates = [];
    private PdfPanelTextChange? _openChange;

    /// <summary>
    /// Whether there is a step to undo.
    /// </summary>
    public bool CanUndo => _undoStates.Count > 0;

    /// <summary>
    /// Whether there is an undone step to redo.
    /// </summary>
    public bool CanRedo => _redoStates.Count > 0;

    /// <summary>
    /// Adds a change to the last step when that is of the same kind and still open, or starts a new step.
    /// </summary>
    /// <param name="previousState">The state before the change.</param>
    /// <param name="change">The kind of the change.</param>
    /// <param name="startsStep">Whether the change starts a new step in any case.</param>
    public void Add(PdfPanelTextState previousState, PdfPanelTextChange change, bool startsStep)
    {
        _redoStates.Clear();

        if (startsStep || change != _openChange)
        {
            _undoStates.Add(previousState);
        }

        if (_undoStates.Count > MaximumStepCount)
        {
            _undoStates.RemoveAt(0);
        }

        _openChange = change;
    }

    /// <summary>
    /// Ends the last step: the next change starts a new one.
    /// </summary>
    public void EndStep() => _openChange = null;

    /// <summary>
    /// Takes back the last step, and returns the state before it.
    /// </summary>
    /// <param name="currentState">The state to return to with <see cref="Redo"/>.</param>
    public PdfPanelTextState Undo(PdfPanelTextState currentState)
    {
        PdfPanelTextState state = _undoStates[_undoStates.Count - 1];

        _undoStates.RemoveAt(_undoStates.Count - 1);
        _redoStates.Push(currentState);
        EndStep();

        return state;
    }

    /// <summary>
    /// Returns the state before the last <see cref="Undo"/>.
    /// </summary>
    /// <param name="currentState">The state to return to with <see cref="Undo"/>.</param>
    public PdfPanelTextState Redo(PdfPanelTextState currentState)
    {
        _undoStates.Add(currentState);
        EndStep();

        return _redoStates.Pop();
    }
}
