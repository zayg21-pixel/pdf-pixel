# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormAppearance.pdf`.

## 1. Edit

1. Edited values
   - Original and edited value on the field; set and discard from code
   - Radio group: choosing one button turns off the others
   - Edited text and choice fields drawn with the fallback
   - Panel notified of a change, and the page redrawn
   - Reset form action
2. Editing in the panel
   - Click on a check box or radio button
   - Investigate the editor over the page: native control or own drawing, for WPF, MAUI and Web
   - Text field, combo box and list box editors
   - Focus, tab order, commit and cancel

## 2. Export and save

3. Export the edited values
4. Save them into the PDF
   - Object writer
   - Incremental update
   - New appearance streams
   - Encrypted documents
   - Signed documents: respect the signature flags
   - Documents with XFA: decide what to do with it
