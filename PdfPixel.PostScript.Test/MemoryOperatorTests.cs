using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class MemoryOperatorTests
{
    [Theory]
    [InlineData("save 5 exch restore", "5")]
    [InlineData("/a 1 def save /a 2 def restore a", "1")]
    [InlineData("/a [1] def save a 0 2 put restore a", "[1]")]

    [InlineData("currentglobal", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setglobal currentglobal false setglobal", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 gcheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[1] gcheck", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setglobal [1] false setglobal gcheck", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("vmstatus type 3 1 roll type 3 1 roll type", "integertype integertype integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 vmreclaim", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("-1 setvmthreshold", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("3 (a) defineuserobject UserObjects 3 get", "(a)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("3 (a) defineuserobject 3 execuserobject", "(a)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("3 (a) defineuserobject 3 undefineuserobject UserObjects 3 get", "null", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("currentshared", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setshared currentshared false setshared", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 scheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("shareddict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("save [1] exch restore")]
    [InlineData("5 restore")]

    [InlineData("5 setglobal", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 startjob", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
