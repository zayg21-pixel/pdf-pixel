using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class EvaluatorBehaviorTests
{
    [Theory]
    [InlineData("/MyKey 5 def mykey", "5")]
    [InlineData("/a 1 def /A 2 def a", "1")]
    [InlineData("/A 2 def 1 dict begin /a 1 def A", "2")]
    [InlineData("/Add where", "false")]
    [InlineData("systemdict /Add known", "false")]
    [InlineData("1 dict begin /Index 5 def 7 8 1 index", "7 8 7")]

    [InlineData("nosuchname", "/nosuchname")]
    [InlineData("/nosuchname load", "/nosuchname")]

    [InlineData("/down {dup 0 gt {1 sub down} if} def 100 down", "0")]
    [InlineData("{/f {f} def f} stopped", "true")]

    [InlineData("2 3 max", "3")]
    [InlineData("3 5.5 max", "5.5")]
    [InlineData("2 3 min", "2")]
    [InlineData("3 5.5 min", "3")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("/f {f} def f")]
    [InlineData("/f {true {f} if} def f")]
    [InlineData("/a {a} 0 get def a")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
