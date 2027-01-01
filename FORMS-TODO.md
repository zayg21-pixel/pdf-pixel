# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormAppearance.pdf`.

## 1. Edit

Editing is drawn by the panel with the primitives of the form fields, in a graphics layer of its own. Annotations have
no edit state, and the page can be scrolled while a field is edited.

1. Editable values on the fields
   - Original and current value; set and discard from code
   - Check box and radio button: the value decides the state instead of `/AS`; one radio button turns off the others
   - Radio buttons without `/AP`: on states named by position
   - Edited text and choice fields drawn with the fallback instead of `/AP`
2. Focus in the panel
   - One focused field, with a dashed frame around it
   - Only read-only widgets in the page tiles
   - Edited annotation not drawn by the annotation layer
   - Page redrawn after a change, from the panel or from code
   - Click on a check box or radio button
   - Tab order
   - Reset form action
3. List box
   - Keyboard and mouse wheel input in the panel, sent to the focused field first
   - Interactive list with scroll position and scroll bar
4. Combo box
   - Drop-down with the same list, placed and sized to stay on the page and in the visible area
   - Closed on scroll and zoom
   - Editable combo box, after the text field
5. Text field
   - Position of a character and character at a point in `PdfTextLayout`
   - Text input in the panel; on-screen keyboard on Android and Web
   - Editor with selection and clipboard: single line, multiline, cells, password
   - Static caret, as a graphics feature of its own
   - Commit and cancel

## 2. Export and save

6. Export the edited values
7. Save them into the PDF
   - Object writer
   - Incremental update
   - New appearance streams
   - Encrypted documents
   - Signed documents: respect the signature flags
   - Documents with XFA: decide what to do with it
