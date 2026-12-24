using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Resources;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

// TODO: [LOW] the resource operators do not execute the procedures of a category implementation dictionary, so a category
// a program defines works like the standard ones.
public partial class PostScriptEvaluator
{
    // A resource that a program has defined.
    private const int DefinedResourceStatus = 0;
    private const int UnknownResourceSize = -1;

    /// <summary>
    /// Gets the resources the evaluated programs have defined.
    /// </summary>
    public PostScriptResources Resources => _state.Resources;

    private void DefineFontValues()
    {
        DefineEncoding(PostScriptSystemNames.StandardEncoding, PostScriptEncodings.CreateStandardEncoding());
        DefineEncoding(PostScriptSystemNames.IsoLatin1Encoding, PostScriptEncodings.CreateIsoLatin1Encoding());

        // findfont is a procedure, so bind leaves its name as it is and a program can replace it.
        PostScriptProcedure findFont = new([new PostScriptBuiltInOperator(PostScriptSystemNames.FindFont)]);
        _systemDict.SetValue(PostScriptSystemNames.FindFont, findFont);
    }

    /// <summary>
    /// Defines an encoding every program can use, as a resource and as a name in systemdict.
    /// </summary>
    private void DefineEncoding(string name, PostScriptArray encoding)
    {
        encoding.SharedValue.IsGlobal = true;

        PostScriptToken resource = Resources.Define(
            PostScriptResourceCategory.Encoding.ToLiteralName(),
            new PostScriptLiteralName(name),
            encoding,
            isGlobal: true);
        _systemDict.SetValue(name, resource);
    }

    private static PostScriptToken PopResourceCategory(PostScriptExecutionState state)
    {
        PostScriptToken category = state.Stack.Pop();
        state.Resources.EnsureCategory(category);

        return category;
    }

    private static void FindResourceOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);
        PostScriptToken category = PopResourceCategory(state);
        PushResource(category, state);
    }

    private static void FindEncodingOperator(PostScriptExecutionState state)
        => PushResource(PostScriptResourceCategory.Encoding.ToLiteralName(), state);

    /// <summary>
    /// Replaces the key on the stack by its instance of a category.
    /// </summary>
    private static void PushResource(PostScriptToken category, PostScriptExecutionState state)
    {
        PostScriptToken key = state.Stack.Pop();
        PostScriptToken? instance = state.Resources.Find(category, key, state.IsGlobalAllocation);

        if (instance == null)
        {
            throw new PostScriptException(PostScriptError.UndefinedResource, "resource not found: " + key);
        }

        state.Stack.Push(instance);
    }

    private static void FindFontOperator(PostScriptExecutionState state)
    {
        PostScriptToken key = state.Stack.Pop();
        PostScriptToken? font = state.Resources.Find(PostScriptResourceCategory.Font.ToLiteralName(), key, state.IsGlobalAllocation);

        if (font == null)
        {
            throw new PostScriptException(PostScriptError.InvalidFont, "font not found: " + key);
        }

        state.Stack.Push(font);
    }

    private static void UndefineFontOperator(PostScriptExecutionState state)
        => state.Resources.Undefine(PostScriptResourceCategory.Font.ToLiteralName(), state.Stack.Pop(), state.IsGlobalAllocation);

    private void DefineFontOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);
        PostScriptToken font = state.Stack.Pop();
        PostScriptToken key = state.Stack.Pop();

        if (font is not PostScriptDictionary)
        {
            EnsureUnsupportedResult(font);
            state.Stack.Push(font);
            return;
        }

        state.Stack.Push(state.Resources.Define(PostScriptResourceCategory.Font.ToLiteralName(), key, font, state.IsGlobalAllocation));
    }

    private static void DefineResourceOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(3);
        PostScriptToken category = PopResourceCategory(state);
        PostScriptToken instance = state.Stack.Pop();
        PostScriptToken key = state.Stack.Pop();
        PostScriptToken? instanceType = state.Resources.FindInstanceType(category);

        if (instanceType != null && !GetTypeName(instance).EqualsToken(instanceType))
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "wrong type of a resource of the category " + category + ": " + instance);
        }

        state.Stack.Push(state.Resources.Define(category, key, instance, state.IsGlobalAllocation));
    }

    private static void UndefineResourceOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);
        PostScriptToken category = PopResourceCategory(state);
        PostScriptToken key = state.Stack.Pop();

        state.Resources.Undefine(category, key, state.IsGlobalAllocation);
    }

    private static void ResourceStatusOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);
        PostScriptToken category = PopResourceCategory(state);
        PostScriptToken key = state.Stack.Pop();
        bool exists = state.Resources.Find(category, key, state.IsGlobalAllocation) != null;

        if (exists)
        {
            state.Stack.Push(new PostScriptInteger(DefinedResourceStatus));
            state.Stack.Push(new PostScriptInteger(UnknownResourceSize));
        }

        state.Stack.Push(new PostScriptBoolean(exists));
    }

    private void ResourceForAllOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(4);
        PostScriptToken category = PopResourceCategory(state);
        PostScriptString buffer = PopWritableString(stack);
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
        PostScriptResourceTemplate template = new(stack.PopReadable<PostScriptString>().ToText());
        List<PostScriptToken> keys = FindResourceKeys(category, template, buffer.Length, state);

        state.LoopDepth++;
        foreach (PostScriptToken key in keys)
        {
            // The procedure gets a name as a string, any other key itself.
            stack.Push((key is PostScriptLiteralName name) ? buffer.CopyFrom(PostScriptString.FromText(name.Name)) : key);

            if (!ExecuteIteration(procedure, state))
            {
                break;
            }
        }

        state.EndLoop();
    }

    /// <summary>
    /// Returns the visible keys of a category a template matches. Throws when a name is too long.
    /// </summary>
    private static List<PostScriptToken> FindResourceKeys(
        PostScriptToken category,
        PostScriptResourceTemplate template,
        int maximumNameLength,
        PostScriptExecutionState state)
    {
        List<PostScriptToken> keys = [];

        foreach (PostScriptToken key in state.Resources.GetInstances(category, state.IsGlobalAllocation).Entries.Keys)
        {
            if (template.IsMatch(key))
            {
                if (key is PostScriptLiteralName name && name.Name.Length > maximumNameLength)
                {
                    throw new PostScriptException(PostScriptError.RangeCheck, "resource name is longer than the string to copy it into: " + key);
                }

                keys.Add(key);
            }
        }

        return keys;
    }
}
