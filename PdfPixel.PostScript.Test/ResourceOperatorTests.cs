using Xunit;

namespace PdfPixel.PostScript.Test;

public class ResourceOperatorTests
{
    [Theory]
    [InlineData("/F 5 /Generic defineresource", "5")]

    [InlineData("/F 5 /Generic defineresource pop /F /Generic findresource", "5")]

    [InlineData("/F 5 /Generic defineresource pop /F /Generic undefineresource /F /Generic resourcestatus", "false")]
    [InlineData("/NoSuchResource /Generic undefineresource", "")]

    [InlineData("/F 5 /Generic defineresource pop /F /Generic resourcestatus exch pop", "0 true")]
    [InlineData("/NoSuchResource /Generic resourcestatus", "false")]

    [InlineData("/F 5 /Generic defineresource pop (F) {length} 10 string /Generic resourceforall", "1")]
    [InlineData("(NoSuchResource) {length} 20 string /Generic resourceforall", "")]
    [InlineData("/Abcdef 5 /Generic defineresource pop (A?c*f) {} 9 string /Generic resourceforall", "(Abcdef)")]
    [InlineData("/abab 5 /Generic defineresource pop (*ab) {} 9 string /Generic resourceforall", "(abab)")]
    [InlineData("/Abcdef 5 /Generic defineresource pop (A\\\\*) {} 9 string /Generic resourceforall", "")]
    [InlineData("(A*) 5 /Generic defineresource pop (A\\\\*) {} 9 string /Generic resourceforall", "(A*)")]
    [InlineData("7 5 /Generic defineresource pop (*) {} 9 string /Generic resourceforall", "7")]
    [InlineData("7 5 /Generic defineresource pop (?) {} 9 string /Generic resourceforall", "")]
    [InlineData("/F 5 /Generic defineresource pop /G 5 /Generic defineresource pop (*) {pop 1 exit} 9 string /Generic resourceforall 2", "1 2")]
    [InlineData("/F 5 /Generic defineresource pop true setglobal (F) {} 9 string /Generic resourceforall", "")]
    [InlineData("true setglobal /F 5 /Generic defineresource pop false setglobal /F 6 /Generic defineresource pop (F) {} 9 string /Generic resourceforall", "(F)")]
    [InlineData("(Fon?) {} 9 string /Category resourceforall", "(Font)")]

    [InlineData("true setglobal /F 5 /Generic defineresource pop false setglobal /F /Generic findresource", "5")]
    [InlineData("/F 5 /Generic defineresource pop true setglobal /F /Generic resourcestatus", "false")]
    [InlineData("true setglobal /F 5 /Generic defineresource pop false setglobal /F 6 /Generic defineresource pop /F /Generic findresource true setglobal /F /Generic findresource", "6 5")]
    [InlineData("true setglobal /F 5 /Generic defineresource pop false setglobal /F 6 /Generic defineresource pop /F /Generic undefineresource /F /Generic findresource", "5")]
    [InlineData("/F 6 /Generic defineresource pop true setglobal /F 5 /Generic defineresource pop false setglobal /F /Generic findresource", "5")]
    [InlineData("/F 6 /Generic defineresource pop true setglobal /F /Generic undefineresource false setglobal /F /Generic resourcestatus", "false")]
    [InlineData("save true setglobal /F 5 /Generic defineresource pop false setglobal /G 6 /Generic defineresource pop restore /F /Generic findresource /G /Generic resourcestatus", "5 false")]
    [InlineData("save true setglobal /F 5 /Generic defineresource pop false setglobal /F 6 /Generic defineresource pop restore /F /Generic findresource", "5")]

    [InlineData("/Font /Category resourcestatus", "0 -1 true")]
    [InlineData("/Font /Category findresource /InstanceType get cvlit", "/dicttype")]
    [InlineData("true setglobal /C /Generic /Category findresource dup length 1 add dict copy /Category defineresource /Category get false setglobal /F 5 /C defineresource pop /F /C findresource", "/C 5")]
    [InlineData("save true setglobal /C /Generic /Category findresource dup length 1 add dict copy /Category defineresource pop false setglobal /F 5 /C defineresource pop restore /F /C resourcestatus /F 6 /C defineresource", "false 6")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("/F 5 /NoSuchCategory defineresource")]
    [InlineData("/F 5 /Font defineresource")]
    [InlineData("null 5 /Generic defineresource")]
    [InlineData("1 array true setglobal /F exch /Generic defineresource")]
    [InlineData("/C 1 dict /Category defineresource")]
    [InlineData("true setglobal /C 5 /Category defineresource")]

    [InlineData("/F /NoSuchCategory undefineresource")]
    [InlineData("/F /NoSuchCategory resourcestatus")]
    [InlineData("(*) {} 9 string /NoSuchCategory resourceforall")]
    [InlineData("/Abcdef 5 /Generic defineresource pop (A*) {} 3 string /Generic resourceforall")]
    [InlineData("/Abcdef 5 /Generic defineresource pop (A*) {} 9 string readonly /Generic resourceforall")]

    [InlineData("/NoSuchResource /Generic findresource")]
    [InlineData("/F /NoSuchCategory findresource")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
