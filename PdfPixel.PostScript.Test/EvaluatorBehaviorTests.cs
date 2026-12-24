using Xunit;

namespace PdfPixel.PostScript.Test;

public class EvaluatorBehaviorTests
{
    [Theory]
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
    [InlineData("1 2", "add", "3")]
    [InlineData("/a 5 def", "a", "5")]
    [InlineData("1 dict begin /a 5 def", "a currentdict userdict eq", "5 false")]
    [InlineData("/F << >> /Font defineresource pop", "/F /Font findresource type", "dicttype")]
    [InlineData("save true setpacking", "restore currentpacking", "false")]
    [InlineData("1 currentfile closefile 2", "3", "1 3")]
    [InlineData("currentfile", "closefile 3", "3")]
    [InlineData("currentfile", "currentfile eq", "false")]
    [InlineData("1 stop 2", "3", "1 3")]
    [InlineData("1 quit 2", "3", "1 3")]
    [InlineData("1 {quit 2} stopped 4", "3", "1 3")]
    [InlineData("1 {{quit 2} loop 4} exec 5", "3", "1 3")]
    [InlineData("1 (quit 2) cvx exec 4", "3", "1 3")]
    [InlineData("errordict /typecheck {pop pop pop quit} put 1 {true 1 add 2} stopped 4", "3", "1 3")]
    public void SecondProgram(string firstProgram, string secondProgram, string operands)
        => Assert.Equal(operands, PostScriptProgram.Run(firstProgram, secondProgram));

    [Theory]
    [InlineData("1 dict begin /A 4 RD x}(y /B pop A end", "(x}\\(y)")]
    [InlineData("1 dict begin /A 4 RD x}(y\u0001\u0002 def A end", "(x}\\(y)")]
    [InlineData("2 array dup 0 4 RD x}(y dup 1 3 RD abc put aload pop", "(x}\\(y) (abc)")]
    [InlineData("2 array dup 0 4 RD x}(y\u0001 put 0 get", "(x}\\(y)")]
    [InlineData("4 RD x}(y /B", "(x}\\(y) /B")]
    public void BinaryBlockRecovery(string program, string operands)
        => Assert.Equal(operands, PostScriptProgram.Run("/RD {string currentfile exch readstring pop} def " + program));

    [Theory]
    [InlineData("/f {f} def f")]
    [InlineData("/f {true {f} if} def f")]
    [InlineData("/a {a} 0 get def a")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
