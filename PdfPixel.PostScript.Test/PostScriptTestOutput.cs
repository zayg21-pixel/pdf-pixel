using System;
using System.Text;

namespace PdfPixel.PostScript.Test;

internal sealed class PostScriptTestOutput : IPostScriptOutput
{
    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    public int FlushCount { get; private set; }

    public void Write(in ReadOnlySpan<byte> data) => _text.Append(Encoding.Latin1.GetString(data));

    public void Flush() => FlushCount++;
}
