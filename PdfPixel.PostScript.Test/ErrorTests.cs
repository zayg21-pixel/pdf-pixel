using Xunit;

namespace PdfPixel.PostScript.Test;

public class ErrorTests
{
    [Theory]
    [InlineData("errordict /configurationerror known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /dictfull known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /dictstackoverflow known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /dictstackunderflow known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /execstackoverflow known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /interrupt known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /invalidaccess known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /invalidexit known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /invalidfileaccess known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /invalidfont known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /invalidrestore known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /ioerror known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /limitcheck known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /nocurrentpoint known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /rangecheck known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /stackoverflow known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /stackunderflow known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /syntaxerror known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /timeout known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /typecheck known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /undefined known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /undefinedfilename known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /undefinedresource known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /undefinedresult known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /unmatchedmark known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /unregistered known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /VMerror known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("errordict /handleerror known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /handleerror known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("{1 0 idiv} stopped pop $error /errorname get", "1 0 /undefinedresult", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 0 idiv} stopped pop $error /command get", "1 0 --idiv--", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 0 idiv} stopped pop $error /newerror get", "1 0 true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{end} stopped pop $error /errorname get", "/dictstackunderflow", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{/f {f 1} def f} stopped clear $error /errorname get", "/execstackoverflow", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{true exit} stopped pop $error /errorname get", "true /invalidexit", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{(a) noaccess 0 get} stopped pop $error /errorname get exch pop exch pop", "/invalidaccess", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{newpath currentpoint} stopped pop $error /errorname get", "/nocurrentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{[1] 1 get} stopped pop $error /errorname get exch pop exch pop", "/rangecheck", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{pop} stopped pop $error /errorname get", "/stackunderflow", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{true 1 add} stopped pop $error /errorname get", "true 1 /typecheck", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{nosuchname} stopped pop $error /errorname get", "/undefined", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 counttomark} stopped pop $error /errorname get", "1 /unmatchedmark", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("end", "dictstackunderflow", "Operator: --end--")]

    [InlineData("/f {f 1} def f", "execstackoverflow", "Procedure(count=2, access=Normal)")]

    [InlineData("(a) noaccess 0 get", "invalidaccess", "Operator: --get--")]
    [InlineData("true {1} noaccess if", "invalidaccess", "Operator: --if--")]
    [InlineData("/f {1} noaccess def f", "invalidaccess", "Procedure(count=1, access=NoAccess)")]

    [InlineData("exit", "invalidexit", "Operator: --exit--")]
    [InlineData("{{exit} stopped {end} if} loop", "dictstackunderflow", "Operator: --end--")]

    [InlineData("save [1] exch restore", "invalidrestore", "Operator: --restore--")]

    [InlineData("2147483647 array", "limitcheck", "Operator: --array--")]
    [InlineData("(1e400) cvr", "limitcheck", "Operator: --cvr--")]
    [InlineData("1e400", "limitcheck", "File")]

    [InlineData("[1] 1 get", "rangecheck", "Operator: --get--")]
    [InlineData("-1 sqrt", "rangecheck", "Operator: --sqrt--")]
    [InlineData("0 ln", "rangecheck", "Operator: --ln--")]
    [InlineData("0 log", "rangecheck", "Operator: --log--")]

    [InlineData("pop", "stackunderflow", "Operator: --pop--")]
    [InlineData("true {pop} if", "stackunderflow", "Operator: --pop--")]

    [InlineData("{1", "syntaxerror", "File")]
    [InlineData("(1 {2) cvx exec", "syntaxerror", "String: \"1 {2\"")]
    [InlineData("({2) token", "syntaxerror", "Operator: --token--")]

    [InlineData("true 1 add", "typecheck", "Operator: --add--")]
    [InlineData("(abc) cvi", "typecheck", "Operator: --cvi--")]

    [InlineData("1 dict /a get", "undefined", "Operator: --get--")]
    [InlineData("/F /NoSuchCategory findresource", "undefined", "Operator: --findresource--")]

    [InlineData("/NoSuchResource /Generic findresource", "undefinedresource", "Operator: --findresource--")]

    [InlineData("1 0 idiv", "undefinedresult", "Operator: --idiv--")]

    [InlineData("1 counttomark", "unmatchedmark", "Operator: --counttomark--")]
    public void Error(string program, string errorName, string command)
    {
        PostScriptException error = Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));

        Assert.Equal(errorName, error.ErrorName);
        Assert.Equal(command, error.Command?.ToString());
    }

    [Fact]
    public void Message()
    {
        PostScriptException error = Assert.Throws<PostScriptException>(() => PostScriptProgram.Run("true 1 add"));

        Assert.Equal("typecheck: expected PostScriptNumber, got Boolean: true (Operator: --add--)", error.Message);
    }
}
