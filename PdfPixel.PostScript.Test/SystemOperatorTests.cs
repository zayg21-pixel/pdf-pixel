using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class SystemOperatorTests
{
    [Theory]
    [InlineData("version type", "stringtype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("languagelevel type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("product type", "stringtype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("revision type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("serialnumber type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("realtime type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("usertime type", "integertype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("true echo", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /executive known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /prompt known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("serverdict /exitserver known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("currentsystemparams type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentuserparams type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("<< /MaxFormItem 1000 >> setuserparams currentuserparams /MaxFormItem get", "1000", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("mark cachestatus counttomark /n exch def cleartomark n", "7", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1000 setcachelimit", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark 100 200 300 setcacheparams", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentcacheparams counttomark /n exch def cleartomark n", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark 1000 setucacheparams", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("ucachestatus counttomark /n exch def cleartomark n", "5", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("5 setsystemparams", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(%nosuchdevice%) currentdevparams", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(%nosuchdevice%) << >> setdevparams", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
