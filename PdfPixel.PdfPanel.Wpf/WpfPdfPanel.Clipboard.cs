using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Forms;
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace PdfPixel.PdfPanel.Wpf;

public partial class WpfPdfPanel
{
    /// <summary>
    /// Clipboard format name applications read PNG data under.
    /// </summary>
    private const string PngClipboardFormat = "PNG";

    /// <summary>
    /// Binds the commands for the clipboard, for selecting everything and for undoing changes in form fields.
    /// </summary>
    private void AddEditingCommands()
    {
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, OnCopyExecuted, OnCopyCanExecute));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.SelectAll, OnSelectAllExecuted, OnSelectAllCanExecute));

        AddFormCommand(ApplicationCommands.Cut, forms => forms.SelectedText.Length > 0, CutText);
        AddFormCommand(ApplicationCommands.Paste, _ => Clipboard.ContainsText(), forms => forms.PasteText(Clipboard.GetText()));
        AddFormCommand(ApplicationCommands.Undo, forms => forms.CanUndo, forms => forms.Undo());
        AddFormCommand(ApplicationCommands.Redo, forms => forms.CanRedo, forms => forms.Redo());
    }

    /// <summary>
    /// Binds <paramref name="command"/> to an action on the focused text field. While there is one, the command never goes on to
    /// the application, even when it has nothing to do.
    /// </summary>
    private void AddFormCommand(ICommand command, Predicate<PdfPanelForms> canExecute, Action<PdfPanelForms> execute)
    {
        CommandBindings.Add(new CommandBinding(
            command,
            (_, args) =>
            {
                if (_context != null)
                {
                    execute(_context.Forms);
                    args.Handled = true;
                    InvalidateVisual();
                }
            },
            (_, args) =>
            {
                bool isEditingText = _context?.Forms.IsEditingText == true;
                args.CanExecute = isEditingText && _context != null && canExecute(_context.Forms);
                args.Handled = isEditingText;
                args.ContinueRouting = !isEditingText;
            }));
    }

    private static void CutText(PdfPanelForms forms)
    {
        // First, as the clipboard can be in use by another application.
        Clipboard.SetText(forms.SelectedText);
        forms.CutText();
    }

    private void OnSelectAllCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = _context != null && (_context.Forms.IsEditingText || _context.Text.AllowSelection);
        e.Handled = true;
    }

    /// <summary>
    /// Selects the text of the focused text field, or of the page when there is none.
    /// </summary>
    private void OnSelectAllExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (_context?.Forms.IsEditingText == true)
        {
            _context.Forms.SelectAllText();
        }
        else
        {
            _context?.Text.SelectAll();
        }

        e.Handled = true;
        InvalidateVisual();
    }

    private void OnCopyCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = _context != null
            && (_context.Forms.SelectedText.Length > 0 || _context.Content.SelectedImage != null || _context.Text.SelectedText.Length > 0);
        e.Handled = true;
    }

    private void OnCopyExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        string fieldText = _context?.Forms.SelectedText ?? string.Empty;
        PdfPanelImageContentItem? selectedImage = _context?.Content.SelectedImage;

        if (fieldText.Length > 0)
        {
            Clipboard.SetText(fieldText);
        }
        else if (_context != null && selectedImage != null)
        {
            CopyImage(selectedImage.Image, _context.Document);
        }
        else
        {
            string text = _context?.Text.SelectedText ?? string.Empty;

            if (text.Length > 0)
            {
                Clipboard.SetText(text);
            }
        }

        e.Handled = true;
    }

    /// <summary>
    /// Puts <paramref name="image"/> of <paramref name="document"/> on the clipboard as PNG data and as a bitmap.
    /// </summary>
    private static void CopyImage(IPdfImage image, PdfPanelDocument document)
    {
        PdfCancellationExecutionObserver observer = new(CancellationToken.None);
        MemoryStream png = new();

        lock (document.DocumentLocker)
        {
            image.DecodePng(png, PdfImageDecodingParameters.Default, document.Document.MemoryPool, observer);
        }

        png.Position = 0;
        BitmapFrame bitmap = BitmapFrame.Create(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        DataObject data = new();
        png.Position = 0;
        data.SetData(PngClipboardFormat, png);
        data.SetImage(bitmap);

        Clipboard.SetDataObject(data, copy: true);
    }
}

