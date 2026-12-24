using Xunit;

namespace PdfPixel.PostScript.Test;

public class ErrorTests
{
    [Theory]
    [InlineData("errordict /configurationerror known", "true")]
    [InlineData("errordict /dictfull known", "true")]
    [InlineData("errordict /dictstackoverflow known", "true")]
    [InlineData("errordict /dictstackunderflow known", "true")]
    [InlineData("errordict /execstackoverflow known", "true")]
    [InlineData("errordict /interrupt known", "true")]
    [InlineData("errordict /invalidaccess known", "true")]
    [InlineData("errordict /invalidexit known", "true")]
    [InlineData("errordict /invalidfileaccess known", "true")]
    [InlineData("errordict /invalidfont known", "true")]
    [InlineData("errordict /invalidrestore known", "true")]
    [InlineData("errordict /ioerror known", "true")]
    [InlineData("errordict /limitcheck known", "true")]
    [InlineData("errordict /nocurrentpoint known", "true")]
    [InlineData("errordict /rangecheck known", "true")]
    [InlineData("errordict /stackoverflow known", "true")]
    [InlineData("errordict /stackunderflow known", "true")]
    [InlineData("errordict /syntaxerror known", "true")]
    [InlineData("errordict /timeout known", "true")]
    [InlineData("errordict /typecheck known", "true")]
    [InlineData("errordict /undefined known", "true")]
    [InlineData("errordict /undefinedfilename known", "true")]
    [InlineData("errordict /undefinedresource known", "true")]
    [InlineData("errordict /undefinedresult known", "true")]
    [InlineData("errordict /unmatchedmark known", "true")]
    [InlineData("errordict /unregistered known", "true")]
    [InlineData("errordict /VMerror known", "true")]
    [InlineData("errordict /handleerror known", "true")]
    [InlineData("systemdict /handleerror known", "true")]

    [InlineData("{1 0 idiv} stopped pop $error /errorname get", "1 0 /undefinedresult")]
    [InlineData("{1 0 idiv} stopped pop $error /command get", "1 0 --idiv--")]
    [InlineData("{1 0 idiv} stopped pop $error /newerror get", "1 0 true")]
    [InlineData("{end} stopped pop $error /errorname get", "/dictstackunderflow")]
    [InlineData("{/f {f 1} def f} stopped clear $error /errorname get", "/execstackoverflow")]
    [InlineData("{true exit} stopped pop $error /errorname get", "true /invalidexit")]
    [InlineData("{(a) noaccess 0 get} stopped pop $error /errorname get exch pop exch pop", "/invalidaccess")]
    [InlineData("{newpath currentpoint} stopped pop $error /errorname get", "/nocurrentpoint", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{[1] 1 get} stopped pop $error /errorname get exch pop exch pop", "/rangecheck")]
    [InlineData("{pop} stopped pop $error /errorname get", "/stackunderflow")]
    [InlineData("{true 1 add} stopped pop $error /errorname get", "true 1 /typecheck")]
    [InlineData("{nosuchname} stopped pop $error /errorname get", "/undefined", Skip = PostScriptProgram.UnknownNamesAccepted)]
    [InlineData("{1 counttomark} stopped pop $error /errorname get", "1 /unmatchedmark")]

    [InlineData("$error /newerror get $error /errorname get", "false null")]
    [InlineData("{1 stop} stopped $error /newerror get", "1 true false")]
    [InlineData("{1 2 true add} stopped $error /ostack get", "1 2 true true [1 2 true]")]
    [InlineData("{1 dict begin 1 dict begin end end end end} stopped $error /dstack get length countdictstack eq", "true true")]
    [InlineData("{true 1 add} stopped $error /estack get type", "true 1 true arraytype")]
    [InlineData("$error /recordstacks false put {true 1 add} stopped $error /ostack known", "true 1 true false")]
    [InlineData("{5 errordict /typecheck get exec} stopped $error /command get $error /errorname get", "true 5 /typecheck")]
    [InlineData("save {true 1 add} stopped pop pop pop restore $error /newerror get", "false")]
    [InlineData("{pop} stopped handleerror $error /newerror get", "true false")]
    [InlineData("errordict /handleerror {7} put handleerror", "7")]

    [InlineData("errordict /typecheck {pop pop pop 42} put 1 true add 5 add", "47")]
    [InlineData("errordict /typecheck {} put {1 true add 2} stopped", "1 true --add-- 2 false")]
    [InlineData("errordict /typecheck {pop pop pop 42} put 2 {1 true add} repeat", "42 42")]
    [InlineData("errordict /typecheck {pop pop pop exit} put {1 true add} loop 3", "3")]
    [InlineData("errordict /typecheck {stop} put {1 true add 2} stopped $error /newerror get", "1 true --add-- true false")]
    [InlineData("errordict /typecheck {{pop 1 0 idiv} stopped pop 9} put 1 true add", "1 true 1 0 9")]
    [InlineData("errordict /typecheck {pop pop pop 1 0 idiv} put {1 true add} stopped $error /errorname get", "1 0 true /undefinedresult")]
    [InlineData("errordict /typecheck {pop pop pop 42} put 5 {1} forall {exit} stopped $error /errorname get", "42 true /invalidexit")]
    [InlineData("errordict /execstackoverflow {pop 5 stop} put /f {f 1} def {f} stopped", "5 true")]
    [InlineData("errordict /syntaxerror {type} put (1 {2) cvx exec 8", "1 stringtype 8")]
    [InlineData("errordict /undefined {type} put (5 //nosuchname 6) cvx exec", "5 nametype 6")]
    [InlineData("save errordict /typecheck {pop pop pop 42} put restore {1 true add} stopped", "1 true true")]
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

    [InlineData("//nosuchname", "undefined", "ExecutableName: {nosuchname}")]
    [InlineData("{1 {//nosuchname}}", "undefined", "ExecutableName: {nosuchname}")]
    [InlineData("1 dict /a get", "undefined", "Operator: --get--")]
    [InlineData("/F /NoSuchCategory findresource", "undefined", "Operator: --findresource--")]

    [InlineData("/NoSuchResource /Generic findresource", "undefinedresource", "Operator: --findresource--")]

    [InlineData("1 0 idiv", "undefinedresult", "Operator: --idiv--")]

    [InlineData("1 counttomark", "unmatchedmark", "Operator: --counttomark--")]

    [InlineData("errordict /typecheck {1 0 idiv} put 1 true add", "undefinedresult", "Operator: --idiv--")]
    [InlineData("errordict /typecheck /add load put 1 true add", "typecheck", "Operator: --add--")]
    [InlineData("errordict /execstackoverflow {f 1} put /f {f 1} def f", "execstackoverflow", "Procedure(count=2, access=Normal)")]
    [InlineData("$error readonly pop true 1 add", "invalidaccess", "Operator: --.error--")]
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
