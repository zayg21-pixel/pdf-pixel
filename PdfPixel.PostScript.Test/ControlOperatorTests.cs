using Xunit;

namespace PdfPixel.PostScript.Test;

public class ControlOperatorTests
{
    [Theory]
    [InlineData("{3 2 add} exec", "5")]
    [InlineData("(3 2 add) cvx exec", "5")]
    [InlineData("[(3 2 add) cvx] cvx exec", "5")]
    [InlineData("[1 array 0 get cvx] cvx exec", "")]
    [InlineData("3 2 /add exec", "3 2 /add")]
    [InlineData("3 2 /add cvx exec", "5")]

    [InlineData("3 4 lt {(3 is less than 4)} if", "(3 is less than 4)")]
    [InlineData("false {5} if", "")]

    [InlineData("4 3 lt {(TruePart)} {(FalsePart)} ifelse", "(FalsePart)")]
    [InlineData("true {1} {2} ifelse", "1")]

    [InlineData("0 1 1 4 {add} for", "10")]
    [InlineData("1 2 6 {} for", "1 3 5")]
    [InlineData("3 -.5 1 {} for", "3.0 2.5 2.0 1.5 1.0")]
    [InlineData("5 1 1 {} for", "")]
    [InlineData("1 1 10 {dup 3 eq {exit} if} for", "1 2 3")]

    [InlineData("4 {(abc)} repeat", "(abc) (abc) (abc) (abc)")]
    [InlineData("1 2 3 4 3 {pop} repeat", "1")]
    [InlineData("4 {} repeat", "")]
    [InlineData("mark 0 {(will not happen)} repeat", "mark")]

    [InlineData("0 {1 add dup 3 eq {exit} if} loop", "3")]

    [InlineData("0 2 {{1 add exit 100 add} loop} repeat", "2")]

    [InlineData("300 {{exit} loop} repeat count", "0")]
    [InlineData("{1 (exit }) cvx exec 2} loop", "1")]

    [InlineData("{1 stop 2} stopped", "1 true")]
    [InlineData("1 stop 2", "1")]
    [InlineData("{1 stop} loop 2", "1")]
    [InlineData("{{stop} loop} stopped", "true")]

    [InlineData("{1 2} stopped", "1 2 false")]
    [InlineData("(1 {2) cvx stopped", "1 true")]
    [InlineData("{1 0 idiv} stopped {(handled)} if", "1 0 (handled)")]
    [InlineData("{{stop} stopped} stopped", "true false")]
    [InlineData("{{exit} stopped exit} loop", "true")]
    [InlineData("300 {{stop} stopped pop} repeat count", "0")]
    [InlineData("300 {{end} stopped pop} repeat count", "0")]
    [InlineData("{[7] {5} noaccess forall} stopped", "[7] {5} true")]

    [InlineData("countexecstack type", "integertype")]
    [InlineData("countexecstack array execstack type", "arraytype")]
    [InlineData("countexecstack {countexecstack 1 pop} exec lt", "true")]
    [InlineData("{100 array execstack length countexecstack eq} exec", "true")]

    [InlineData("systemdict /quit known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /start known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/average {add 2 div} bind def /add {sub} def 4 2 average", "3.0")]
    [InlineData("/twice {{dup add} exec} bind def /add {sub} def 4 twice", "8")]
    [InlineData("/f {1 2 g} bind def /g {add} def f", "3")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("exec")]

    [InlineData("1 {5} if")]

    [InlineData("1 {1} {2} ifelse")]

    [InlineData("-1 {} repeat")]

    [InlineData("exit")]

    [InlineData("{0 array execstack} exec")]

    [InlineData("5 bind")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
