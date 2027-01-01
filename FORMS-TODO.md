# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormAppearance.pdf`.

## 1. Edit

Editing is drawn by the panel with the primitives of the form fields, in a graphics layer of its own. Annotations have
no edit state, and the page can be scrolled while a field is edited.

1. Editable values on the fields
   - Check separate fields with the same full name: they share one value (12.7.4.2), but editing one does not change the
     others
   - List box: a drag selects the options it passes, and a press that moves a little selects as a click does; now a drag in
     a focused list box does nothing
   - List box: a click on the scroll bar selects the option under it
2. Text field, in sections
   1. Whole words: double-click selects one, Ctrl+Left and Ctrl+Right move by one, with Shift they select; Ctrl+Home
      and Ctrl+End go to the start and the end of the text
   2. Mark for text that does not fit
   3. Editable combo box: the same editor in place of its value, the options opened by its arrow only; on-screen keyboard
      on Android and Web

## 2. Export and save

3. Export the edited values
4. Save them into the PDF
   - Never the value of a password field (Table 231)
   - Object writer
   - Incremental update
   - New appearance streams
   - Check boxes and radio buttons without a state name in the file: decide the name to save
   - Encrypted documents
   - Signed documents: respect the signature flags
   - Documents with XFA: decide what to do with it
