# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormAppearance.pdf`.

## 1. Edit

Editing is drawn by the panel with the primitives of the form fields, in a graphics layer of its own. Annotations have
no edit state, and the page can be scrolled while a field is edited.

1. Editable values on the fields
   - Check separate fields with the same full name: they share one value (12.7.4.2), but editing one does not change the
     others
2. Text field, in sections
   1. `PdfTextLayout`
      - Position of a character and character at a point, by the index in the text
      - Range in the text, position and height of each line
      - Whether the text fits
   2. One class that draws the text for the field and the editor
      - Plain text of `/RV` when the field has no `/V`
   3. Text input in the panel, and the keys Left, Right, Home, End, Backspace and Delete
      - Keyboard focus of the panel: the caret hides without it
   4. Editor of a single line: caret, selection, scrolling, commit and cancel, `MaxLen`, `DoNotScroll`
   5. Editor of multiline, cells and password fields
   6. Clipboard
   7. Mark for text that does not fit
   8. Editable combo box: the same editor in place of its value, the options opened by its arrow only; on-screen keyboard
      on Android and Web

## 2. Export and save

3. Export the edited values
4. Save them into the PDF
   - Object writer
   - Incremental update
   - New appearance streams
   - Check boxes and radio buttons without a state name in the file: decide the name to save
   - Encrypted documents
   - Signed documents: respect the signature flags
   - Documents with XFA: decide what to do with it
