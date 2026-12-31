# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormFallback.pdf`.

## 1. Draw and process on the page

1. Fields, created from the widgets
   - Check in Acrobat whether `/DA` on a separate widget is honored
2. Background and border from `/MK`
   - Beveled and inset borders, for squares and circles too
   - Check in Acrobat whether the text padding grows with them
3. Signature field: check what Acrobat draws
4. All fields
   - `NeedAppearances`: compare the "Check" cases of `PdfPixel.Gold/TestFiles/FormNeedAppearances.pdf` with Acrobat
   - Rotation from `/MK`
   - Pressed effect from `/H`
5. Actions
   - Hide action by field name ([PdfHideAction.cs](PdfPixel/Actions/PdfHideAction.cs))
   - Widget additional actions (`/AA`)

## 2. Edit

6. Edited values
   - Original and edited value on the field; set and discard from code
   - Radio group: choosing one button turns off the others
   - Edited text and choice fields drawn with the fallback
   - Panel notified of a change, and the page redrawn
   - Reset form action
7. Editing in the panel
   - Click on a check box or radio button
   - Investigate the editor over the page: native control or own drawing, for WPF, MAUI and Web
   - Text field, combo box and list box editors
   - Focus, tab order, commit and cancel

## 3. Export and save

8. Export the edited values
9. Save them into the PDF
   - Object writer
   - Incremental update
   - New appearance streams
   - Encrypted documents
   - Signed documents: respect the signature flags
   - Documents with XFA: decide what to do with it
