using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Resources;
using System.Collections.Generic;

namespace PdfPixel.Annotations;

/// <summary>
/// An entry of an appearance dictionary: one form, or several to choose from by name.
/// </summary>
internal sealed class PdfAppearanceEntry
{
    private readonly PdfForm? _singleForm;
    private readonly Dictionary<PdfString, PdfForm> _namedForms;

    private PdfAppearanceEntry(PdfForm? singleForm, Dictionary<PdfString, PdfForm> namedForms)
    {
        _singleForm = singleForm;
        _namedForms = namedForms;
    }

    /// <summary>
    /// Names of the forms, empty when the entry has one form.
    /// </summary>
    public IReadOnlyCollection<PdfString> Names => _namedForms.Keys;

    /// <summary>
    /// Reads the entry of <paramref name="appearanceDictionary"/> at <paramref name="key"/>.
    /// </summary>
    /// <param name="appearanceDictionary">The appearance dictionary.</param>
    /// <param name="key">Key of the entry.</param>
    /// <returns>The entry, or null when it has no form.</returns>
    public static PdfAppearanceEntry? FromDictionary(PdfDictionary appearanceDictionary, in PdfString key)
    {
        Dictionary<PdfString, PdfForm> namedForms = [];

        PdfXObject? singleXObject = PdfXObject.GetXObject(appearanceDictionary, key);
        if (singleXObject != null)
        {
            return (singleXObject is PdfForm singleForm) ? new PdfAppearanceEntry(singleForm, namedForms) : null;
        }

        PdfDictionary? formDictionary = appearanceDictionary.GetDictionary(key);
        if (formDictionary == null)
        {
            return null;
        }

        foreach (PdfString name in formDictionary.Keys)
        {
            if (PdfXObject.GetXObject(formDictionary, name) is PdfForm form)
            {
                namedForms.Add(name, form);
            }
        }

        return (namedForms.Count > 0) ? new PdfAppearanceEntry(singleForm: null, namedForms) : null;
    }

    /// <summary>
    /// Returns the form named <paramref name="name"/>, or the only one whatever the name is.
    /// </summary>
    /// <param name="name">Name of the form, or null when none is chosen.</param>
    /// <returns>The form, or null when the entry has several and none of that name.</returns>
    public PdfForm? GetForm(PdfString? name)
    {
        if (_singleForm != null)
        {
            return _singleForm;
        }

        if (name == null)
        {
            return null;
        }

        return (_namedForms.TryGetValue(name.Value, out PdfForm? form)) ? form : null;
    }
}
