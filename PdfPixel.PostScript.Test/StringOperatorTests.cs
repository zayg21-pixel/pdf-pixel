using Xunit;

namespace PdfPixel.PostScript.Test;

public class StringOperatorTests
{
    [Theory]
    [InlineData("4 string length", "4")]
    [InlineData("2 string 0 get", "0")]

    [InlineData("(abc\\n) length", "4")]
    [InlineData("() length", "0")]

    [InlineData("(abc) 1 get", "98")]
    [InlineData("(a) 0 get", "97")]

    [InlineData("/st (abc) def st 0 65 put st", "(Abc)")]

    [InlineData("(abcde) 1 3 getinterval", "(bcd)")]
    [InlineData("(abcde) 0 0 getinterval", "()")]
    [InlineData("(abc) 3 0 getinterval", "()")]
    [InlineData("/s (abc) def s 1 1 getinterval 0 65 put s", "(aAc)")]
    [InlineData("(abcdef) 1 4 getinterval 1 2 getinterval", "(cd)")]
    [InlineData("(abcdef) 2 3 getinterval dup length exch 1 get", "3 100")]
    [InlineData("(abcdef) 2 2 getinterval (cd) eq", "true")]
    [InlineData("(abcdef) 2 2 getinterval cvn", "/cd")]
    [InlineData("0 (abc) 1 2 getinterval {add} forall", "197")]
    [InlineData("(abc) readonly 0 1 getinterval wcheck", "false")]
    [InlineData("(1 2 add) cvx 0 3 getinterval exec", "1 2")]

    [InlineData("/st (abc) def st 1 (de) putinterval st", "(ade)")]
    [InlineData("/st (abc) def st 3 () putinterval st", "(abc)")]
    [InlineData("/st (abcdef) def st 2 3 getinterval 1 (XY) putinterval st", "(abcXYf)")]
    [InlineData("/st (abc) def st 0 (de) readonly putinterval st", "(dec)")]

    [InlineData("(abc) 5 string copy", "(abc)")]
    [InlineData("/st (12345) def (ab) st 2 3 getinterval copy st", "(ab) (12ab5)")]

    [InlineData("0 (abc) {add} forall", "294")]

    [InlineData("(abbc) (ab) anchorsearch", "(bc) (ab) true")]
    [InlineData("(abbc) (bb) anchorsearch", "(abbc) false")]
    [InlineData("(abbc) (bc) anchorsearch", "(abbc) false")]
    [InlineData("(abbc) (B) anchorsearch", "(abbc) false")]
    [InlineData("(ab) (abc) anchorsearch", "(ab) false")]
    [InlineData("/s (abc) def s (a) anchorsearch pop 0 65 put pop s", "(Abc)")]

    [InlineData("(abbc) (ab) search", "(bc) (ab) () true")]
    [InlineData("(abbc) (bb) search", "(c) (bb) (a) true")]
    [InlineData("(abbc) (bc) search", "() (bc) (ab) true")]
    [InlineData("(abbc) (B) search", "(abbc) false")]
    [InlineData("(ab) (abc) search", "(ab) false")]
    [InlineData("(abab) (b) search", "(ab) (b) (a) true")]
    [InlineData("(abab) (b) search pop pop pop (b) search", "() (b) (a) true")]
    [InlineData("/s (abc) def s (b) search pop pop 0 66 put pop s", "(aBc)")]

    [InlineData("(15 (St1) {1 2 add}) token", "(\\(St1\\) {1 2 add}) 15 true")]
    [InlineData("(\\(St1\\){1 2 add}) token", "({1 2 add}) (St1) true")]
    [InlineData("({1 2 add}) token", "() {1 2 add} true")]
    [InlineData("( ) token", "false")]
    [InlineData("() token", "false")]
    [InlineData("(% comment) token", "false")]
    [InlineData("(15  a) token", "( a) 15 true")]
    [InlineData("(/a/b) token", "(/b) /a true")]
    [InlineData("(/a b) token", "(b) /a true")]
    [InlineData("(add[) token", "([) add true")]
    [InlineData("([1]) token", "(1]) [ true")]
    [InlineData("({a{b}} c) token", "( c) {a {b}} true")]
    [InlineData("(<41> 1) token", "( 1) (A) true")]
    [InlineData("(1 {) token", "({) 1 true")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("-1 string")]
    [InlineData("2147483647 string")]

    [InlineData("(a) 1 get")]
    [InlineData("(abc) 0 1 getinterval 1 get")]

    [InlineData("(abc) 0 256 put")]
    [InlineData("(abc) readonly 0 65 put")]

    [InlineData("(abc) 2 2 getinterval")]
    [InlineData("(abc) 4 0 getinterval")]
    [InlineData("(abc) -1 1 getinterval")]
    [InlineData("(abc) 0 -1 getinterval")]
    [InlineData("(abc) 1 2147483647 getinterval")]
    [InlineData("(abc) 0 1.0 getinterval")]
    [InlineData("(abc) noaccess 0 1 getinterval")]
    [InlineData("1 dict 0 1 getinterval")]

    [InlineData("(abc) 2 (de) putinterval")]
    [InlineData("(abc) -1 (d) putinterval")]
    [InlineData("(abc) 0 [1] putinterval")]
    [InlineData("(abc) readonly 0 (d) putinterval")]
    [InlineData("(abc) 0 (d) noaccess putinterval")]

    [InlineData("(abc) 2 string copy")]

    [InlineData("(abc) 1 search")]
    [InlineData("(abc) noaccess (a) search")]

    [InlineData("/abc (a) anchorsearch")]
    [InlineData("(abc) (a) noaccess anchorsearch")]

    [InlineData("(\\(abc) token")]
    [InlineData("({1) token")]
    [InlineData("(}) token")]
    [InlineData("(1) noaccess token")]
    [InlineData("1 token")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
