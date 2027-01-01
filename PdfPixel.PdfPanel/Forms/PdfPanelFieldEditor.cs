using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the field of a focused widget and draws it in place of the annotation. What the user changes stays in the editor
/// until <see cref="Commit"/>.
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
    /// Area the editor draws in outside of the widget, in the space the widget is upright in, or <see langword="null"/>
    /// when there is none.
    /// </summary>
    public virtual PdfRectangle? OuterBounds => null;

    /// <summary>
    /// Whether the user can type into the editor.
    /// </summary>
    public virtual bool IsTextEditor => false;

    /// <summary>
    /// The text selected in the editor that may be copied, or an empty one.
    /// </summary>
    public virtual string SelectedText => string.Empty;

    /// <summary>
    /// Whether there is a change to undo.
    /// </summary>
    public virtual bool CanUndo => false;

    /// <summary>
    /// Whether there is an undone change to redo.
    /// </summary>
    public virtual bool CanRedo => false;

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
    }

    /// <summary>
    /// Draws the editor in the space the widget is upright in.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="unit">One point at a zoom of 100%.</param>
    public abstract void Draw(IPdfCommandProcessor processor, float unit);

    /// <summary>
    /// Returns whether <paramref name="position"/> is over the editor.
    /// </summary>
    public virtual bool Contains(in PdfPanelPointerPosition position) => IsOverWidget(position);

    /// <summary>
    /// Handles a key press, and returns whether the editor uses the key.
    /// </summary>
    public virtual bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers) => false;

    /// <summary>
    /// Takes <paramref name="text"/> the user entered, and returns whether the user can type into the editor.
    /// </summary>
    public virtual bool EnterText(string text) => false;

    /// <summary>
    /// Selects the text for typing over it, if the user can type into the editor, after the focus moved to it in tab order.
    /// </summary>
    public virtual void SelectText()
    {
    }

    /// <summary>
    /// Selects the whole text.
    /// </summary>
    public virtual void SelectAll()
    {
    }

    /// <summary>
    /// Removes <see cref="SelectedText"/>.
    /// </summary>
    public virtual void RemoveSelectedText()
    {
    }

    /// <summary>
    /// Takes <paramref name="text"/> from the clipboard.
    /// </summary>
    public virtual void Paste(string text)
    {
    }

    /// <summary>
    /// Takes back the last change.
    /// </summary>
    public virtual void Undo()
    {
    }

    /// <summary>
    /// Makes the last change that was taken back again.
    /// </summary>
    public virtual void Redo()
    {
    }

    /// <summary>
    /// Handles a click on the widget.
    /// </summary>
    public abstract void Click(in PdfPanelPointerPosition position, PdfPanelKeyModifiers modifiers);

    /// <summary>
    /// Handles the start of a drag over the editor.
    /// </summary>
    public virtual void StartDrag(PdfPanelDragEventArgs args, PdfPanelKeyModifiers modifiers)
    {
    }

    /// <summary>
    /// Handles the pointer moving during a drag that started over the editor.
    /// </summary>
    public virtual void Drag(PdfPanelDragEventArgs args)
    {
    }

    /// <summary>
    /// Returns whether the mouse wheel or a finger at <paramref name="position"/> scrolls the editor.
    /// </summary>
    public virtual bool CanScrollAt(in PdfPanelPointerPosition position) => false;

    /// <summary>
    /// Scrolls by <paramref name="distance"/> in panel pixels, positive towards the end.
    /// </summary>
    /// <param name="distance">The distance.</param>
    /// <param name="pointerPosition">The position of the mouse, or <see langword="null"/> when a finger scrolls.</param>
    public virtual void Scroll(float distance, PdfPanelPointerPosition? pointerPosition)
    {
    }

    /// <summary>
    /// Writes the changes of the user to the field. The caller holds the lock of the document.
    /// </summary>
    protected abstract void Write();

    /// <summary>
    /// Returns the transformation from the space the widget is upright in to page space.
    /// </summary>
    protected PdfMatrix GetUprightToPageMatrix() => Widget.GetUprightToPageMatrix(Context.Scale, Context.ReferenceScale);

    /// <summary>
    /// Returns <paramref name="distance"/> in panel pixels as a distance in the space the widget is upright in.
    /// </summary>
    protected float GetUprightDistance(float distance) => distance / (Context.Scale * GetUprightToPageMatrix().GetAxisLengths().Height);

    /// <summary>
    /// Returns <paramref name="position"/> in the space the widget is upright in, or <see langword="null"/> when it is not
    /// on the page of the widget.
    /// </summary>
    protected PdfPoint? GetUprightPoint(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null || pagePoint.Value.PageNumber != Widget.PageAnnotation.Page.PageNumber)
        {
            return null;
        }

        return GetUprightToPageMatrix().Invert().MapPoint(pagePoint.Value.Position);
    }

    /// <summary>
    /// Returns the point the pointer is pressed at, in the space the widget is upright in, or <see langword="null"/> when it
    /// is not pressed or drags.
    /// </summary>
    protected PdfPoint? GetPressedPoint()
    {
        PdfPanelInput input = Context.Input;

        if (input.PointerPosition == null || input.ButtonState != PdfPanelButtonState.Pressed || input.IsDragging)
        {
            return null;
        }

        return GetUprightPoint(Context.ResolvePointerPosition(input.PointerPosition.Value));
    }

    private bool IsOverWidget(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null || pagePoint.Value.PageNumber != Widget.PageAnnotation.Page.PageNumber)
        {
            return false;
        }

        PdfPanelPage page = Context.Document.Pages[pagePoint.Value.PageNumber - 1];
        PdfPoint pdfPoint = page.PdfToPageMatrix.Invert().MapPoint(pagePoint.Value.Position);

        return Widget.IsOverContent(pdfPoint, Context.Scale, Context.ReferenceScale);
    }
}
