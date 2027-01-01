using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Actions;

/// <summary>
/// Actions performed when the user or the page interacts with an annotation (annotation /AA).
/// </summary>
public sealed class PdfAnnotationAdditionalActions
{
    private PdfAnnotationAdditionalActions(PdfDictionary additionalActions)
    {
        CursorEnter = PdfAction.GetAction(additionalActions, PdfTokens.CursorEnterKey);
        CursorExit = PdfAction.GetAction(additionalActions, PdfTokens.CursorExitKey);
        MouseDown = PdfAction.GetAction(additionalActions, PdfTokens.MouseDownKey);
        MouseUp = PdfAction.GetAction(additionalActions, PdfTokens.MouseUpKey);
        FocusIn = PdfAction.GetAction(additionalActions, PdfTokens.FocusInKey);
        FocusOut = PdfAction.GetAction(additionalActions, PdfTokens.FocusOutKey);
        PageOpen = PdfAction.GetAction(additionalActions, PdfTokens.AnnotationPageOpenKey);
        PageClose = PdfAction.GetAction(additionalActions, PdfTokens.AnnotationPageCloseKey);
        PageVisible = PdfAction.GetAction(additionalActions, PdfTokens.PageVisibleKey);
        PageInvisible = PdfAction.GetAction(additionalActions, PdfTokens.PageInvisibleKey);
    }

    /// <summary>
    /// Action performed when the cursor enters the annotation (/E), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? CursorEnter { get; }

    /// <summary>
    /// Action performed when the cursor leaves the annotation (/X), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? CursorExit { get; }

    /// <summary>
    /// Action performed when the mouse button is pressed inside the annotation (/D), or <see langword="null"/> when
    /// absent.
    /// </summary>
    public PdfAction? MouseDown { get; }

    /// <summary>
    /// Action performed when the mouse button is released inside the annotation (/U), unless the annotation has an
    /// activation action (/A), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? MouseUp { get; }

    /// <summary>
    /// Action performed when the annotation receives the input focus (/Fo), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? FocusIn { get; }

    /// <summary>
    /// Action performed when the annotation loses the input focus (/Bl), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? FocusOut { get; }

    /// <summary>
    /// Action performed when the page of the annotation is opened (/PO), after the open action of the page, or
    /// <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? PageOpen { get; }

    /// <summary>
    /// Action performed when the page of the annotation is closed (/PC), before the close action of the page, or
    /// <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? PageClose { get; }

    /// <summary>
    /// Action performed when the page of the annotation becomes visible (/PV), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? PageVisible { get; }

    /// <summary>
    /// Action performed when the page of the annotation is no longer visible (/PI), or <see langword="null"/> when
    /// absent.
    /// </summary>
    public PdfAction? PageInvisible { get; }

    /// <summary>
    /// Reads the annotation /AA entry, or <see langword="null"/> when it is absent.
    /// </summary>
    internal static PdfAnnotationAdditionalActions? FromAnnotation(PdfDictionary annotationDictionary)
    {
        PdfDictionary? additionalActions = annotationDictionary.GetDictionary(PdfTokens.AdditionalActionsKey);
        if (additionalActions == null)
        {
            return null;
        }

        return new PdfAnnotationAdditionalActions(additionalActions);
    }
}
