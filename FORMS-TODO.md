# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormFallback.pdf`.

## 0. Fix in the fallback drawing of annotations and fields

Bugs of annotations, with their cases in `PdfPixel.Gold/TestFiles/AnnotationFallback.pdf`:

- Blend mode (`/BM`) ignored without an appearance stream, and always Multiply for highlights ([PdfAnnotation.cs](PdfPixel/Annotations/PdfAnnotation.cs), [PdfHighlightAnnotation.cs](PdfPixel/Annotations/PdfHighlightAnnotation.cs)); cases "Color and opacity - BM", "Highlight - BM Normal"
- Blend mode with an appearance stream: applied, but the spec says to ignore it there; case "Color and opacity - BM appearance"
- Pressed link with an opacity below 1: fades to white instead of being inverted ([PdfLinkAnnotation.cs](PdfPixel/Annotations/PdfLinkAnnotation.cs)); case "Link - H Invert CA"
- Cloudy free text with an opacity below 1: clouds cut off at the rectangle; case "Border effects - FreeText cloudy CA"

Separate feature, left out for now:

- Opacity of fills (`/ca`): not read, `/CA` used for everything; case "Color and opacity - ca"

Bugs of fields:

- Check box or radio button on through `/V` without `/AS`: own mark drawn instead of the on appearance ([PdfToggleButtonFormField.cs](PdfPixel/Forms/PdfToggleButtonFormField.cs))

Visual states:

- Appearance or fallback states: chosen once in the base class, now in six annotation types
- Down, rollover, normal order: written once, now in five places
- `SupportedStates`: `Normal` for everything that is drawn, now `None` for some types
- `/H`: applied in one place for links and widgets, now while drawing for links and in `SupportedStates` for widgets

Copied primitives:

- Content box, clip and empty check of fields: in the text, choice and push button renderers
- Clip to a path or rectangle: written out in seven places
- Default stroke style: written out in nine places next to `GetStrokeStyle`
- Both line endings: same code in line and polyline
- Rectangle path and empty rectangle check: own copies in the redaction, push button and check box drawing
- Hover path: overrides equal to the base one in stamp and file attachment

## 1. Draw and process on the page

1. Fields, created from the widgets
   - Check in Acrobat whether `/DA` on a separate widget is honored
2. Background and border from `/MK`
   - Beveled and inset borders, for squares and circles too
   - Check in Acrobat whether the text padding grows with them
3. Check box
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
