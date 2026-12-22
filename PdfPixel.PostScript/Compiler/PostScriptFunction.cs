namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Evaluates a compiled PostScript procedure. The inputs and the outputs do not overlap.
/// </summary>
/// <param name="input">First of the consecutive input values.</param>
/// <param name="output">First of the consecutive output values.</param>
public delegate void PostScriptFunction(ref float input, ref float output);
