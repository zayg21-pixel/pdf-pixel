# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormFallback.pdf`.

## 1. Draw and process on the page

1. Fields, created from the widgets
   - Check in Acrobat whether `/DA` on a separate widget is honored
2. Background and border from `/MK`
   - Beveled and inset borders, for squares and circles too
   - Check in Acrobat whether the text padding grows with them
3. Check box
   - Draw nothing when the appearance has no stream for the current state
4. Radio button
5. Text field
   - Single line
   - Auto size
   - Multiline
   - Comb
   - Password
6. Combo box and list box
7. Push button: caption and icon
8. Signature field: check what Acrobat draws
9. All fields
   - Fallback when `NeedAppearances` is set
   - Rotation from `/MK`
   - Pressed effect from `/H`
10. Actions
    - Hide action by field name ([PdfHideAction.cs](PdfPixel/Actions/PdfHideAction.cs))
    - Widget additional actions (`/AA`)

## 2. Edit

11. Edited values
    - Original and edited value on the field; set and discard from code
    - Radio group: choosing one button turns off the others
    - Appearance streams of every state kept, to follow the edited value
    - Edited text and choice fields drawn with the fallback
    - Panel notified of a change, and the page redrawn
    - Reset form action
12. Editing in the panel
    - Click on a check box or radio button
    - Investigate the editor over the page: native control or own drawing, for WPF, MAUI and Web
    - Text field, combo box and list box editors
    - Focus, tab order, commit and cancel

## 3. Export and save

13. Export the edited values
14. Save them into the PDF
    - Object writer
    - Incremental update
    - New appearance streams
    - Encrypted documents
    - Signed documents: respect the signature flags
    - Documents with XFA: decide what to do with it
