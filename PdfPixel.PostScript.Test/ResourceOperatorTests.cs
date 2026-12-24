using System;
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

    [InlineData("/F 5 /Generic defineresource pop (F) {length} 10 string /Generic resourceforall", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(NoSuchResource) {length} 20 string /Generic resourceforall", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/Perceptual findcolorrendering type exch type", "booleantype nametype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/CIDInit /ProcSet findresource /beginbfchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /beginbfrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /begincidchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /begincidrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /begincmap known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /begincodespacerange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /beginnotdefchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /beginnotdefrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /beginrearrangedfont known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /beginusematrix known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endbfchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endbfrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endcidchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endcidrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endcmap known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endcodespacerange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endnotdefchar known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endnotdefrange known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endrearrangedfont known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /endusematrix known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /StartData known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /usecmap known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/CIDInit /ProcSet findresource /usefont known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/BitmapFontInit /ProcSet findresource /addglyph known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/BitmapFontInit /ProcSet findresource /removeall known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/BitmapFontInit /ProcSet findresource /removeglyphs known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/ColorRendering /ProcSet findresource /GetHalftoneName known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/ColorRendering /ProcSet findresource /GetPageDeviceName known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/ColorRendering /ProcSet findresource /GetSubstituteCRD known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/Trapping /ProcSet findresource /currenttrapparams known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/Trapping /ProcSet findresource /settrapparams known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/Trapping /ProcSet findresource /settrapzone known", "true", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("/F 5 /NoSuchCategory defineresource")]

    [InlineData("/NoSuchResource /Generic findresource")]
    [InlineData("/F /NoSuchCategory findresource")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
