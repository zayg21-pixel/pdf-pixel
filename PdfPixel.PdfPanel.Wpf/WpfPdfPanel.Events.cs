using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Input;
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

    /// <inheritdoc />
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e == null)
        {
            throw new ArgumentNullException(nameof(e));
        }

        base.OnMouseDown(e);

        if (Focus())
        {
            e.Handled = true;
        }

        if (Document != null && _context != null)
        {
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e == null)
        {
            throw new ArgumentNullException(nameof(e));
        }

        base.OnKeyDown(e);

        if (!e.Handled && _context?.Input.PressKey(GetPanelKey(e.Key), GetPanelKeyModifiers(Keyboard.Modifiers)) == true)
        {
            e.Handled = true;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        if (e == null)
        {
            throw new ArgumentNullException(nameof(e));
        }

        base.OnTextInput(e);

        // Enter, Backspace and Escape arrive as control characters, after their keys.
        if (e.Handled || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
        {
            return;
        }

        if (_context?.Input.EnterText(e.Text) == true)
        {
            e.Handled = true;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusedChanged(e);

        if (_context != null)
        {
            _context.Input.HasKeyboardFocus = IsKeyboardFocused;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);

        if (Document != null && _context != null)
        {
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (Document != null && _context != null)
        {
            InvalidateVisual();
        }
    }

    private static PdfPanelKey GetPanelKey(Key key)
    {
        return key switch
        {
            Key.C => PdfPanelKey.C,
            Key.Tab => PdfPanelKey.Tab,
            Key.Space => PdfPanelKey.Space,
            Key.Enter => PdfPanelKey.Enter,
            Key.Escape => PdfPanelKey.Escape,
            Key.Up => PdfPanelKey.Up,
            Key.Down => PdfPanelKey.Down,
            Key.Left => PdfPanelKey.Left,
            Key.Right => PdfPanelKey.Right,
            Key.Home => PdfPanelKey.Home,
            Key.End => PdfPanelKey.End,
            Key.Back => PdfPanelKey.Backspace,
            Key.Delete => PdfPanelKey.Delete,
            _ => PdfPanelKey.Unknown
        };
    }

    private static PdfPanelKeyModifiers GetPanelKeyModifiers(ModifierKeys modifierKeys)
    {
        var modifiers = PdfPanelKeyModifiers.None;

        if ((modifierKeys & ModifierKeys.Shift) != 0)
        {
            modifiers |= PdfPanelKeyModifiers.Shift;
        }

        if ((modifierKeys & ModifierKeys.Control) != 0)
        {
            modifiers |= PdfPanelKeyModifiers.Control;
        }

        if ((modifierKeys & ModifierKeys.Alt) != 0)
        {
            modifiers |= PdfPanelKeyModifiers.Alt;
        }

        return modifiers;
    }

    private void OnCopyCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = _context != null
            && (_context.Content.SelectedImage != null || _context.Text.SelectedText.Length > 0);
        e.Handled = true;
    }

    private void OnCopyExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        PdfPanelImageContentItem? selectedImage = _context?.Content.SelectedImage;

        if (_context != null && selectedImage != null)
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
        byte[] png;

        lock (document.DocumentLocker)
        {
            png = image.DecodePng(PdfImageDecodingParameters.Default, document.Document.MemoryPool, observer);
        }

        BitmapFrame bitmap = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        DataObject data = new();
        data.SetData(PngClipboardFormat, new MemoryStream(png));
        data.SetImage(bitmap);

        Clipboard.SetDataObject(data, copy: true);
    }
}

