using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class PaintingOperatorTests
{
    [Theory]
    [InlineData("erasepage", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 0 10 10 rectfill", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 0 10 10 rectstroke", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{0 0 10 10 setbbox 0 0 moveto 10 10 lineto} ustroke", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{0 0 10 10 setbbox 0 0 moveto 10 10 lineto} ufill", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{0 0 10 10 setbbox 0 0 moveto 10 10 lineto} ueofill", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 10 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >> >> shfill", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("<< /ImageType 1 /Width 1 /Height 1 /BitsPerComponent 8 /Decode [0 1] /ImageMatrix [1 0 0 1 0 0] /DataSource (a) >> image", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 1 8 [1 0 0 1 0 0] {(a)} image", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 1 8 [1 0 0 1 0 0] {(abc)} false 3 colorimage", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 1 true [1 0 0 1 0 0] {(a)} imagemask", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("<< /FormType 1 /BBox [0 0 10 10] /Matrix [1 0 0 1 0 0] /PaintProc {pop} >> execform", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("<< /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1 /PaintProc {pop} >> matrix makepattern type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("<< /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1 /PaintProc {pop} >> matrix makepattern setpattern currentcolorspace 0 get", "/Pattern", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("showpage", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("copypage", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("<< >> setpagedevice", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentpagedevice type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("nulldevice matrix currentmatrix", "[1.0 0.0 0.0 1.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("newpath 0 0 moveto 10 10 lineto stroke currentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 10 lineto fill currentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("newpath 0 0 moveto 10 10 lineto eofill currentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 shfill", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
