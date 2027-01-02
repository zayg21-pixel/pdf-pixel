using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the field of a focused widget and draws it in place of the annotation. What the user changes stays in the editor
/// until <see cref="Commit"/>. Points and distances are in <see cref="Space"/>.
/// </summary>
internal abstract class PdfPanelFieldEditor
{
    /// <summary>
    /// Initializes an editor of the field of <paramref name="widget"/>.
    /// </summary>
    protected PdfPanelFieldEditor(PdfPanelContext context, PdfAnnotationPopup widget)
    {
        Context = context;
        Widget = widget;
        Space = new PdfPanelFieldSpace(context, widget);
    }

    /// <summary>
    /// Raised when <see cref="Commit"/> wrote to the field.
    /// </summary>
    public event EventHandler? Committed;

    /// <summary>
    /// Whether the editor changed since it was last drawn.
    /// </summary>
    public bool IsChanged { get; set; } = true;

    /// <summary>
    /// Whether the application changed the field since the editor last read or wrote it.
    /// </summary>
    public virtual bool IsFieldChanged => false;

    /// <summary>
    /// Space the editor is drawn in and takes input in.
    /// </summary>
    public PdfPanelFieldSpace Space { get; }

    /// <summary>
    /// Area of the editor outside of the widget, or <see langword="null"/> when there is none.
    /// </summary>
    public virtual PdfRectangle? OuterBounds => null;

    /// <summary>
    /// Control for the part of the editor the user types into, or <see langword="null"/> when there is none. It gets the keys,
    /// the entered text and the commands of the clipboard.
    /// </summary>
    public virtual PdfPanelTextControl? TextControl => null;

    /// <summary>
    /// Cursor of the pointer during a drag that started over the editor.
    /// </summary>
    public virtual PdfPanelCursor DragCursor => PdfPanelCursor.Arrow;

    /// <summary>
    /// Context of the panel.
    /// </summary>
    protected PdfPanelContext Context { get; }

    /// <summary>
    /// Widget the editor is drawn in place of.
    /// </summary>
    protected PdfAnnotationPopup Widget { get; }

    /// <summary>
    /// Whether the user changed what <see cref="Write"/> writes.
    /// </summary>
    protected abstract bool HasChanges { get; }

    /// <summary>
    /// Writes what the user changed so far to the field. The editor stays open.
    /// </summary>
    public void Commit()
    {
        if (!HasChanges)
        {
            return;
        }

        lock (Context.Document.DocumentLocker)
        {
            Write();
        }

        IsChanged = true;
        Committed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Ends editing, without what was not committed.
    /// </summary>
    public virtual void Close()
    {
    }

    /// <summary>
    /// Follows the state of the panel and the pointer, before the editor is drawn.
    /// </summary>
    public virtual void Synchronize()
    {
        if (TextControl != null)
        {
            TextControl.Synchronize();
            IsChanged |= TextControl.IsChanged;
            TextControl.IsChanged = false;
        }
    }

    /// <summary>
    /// Draws the editor.
    /// </summary>
    public abstract void Draw(IPdfCommandProcessor processor);

    /// <summary>
    /// Handles a key press, and returns whether the editor uses the key. Enter writes the text, if the
    /// <see cref="TextControl"/> does not use it.
    /// </summary>
    public virtual bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        if (TextControl == null)
        {
            return false;
        }

        if (TextControl.PressKey(key, modifiers))
        {
            return true;
        }

        if (key != PdfPanelKey.Enter || modifiers != PdfPanelKeyModifiers.None)
        {
            return false;
        }

        Commit();

        return true;
    }

    /// <summary>
    /// Handles a click on the widget at <paramref name="point"/>, the <paramref name="clickCount"/>th in quick succession.
    /// </summary>
    public abstract void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount);

    /// <summary>
    /// Handles the start of a drag at <paramref name="point"/>, over the editor, with the
    /// <paramref name="clickCount"/>th press in quick succession.
    /// </summary>
    public virtual void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
    }

    /// <summary>
    /// Handles the pointer moving to <paramref name="point"/> during a drag that started over the editor.
    /// </summary>
    public virtual void Drag(in PdfPoint point)
    {
    }

    /// <summary>
    /// Returns whether <paramref name="point"/> is over a part of the editor that has the arrow cursor instead of the cursor of
    /// the field, such as its scroll bar.
    /// </summary>
    public virtual bool HasArrowCursor(in PdfPoint point) => false;

    /// <summary>
    /// Returns whether the mouse wheel or a finger at <paramref name="point"/>, over the editor, scrolls it.
    /// </summary>
    public virtual bool CanScrollAt(in PdfPoint point) => false;

    /// <summary>
    /// Scrolls by <paramref name="distance"/>, positive towards the end.
    /// </summary>
    /// <param name="distance">The distance.</param>
    /// <param name="pointerPoint">The point the mouse is at, or <see langword="null"/> when a finger scrolls.</param>
    public virtual void Scroll(float distance, PdfPoint? pointerPoint)
    {
    }

    /// <summary>
    /// Writes the changes of the user to the field. The caller holds the lock of the document.
    /// </summary>
    protected abstract void Write();

    /// <summary>
    /// Returns the point the pointer is pressed at, or <see langword="null"/> when it is not pressed or drags.
    /// </summary>
    protected PdfPoint? GetPressedPoint()
    {
        PdfPanelInput input = Context.Input;

        if (input.PointerPosition == null || input.ButtonState != PdfPanelButtonState.Pressed || input.IsDragging)
        {
            return null;
        }

        return Space.GetPoint(Context.ResolvePointerPosition(input.PointerPosition.Value));
    }
}
