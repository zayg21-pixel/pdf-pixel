using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Resources;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// The procedures the implementation dictionaries of the standard resource categories hold. Each one works on the category
/// whose dictionary is the current one, so a category with a copy of the dictionary has instances of its own.
/// </summary>
public partial class PostScriptEvaluator
{
    // A resource that a program has defined.
    private const int DefinedResourceStatus = 0;
    private const int UnknownResourceSize = -1;

    private static PostScriptToken FindCurrentCategory(PostScriptExecutionState state)
    {
        PostScriptToken? category = state.Dictionaries.FindValue(new PostScriptLiteralName(PostScriptResourceKeys.Category));

        if (category == null)
        {
            throw new PostScriptException(PostScriptError.Undefined, "no implementation dictionary of a resource category on the dictionary stack");
        }

        return category;
    }

    private static void DefineInstanceOperator(PostScriptExecutionState state)
    {
        PostScriptToken category = FindCurrentCategory(state);
        state.Stack.Ensure(2);
        PostScriptToken instance = state.Stack.Pop();
        PostScriptToken key = state.Stack.Pop();

        state.Stack.Push(state.Resources.Define(category, key, instance, state.IsGlobalAllocation));
    }

    private static void UndefineInstanceOperator(PostScriptExecutionState state)
    {
        PostScriptToken category = FindCurrentCategory(state);
        state.Resources.Undefine(category, state.Stack.Pop(), state.IsGlobalAllocation);
    }

    private static void FindInstanceOperator(PostScriptExecutionState state)
    {
        PostScriptToken category = FindCurrentCategory(state);
        PostScriptToken key = state.Stack.Pop();
        PostScriptToken? instance = state.Resources.Find(category, key, state.IsGlobalAllocation);

        if (instance == null)
        {
            throw new PostScriptException(PostScriptError.UndefinedResource, "resource not found: " + key);
        }

        state.Stack.Push(instance);
    }

    private static void InstanceStatusOperator(PostScriptExecutionState state)
    {
        PostScriptToken category = FindCurrentCategory(state);
        PostScriptToken key = state.Stack.Pop();
        bool exists = state.Resources.Find(category, key, state.IsGlobalAllocation) != null;

        if (exists)
        {
            state.Stack.Push(new PostScriptInteger(DefinedResourceStatus));
            state.Stack.Push(new PostScriptInteger(UnknownResourceSize));
        }

        state.Stack.Push(new PostScriptBoolean(exists));
    }

    private void InstanceForAllOperator(PostScriptExecutionState state)
    {
        PostScriptToken category = FindCurrentCategory(state);
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(3);
        PostScriptString buffer = PopWritableString(stack);
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
        PostScriptResourceTemplate template = new(stack.PopReadable<PostScriptString>().ToText());
        List<PostScriptToken> keys = FindResourceKeys(category, template, buffer.Length, state);

        // The procedure is executed with the dictionaries of the program that has passed it.
        PostScriptDictionary implementation = state.Dictionaries.Pop();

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
        state.Dictionaries.Push(implementation);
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
