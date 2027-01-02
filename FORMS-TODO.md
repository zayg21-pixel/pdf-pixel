# Forms

Open items in order, one at a time. The cases and their expected results are in
`PdfPixel.Gold/TestFiles/FormAppearance.pdf`.

## 1. Edit

Editing is drawn by the panel with the primitives of the form fields, in a graphics layer of its own. Annotations have
no edit state, and the page can be scrolled while a field is edited.

1. Editable values on the fields
   - Check separate fields with the same full name: they share one value (12.7.4.2), but editing one does not change the
     others
   - Read-only text fields and list boxes cannot be clicked, so their text cannot be scrolled, selected or copied
   - Options wider than a list box or the list of a combo box are cut off, with no way to read the rest
2. On-screen keyboard for text fields and editable combo boxes on Android and Web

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
