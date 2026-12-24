using Xunit;

namespace PdfPixel.PostScript.Test;

public class SyntaxTests
{
    [Theory]
    [InlineData("123 -98 43445 0 +17", "123 -98 43445 0 17")]
    [InlineData("-.002 34.5 -3.62 123.6e10 1E-5 -1. 0.0", "-0.002 34.5 -3.62 1.236E+12 1E-05 -1.0 0.0")]
    [InlineData("8#1777 16#FFFE 2#1000", "1023 65534 8")]
    [InlineData("36#zZ", "1295")]
    [InlineData("16#FFFFFFFF", "-1")]
    [InlineData("2147483647 2147483648", "2147483647 2147483648.0")]

    [InlineData("(This is a string)", "(This is a string)")]
    [InlineData("(balanced (parentheses) are fine)", "(balanced \\(parentheses\\) are fine)")]
    [InlineData("(\\101\\102)", "(AB)")]
    [InlineData("(\\53)", "(+)")]
    [InlineData("(a\\(b\\)\\\\)", "(a\\(b\\)\\\\)")]
    [InlineData("(\\n\\r\\t\\b\\f)", "(\n\r\t\b\f)")]
    [InlineData("(two \\\nlines)", "(two lines)")]
    [InlineData("(two \\\r\nlines)", "(two lines)")]
    [InlineData("(a\rb\r\nc\nd)", "(a\nb\nc\nd)")]
    [InlineData("(\\0533)", "(+3)")]
    [InlineData("(a\\qb)", "(aqb)")]

    [InlineData("<901fa3> length", "3")]
    [InlineData("<41 42>", "(AB)")]
    [InlineData("<414>", "(A@)")]

    [InlineData("<~87cURDZ~>", "(Hello)")]
    [InlineData("<~87 cUR\nDZ~>", "(Hello)")]
    [InlineData("<~z~> length", "4")]
    [InlineData("<~zz87cUR~> length", "12")]
    [InlineData("<~~>", "()")]
    [InlineData("<~!!~> 0 get", "0")]
    [InlineData("<~s8W-!~> {} forall", "255 255 255 255")]
    [InlineData("<~rr~> {} forall", "255")]
    [InlineData("1<~87cURDZ~>2", "1 (Hello) 2")]

    [InlineData("/abc /Offset /$$ /23A /13-456 /a.b /@pattern", "/abc /Offset /$$ /23A /13-456 /a.b /@pattern")]
    [InlineData("/ length", "0")]
    [InlineData("/a 1 def /A 2 def a A", "1 2")]

    [InlineData("/a 5 def /f {//a} def /a 6 def f", "5")]
    [InlineData("/a 5 def /f {//a {//a}} def /a 6 def /f load", "{5 {5}}")]
    [InlineData("/a 5 def //a [//a]", "5 [5]")]
    [InlineData("/a 5 def {/a 7 def //a} exec a", "5 7")]
    [InlineData("/a 5 def /a 7 def {//a}", "{7}")]
    [InlineData("/p {1} def {//p}", "{{1}}")]
    [InlineData("/p {1 2} def //p", "{1 2}")]
    [InlineData("/p {1 2} def /q {//p exec} def q add", "3")]
    [InlineData("/s (1 2 add) cvx def //s", "3")]
    [InlineData("1 2 //add", "3")]
    [InlineData("/a 5 def (//a) token", "() 5 true")]
    [InlineData("/a 5 def (//a) cvx exec", "5")]
    [InlineData("/a 5 def true setpacking {//a {//a}} dup type exch 1 get type", "packedarraytype packedarraytype")]

    [InlineData("{add 2 div}", "{add 2 div}")]
    [InlineData("{1 {2 3} 4} length", "3")]

    [InlineData("1 % comment\n2", "1 2")]
    [InlineData("1%comment\n2", "1 2")]
    [InlineData("(%not a comment)", "(%not a comment)")]

    [InlineData("1 dict begin /true 5 def true end", "5")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("16#100000000")]
    [InlineData("1e400")]

    [InlineData("(abc")]

    [InlineData("<4x>")]
    [InlineData("<41")]

    [InlineData("<~5~>")]
    [InlineData("<~vvv~>")]
    [InlineData("<~87z~>")]
    [InlineData("<~s8W-\"~>")]
    [InlineData("<~87cUR")]
    [InlineData("<~87cUR~")]
    [InlineData("<~87cUR>")]

    [InlineData("//nosuchname")]
    [InlineData("{1 //nosuchname}")]
    [InlineData("// a")]

    [InlineData("{1")]
    [InlineData("1 }")]

    [InlineData("nosuchname", Skip = PostScriptProgram.UnknownNamesAccepted)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
