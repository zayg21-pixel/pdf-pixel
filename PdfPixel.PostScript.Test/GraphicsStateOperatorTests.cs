using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class GraphicsStateOperatorTests
{
    [Theory]
    [InlineData("5 setlinewidth gsave 6 setlinewidth grestore currentlinewidth 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setlinewidth save pop 6 setlinewidth gsave 7 setlinewidth grestoreall currentlinewidth 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setlinewidth initgraphics currentlinewidth 1 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setlinewidth gstate 6 setlinewidth setgstate currentlinewidth 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("gstate 5 setlinewidth currentgstate 6 setlinewidth setgstate currentlinewidth 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 setlinewidth currentlinewidth 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 setlinecap currentlinecap", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("2 setlinejoin currentlinejoin", "2", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setmiterlimit currentmiterlimit 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setstrokeadjust currentstrokeadjust", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[3 5] 6 setdash currentdash 6 eq exch", "true [3 5]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/DeviceRGB setcolorspace currentcolorspace", "[/DeviceRGB]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/DeviceRGB setcolorspace currentcolor", "0.0 0.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/DeviceRGB setcolorspace 0.25 0.5 0.75 setcolor currentcolor", "0.25 0.5 0.75", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0.5 setgray currentgray", "0.5", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 1 1 sethsbcolor currentrgbcolor", "1.0 0.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 0 0 setrgbcolor currenthsbcolor", "0.0 1.0 1.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0.25 0.5 0.75 setrgbcolor currentrgbcolor", "0.25 0.5 0.75", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 0 0 setrgbcolor currentgray", "0.3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0.25 0.5 0.75 0 setcmykcolor currentcmykcolor", "0.25 0.5 0.75 0.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("<< /HalftoneType 1 /Frequency 60 /Angle 45 /SpotFunction {pop} >> sethalftone currenthalftone /HalftoneType get", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("60 45 {pop} setscreen currentscreen pop 45 eq exch 60 eq", "true true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("60 15 {pop} 60 75 {pop} 60 0 {pop} 60 45 {pop} setcolorscreen mark currentcolorscreen counttomark /n exch def cleartomark n", "12", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 exch sub} settransfer currenttransfer 0.25 exch exec", "0.75", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 exch sub} {} {} {} setcolortransfer currentcolortransfer pop pop pop 0.25 exch exec", "0.75", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{2 div} setblackgeneration currentblackgeneration 0.5 exch exec", "0.25", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{2 div} setundercolorremoval currentundercolorremoval 0.5 exch exec", "0.25", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentcolorrendering type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setflat currentflat 5 eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setoverprint currentoverprint", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0.5 setsmoothness currentsmoothness", "0.5", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("3 setlinecap", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("3 setlinejoin", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0.5 setmiterlimit", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[0 0] 0 setdash", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 setcolorrendering", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
