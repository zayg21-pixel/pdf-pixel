using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Resources;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

/// <summary>
/// The resource operators. What they do is up to the procedures in the implementation dictionary of the category.
/// </summary>
public partial class PostScriptEvaluator
{
    // The type of the fonts whose programs can be evaluated.
    private const int Type1FontType = 1;

    /// <summary>
    /// Gets the resources the evaluated programs have defined.
    /// </summary>
    public PostScriptResources Resources => _state.Resources;

    private void DefineFontValues()
    {
        DefineEncoding(PostScriptSystemNames.StandardEncoding, PostScriptEncodings.StandardEncoding);
        DefineEncoding(PostScriptSystemNames.IsoLatin1Encoding, PostScriptEncodings.IsoLatin1Encoding);

        PostScriptInteger fontType = new(Type1FontType);
        Resources.Define(PostScriptResourceCategory.FontType.ToLiteralName(), fontType, fontType, isGlobal: true);

        DefineProcedure(PostScriptOperator.FindFont);
    }

    /// <summary>
    /// Defines an encoding every program can use, as a resource and as a name in systemdict.
    /// </summary>
    private void DefineEncoding(string name, PostScriptToken encoding)
    {
        PostScriptLiteralName key = new(name);

        Resources.Define(PostScriptResourceCategory.Encoding.ToLiteralName(), key, encoding, isGlobal: true);
        _systemDict.SetValue(key, encoding);
    }

    private void DefineResourceOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(3);
        PostScriptToken category = state.Stack.Peek();
        PostScriptToken instance = state.Stack[state.Stack.Count - 2];
        PostScriptToken? instanceType = state.Resources.GetCategory(category).Find(PostScriptResourceKeys.InstanceType);

        if (instanceType != null && !GetTypeName(instance).EqualsToken(instanceType))
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "wrong type of a resource of the category " + category + ": " + instance);
        }

        ExecuteResourceProcedure(PostScriptResourceKeys.DefineResource, state);
    }

    private void DefineFontOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);

        if (state.Stack.Peek() is not PostScriptDictionary)
        {
            // Recovery case: the name an unknown operator has left is not a font, so nothing is defined.
            PostScriptToken font = state.Stack.Pop();
            EnsureUnsupportedResult(font);
            state.Stack.Pop();
            state.Stack.Push(font);
            return;
        }

        state.Stack.Push(PostScriptResourceCategory.Font.ToLiteralName());
        DefineResourceOperator(state);
    }

    private void UndefineFontOperator(PostScriptExecutionState state)
    {
        state.Stack.Push(PostScriptResourceCategory.Font.ToLiteralName());
        ExecuteResourceProcedure(PostScriptResourceKeys.UndefineResource, state);
    }

    private void FindFontOperator(PostScriptExecutionState state)
    {
        state.Stack.Push(PostScriptResourceCategory.Font.ToLiteralName());

        try
        {
            ExecuteResourceProcedure(PostScriptResourceKeys.FindResource, state);
        }
        catch (PostScriptException error) when (error.Error == PostScriptError.UndefinedResource)
        {
            throw new PostScriptException(PostScriptError.InvalidFont, error.Message);
        }
    }

    private void FindEncodingOperator(PostScriptExecutionState state)
    {
        state.Stack.Push(PostScriptResourceCategory.Encoding.ToLiteralName());
        ExecuteResourceProcedure(PostScriptResourceKeys.FindResource, state);
    }

    /// <summary>
    /// Executes a procedure of the category on the operand stack. When it fails, both stacks are as before
    /// and the error is the one of the resource operator.
    /// </summary>
    private void ExecuteResourceProcedure(string procedureKey, PostScriptExecutionState state)
    {
        PostScriptToken[] operands = state.Stack.TakeSnapshot();
        PostScriptDictionary[] dictionaries = state.Dictionaries.TakeSnapshot();
        PostScriptException? outerError = state.Error;
        PostScriptException? error;

        state.Error = null;

        try
        {
            ExecuteCategoryProcedure(procedureKey, state);
            error = (state.Status == PostScriptExecutionStatus.Stop) ? state.Error : null;
        }
        catch (PostScriptException exception)
        {
            error = exception;
        }

        state.Error = outerError;

        if (error != null)
        {
            state.Stack.RestoreSnapshot(operands);
            state.Dictionaries.RestoreSnapshot(dictionaries);
            state.Status = PostScriptExecutionStatus.Running;

            throw error;
        }
    }

    /// <summary>
    /// Removes the category from the operand stack and executes one of its procedures, with its implementation dictionary
    /// as the current one.
    /// </summary>
    private void ExecuteCategoryProcedure(string procedureKey, PostScriptExecutionState state)
    {
        PostScriptToken category = state.Stack.Pop();
        PostScriptDictionary implementation = state.Resources.GetCategory(category);
        PostScriptToken? procedure = implementation.Find(procedureKey);

        if (procedure == null)
        {
            throw new PostScriptException(PostScriptError.Undefined, "resource category " + category + " has no procedure " + procedureKey);
        }

        state.Dictionaries.Push(implementation);

        try
        {
            ProcessObject(procedure, state);
        }
        finally
        {
            state.Dictionaries.Pop();
        }
    }
}
