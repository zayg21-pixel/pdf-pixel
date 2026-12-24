using System.Collections.Generic;

namespace PdfPixel.PostScript.Graphics;

/// <summary>
/// The current graphics state and the saved ones below it.
/// </summary>
internal sealed class PostScriptGraphicsStateStack
{
    // The oldest state first.
    private readonly List<PostScriptGraphicsState> _savedStates = [];

    // Numbers of saved states below each state a save operator has saved, the oldest one first.
    private readonly List<int> _snapshots = [];

    /// <summary>
    /// Gets the current graphics state.
    /// </summary>
    public PostScriptGraphicsState Current { get; private set; } = new();

    /// <summary>
    /// Saves a copy of the current state, as the gsave operator does.
    /// </summary>
    public void Save() => _savedStates.Add(Current.Copy());

    /// <summary>
    /// Brings back the last saved state, as the grestore operator does.
    /// A state saved by a save operator stays on the stack. Does nothing when there is no saved state.
    /// </summary>
    public void Restore()
    {
        if (_savedStates.Count > 0)
        {
            RestoreState(_savedStates.Count - 1);
        }
    }

    /// <summary>
    /// Brings back the state the last save operator has saved, or the oldest one when there is none,
    /// as the grestoreall operator does. Does nothing when there is no saved state.
    /// </summary>
    public void RestoreAll()
    {
        if (_savedStates.Count > 0)
        {
            RestoreState((_snapshots.Count > 0) ? _snapshots[_snapshots.Count - 1] : 0);
        }
    }

    /// <summary>
    /// Saves a copy of the current state for a save operator.
    /// </summary>
    public void SaveSnapshot()
    {
        _snapshots.Add(_savedStates.Count);
        Save();
    }

    /// <summary>
    /// Brings back the state of a save operator and removes it, together with all newer ones.
    /// </summary>
    /// <param name="snapshotIndex">Number of older save operators that are not restored.</param>
    public void RestoreSnapshot(int snapshotIndex)
    {
        int stateIndex = _snapshots[snapshotIndex];
        _snapshots.RemoveRange(snapshotIndex, _snapshots.Count - snapshotIndex);
        RestoreState(stateIndex);
    }

    private void RestoreState(int index)
    {
        bool isSnapshot = _snapshots.Count > 0 && _snapshots[_snapshots.Count - 1] == index;
        int keptCount = isSnapshot ? index + 1 : index;

        Current = _savedStates[index].Copy();
        _savedStates.RemoveRange(keptCount, _savedStates.Count - keptCount);
    }
}
