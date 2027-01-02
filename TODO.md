# TODO

Open items before the release, general ones first, then by project. Levels in brackets are the ones given in the code
comments.

## General

1. Go through the PDFs of the demo folders and check each for issues
   - `AnnotationsNotImplemented`: forms and annotations, 106 files
   - `Needs Implementation`: most should work by now, 22 files
2. Comments and documentation
   - Set strict rules for comments
   - Clean up the public documentation
   - Remove most of the internal documentation
   - Check every remaining comment against the rules
3. Track the public API, so that every change to it is visible

## PdfPixel

- [MEDIUM] User text: ligatures, kerning, right-to-left text, vertical alignment and vertical writing ([PdfTextShaper.cs](PdfPixel/Text/PdfTextShaper.cs))
- Rich text (`/RC`, `/RV`) with its default style (`/DS`)
  - `PdfRichText` in the model: the original XHTML, and the same content flat, as a string with a shared, immutable style
    for each character
  - Draw it in FreeText annotations and text fields without an appearance stream: lines of mixed fonts and sizes in
    [PdfTextLayout.cs](PdfPixel/Text/Layout/PdfTextLayout.cs)
  - Give it to the annotation popups of the panel, for hosts that can show it
  - Editing a field drops the styles

## PdfPixel.Snap

- Clean up the color mixer: a color converter holds a mixer, which holds three color converters of its own
  ([SnapColorConverter.cs](PdfPixel.Snap/Color/SnapColorConverter.cs), [SnapSpotMixer.cs](PdfPixel.Snap/Transparency/SnapSpotMixer.cs))

## PdfPixel.PdfPanel

Forms:

- Check separate fields with the same full name: they share one value (12.7.4.2), but editing one does not change the others
- Read-only text fields and list boxes cannot be clicked, so their text cannot be scrolled, selected or copied
- Options wider than a list box or the list of a combo box are cut off, with no way to read the rest
- [LOW] Tab order by the structure tree ([PdfPanelTabOrder.cs](PdfPixel.PdfPanel/Forms/PdfPanelTabOrder.cs))

Hosts:

- Web: keyboard and text input, with cut, paste, undo and redo in text fields
- Web: on-screen keyboard for text fields and editable combo boxes
- Web and WPF: report touches through `PdfPanelTouch`

Touch screens:

- Select text: a double tap selects no word in a text field, and a drag scrolls

## Printing

Printing on a device through the API of the platform, implemented by each panel.

- WPF: Windows printing
- Web: browser printing
