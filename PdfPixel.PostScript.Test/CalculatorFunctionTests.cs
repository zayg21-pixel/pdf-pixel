using System.Linq;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class CalculatorFunctionTests
{
    [Theory]
    [InlineData("pop 3 4 add", 7f)]
    [InlineData("pop 3 4 sub", -1f)]
    [InlineData("pop 3 4 mul", 12f)]
    [InlineData("pop 3 2 div", 1.5f)]
    [InlineData("pop -5 2 idiv", -2f)]
    [InlineData("pop -5 3 mod", -2f)]
    [InlineData("pop -4.5 abs", 4.5f)]
    [InlineData("pop 4.5 neg", -4.5f)]
    [InlineData("pop -4.8 ceiling", -4f)]
    [InlineData("pop -4.8 floor", -5f)]
    [InlineData("pop 6.5 round", 7f)]
    [InlineData("pop -4.8 truncate", -4f)]
    [InlineData("pop 9 sqrt", 3f)]
    [InlineData("pop 30 sin", 0.5f)]
    [InlineData("pop 90 cos round", 0f)]
    [InlineData("pop -100 0 atan", 270f)]
    [InlineData("pop 9 0.5 exp", 3f)]
    [InlineData("pop 1 ln", 0f)]
    [InlineData("pop 100 log", 2f)]
    [InlineData("pop -47.8 cvi", -47f)]
    [InlineData("pop 5 cvr", 5f)]

    [InlineData("pop 4.0 4 eq", 1f)]
    [InlineData("pop 4 4 ne", 0f)]
    [InlineData("pop 4.2 4 gt", 1f)]
    [InlineData("pop 4 4 ge", 1f)]
    [InlineData("pop 4 4.2 lt", 1f)]
    [InlineData("pop 4.2 4 le", 0f)]
    [InlineData("pop 52 7 and", 4f)]
    [InlineData("pop 17 5 or", 21f)]
    [InlineData("pop 12 3 xor", 15f)]
    [InlineData("pop 52 not", -53f)]
    [InlineData("pop true false and", 0f)]
    [InlineData("pop true false or", 1f)]
    [InlineData("pop true true xor", 0f)]
    [InlineData("pop false not", 1f)]
    [InlineData("pop 7 3 bitshift", 56f)]
    [InlineData("pop 142 -3 bitshift", 17f)]
    [InlineData("pop 1 32 bitshift", 0f)]
    [InlineData("pop true", 1f)]
    [InlineData("pop false", 0f)]

    [InlineData("pop 3 4 pop", 3f)]
    [InlineData("pop 3 4 exch", 3f)]
    [InlineData("pop 3 dup add", 6f)]
    [InlineData("pop 3 4 2 copy add add add", 14f)]
    [InlineData("pop 5 6 1 index", 5f)]
    [InlineData("pop 1 2 3 3 -1 roll", 1f)]
    [InlineData("pop 1 2 3 3 1 roll", 2f)]

    [InlineData("pop 1 2 lt {4} if", 4f)]
    [InlineData("pop 1 2 gt {4} {5} ifelse", 5f)]
    [InlineData("pop true {false {1} {2} ifelse} if", 2f)]

    [InlineData("pop 16777217 16777216 sub", 1f)]
    [InlineData("pop 2147483647 1 add", 2147483648f)]
    public void Result(string program, float output) => Assert.Equal(output, PostScriptProgram.RunFunction(program, input: 0));

    [Theory]
    [InlineData("2 mul 1 add", 3f, 7f)]
    [InlineData("dup 0 lt {neg} if", -3f, 3f)]
    public void Input(string program, float input, float output) => Assert.Equal(output, PostScriptProgram.RunFunction(program, input));

    [Theory]
    [InlineData("3 array")]
    [InlineData("/a 1 def")]
    [InlineData("nosuchname")]
    public void Invalid(string program) => Assert.Null(PostScriptProgram.RunFunction(program, input: 0));

    [Fact]
    public void NestingLimit()
    {
        Assert.Equal(1, PostScriptProgram.RunFunction(Nest(100), input: 0));
        Assert.Null(PostScriptProgram.RunFunction(Nest(100000), input: 0));
    }

    private static string Nest(int depth)
        => string.Concat(Enumerable.Repeat("true {", depth)) + "1 add" + string.Concat(Enumerable.Repeat("} if ", depth));
}
