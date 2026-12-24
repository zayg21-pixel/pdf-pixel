using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class PathOperatorTests
{
    [Theory]
    [InlineData("10 20 moveto currentpoint", "10.0 20.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("10 20 moveto 1 2 rmoveto currentpoint", "11.0 22.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("10 20 moveto 30 40 lineto currentpoint", "30.0 40.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("10 20 moveto 1 2 rlineto currentpoint", "11.0 22.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 10 0 90 arc currentpoint round exch round", "10.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 10 90 0 arcn currentpoint round exch round", "0.0 10.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 0 moveto 10 0 10 10 5 arct currentpoint round exch round", "5.0 10.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 0 moveto 10 0 10 10 5 arcto round 4 1 roll round 4 1 roll round 4 1 roll round 4 1 roll", "5.0 0.0 10.0 5.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 0 moveto 1 2 3 4 5 6 curveto currentpoint", "5.0 6.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("10 10 moveto 1 2 3 4 5 6 rcurveto currentpoint", "15.0 16.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("10 20 moveto 30 40 lineto closepath currentpoint", "10.0 20.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("newpath 0 0 moveto 10 20 lineto pathbbox", "0.0 0.0 10.0 20.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 newpath 0 0 moveto 5 5 lineto 1 2 3 4 5 6 curveto closepath {pop pop 1 add} {pop pop 10 add} {pop pop pop pop pop pop 100 add} {1000 add} pathforall", "1111", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 newpath 0 0 moveto 1 2 3 4 5 6 curveto flattenpath {pop pop} {pop pop} {pop pop pop pop pop pop 1 add} {} pathforall", "0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 20 lineto reversepath currentpoint", "0.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 0 lineto 2 setlinewidth strokepath pathbbox round 4 1 roll round 4 1 roll round 4 1 roll round 4 1 roll", "0.0 -1.0 10.0 1.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 5 5 20 20 setbbox 10 10 moveto pathbbox round 4 1 roll round 4 1 roll round 4 1 roll round 4 1 roll", "5.0 5.0 20.0 20.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("initclip newpath 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath clip newpath clippath pathbbox", "0.0 0.0 10.0 10.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("initclip newpath 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath eoclip newpath clippath pathbbox", "0.0 0.0 10.0 10.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("initclip 0 0 10 10 rectclip clippath pathbbox", "0.0 0.0 10.0 10.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("initclip clipsave 0 0 10 10 rectclip cliprestore clippath pathbbox pop exch pop exch pop 10 gt", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("newpath 0 0 moveto 10 20 lineto false upath type", "arraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath {0 0 10 20 setbbox 0 0 moveto 10 20 lineto} uappend currentpoint", "10.0 20.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath {ucache 0 0 10 20 setbbox 0 0 moveto 10 20 lineto} uappend currentpoint", "10.0 20.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 2 setlinewidth {0 0 10 0 setbbox 0 0 moveto 10 0 lineto} ustrokepath pathbbox round 4 1 roll round 4 1 roll round 4 1 roll round 4 1 roll", "0.0 -1.0 10.0 1.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("newpath 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath 5 5 infill", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath 15 5 infill", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath 5 5 ineofill", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 0 lineto 5 setlinewidth 5 0 instroke", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 5 {0 0 10 10 setbbox 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath} inufill", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 5 {0 0 10 10 setbbox 0 0 moveto 10 0 lineto 10 10 lineto 0 10 lineto closepath} inueofill", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setlinewidth 5 0 {0 0 10 0 setbbox 0 0 moveto 10 0 lineto} inustroke", "true", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("newpath currentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 1 2 rmoveto", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 1 2 lineto", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("newpath pathbbox", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
