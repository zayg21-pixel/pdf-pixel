using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.PostScript.Tokens;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class OutputOperatorTests
{
    [Theory]
    [InlineData("(abc) print", "abc")]
    [InlineData("(a) print (b\\n) print () print (\\377\\000) print", "ab\n\u00ff\0")]
    [InlineData("(abcdef) 2 3 getinterval print", "cde")]

    [InlineData("5 =", "5\n")]
    [InlineData("-7 = 2.0 = 0.5 =", "-7\n2.0\n0.5\n")]
    [InlineData("true = false =", "true\nfalse\n")]
    [InlineData("/abc = /abc cvx =", "abc\nabc\n")]
    [InlineData("(a\\(b\\)\\\\) =", "a(b)\\\n")]
    [InlineData("/add load =", "add\n")]
    [InlineData("[1] = {1} = null = mark = 1 dict = currentfile = save =", "--nostringval--\n--nostringval--\n--nostringval--\n--nostringval--\n--nostringval--\n--nostringval--\n--nostringval--\n")]

    [InlineData("5 ==", "5\n")]
    [InlineData("-7 == 2.0 == 0.5 ==", "-7\n2.0\n0.5\n")]
    [InlineData("true == null ==", "true\nnull\n")]
    [InlineData("/abc == /abc cvx ==", "/abc\nabc\n")]
    [InlineData("(abc) == () ==", "(abc)\n()\n")]
    [InlineData("(a\\(b\\)\\\\) ==", "(a\\(b\\)\\\\)\n")]
    [InlineData("(\\n\\r\\t\\b\\f\\001\\177\\200\\377) ==", "(\\n\\r\\t\\b\\f\\001\\177\\200\\377)\n")]
    [InlineData("[1 [2 (x)] /b {c 5 add /d}] ==", "[1 [2 (x)] /b {c 5 add /d}]\n")]
    [InlineData("[] == {} == [[]] ==", "[]\n{}\n[[]]\n")]
    [InlineData("1 2 2 packedarray == [1 2] cvx ==", "[1 2]\n{1 2}\n")]
    [InlineData("[1 2 3 4] 1 2 getinterval ==", "[2 3]\n")]
    [InlineData("{1 exch} bind == /add load ==", "{1 --exch--}\n--add--\n")]
    [InlineData("mark == 1 dict == currentfile == save ==", "-mark-\n-dict-\n-file-\n-save-\n")]
    [InlineData("[1] noaccess == {1} executeonly == (a) noaccess == [(a) noaccess] ==", "-array-\n-array-\n-string-\n[-string-]\n")]

    [InlineData("1 (a) /b [1 /c] stack", "--nostringval--\nb\na\n1\n")]
    [InlineData("1 (a) /b [1 /c] pstack", "[1 /c]\n/b\n(a)\n1\n")]
    [InlineData("stack pstack", "")]

    [InlineData("/= {pop (x) print} def 5 =", "x")]
    [InlineData("/f {5 =} bind def /= {pop (x) print} def f", "x")]
    [InlineData("/f {1 stack} bind def /stack {(x) print} def f", "x")]
    public void Output(string program, string output) => Assert.Equal(output, PostScriptProgram.RunForOutput(program));

    [Theory]
    [InlineData("(abc) print", "")]
    [InlineData("1 5 =", "1")]
    [InlineData("1 [1 2] ==", "1")]
    [InlineData("1 2 stack", "1 2")]
    [InlineData("1 2 pstack", "1 2")]
    [InlineData("1 flush", "1")]

    [InlineData("{5 print} stopped", "5 true")]
    [InlineData("{=} stopped $error /errorname get", "true /stackunderflow")]
    [InlineData("{==} stopped $error /errorname get", "true /stackunderflow")]
    [InlineData("{print} stopped $error /errorname get", "true /stackunderflow")]
    [InlineData("{(a) noaccess print} stopped exch pop $error /errorname get", "true /invalidaccess")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("(a) noaccess =", "--nostringval--\n")]
    [InlineData("1 (a) noaccess stack", "--nostringval--\n1\n")]
    public void Unreadable(string program, string output) => Assert.Equal(output, PostScriptProgram.RunForOutput(program));

    [Theory]
    [InlineData("1 array dup 0 1 index put ==")]
    [InlineData("[1] 60 {dup 2 array astore} repeat ==")]
    public void SharedArrays(string program) => Assert.InRange(PostScriptProgram.RunForOutput(program).Length, 1, 2_000_000);

    [Fact]
    public void Flush()
    {
        PostScriptTestOutput output = new();
        PostScriptEvaluator evaluator = new(NullLogger<PostScriptEvaluator>.Instance, output);
        evaluator.Evaluate(new PostScriptFile("(a) print flush"u8.ToArray()));

        Assert.Equal(1, output.FlushCount);
    }
}
