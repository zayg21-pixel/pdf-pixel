using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const int LanguageLevel = 3;

    // Programs convert it to a number, 3010 and higher stand for LanguageLevel 3.
    private const string Version = "3010";
    private const string Product = "PdfPixel";
    private const int Revision = 1;
    private const int SerialNumber = 0;

    private const int MaximumJobNameLength = 100;

    private void DefineSystemValues()
    {
        _systemDict.SetValue(PostScriptSystemNames.LanguageLevel, new PostScriptInteger(LanguageLevel));
        _systemDict.SetValue(PostScriptSystemNames.Version, CreateSystemText(Version));
        _systemDict.SetValue(PostScriptSystemNames.Product, CreateSystemText(Product));
        _systemDict.SetValue(PostScriptSystemNames.Revision, new PostScriptInteger(Revision));
        _systemDict.SetValue(PostScriptSystemNames.SerialNumber, new PostScriptInteger(SerialNumber));
    }

    /// <summary>
    /// Creates the user parameters of the PostScript Language Reference, Table C.1, with their default values.
    /// The limits of caches are 0, as there are no caches.
    /// </summary>
    private static PostScriptDictionary CreateUserParameters()
    {
        PostScriptDictionary parameters = new();

        parameters.SetValue(PostScriptUserParameter.AccurateScreens.ToLiteralName(), new PostScriptBoolean(false));
        parameters.SetValue(PostScriptUserParameter.HalftoneMode.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.IdiomRecognition.ToLiteralName(), new PostScriptBoolean(false));
        parameters.SetValue(PostScriptUserParameter.JobName.ToLiteralName(), CreateSystemText(string.Empty));
        parameters.SetValue(PostScriptUserParameter.MaxDictStack.ToLiteralName(), new PostScriptInteger(int.MaxValue));
        parameters.SetValue(PostScriptUserParameter.MaxExecStack.ToLiteralName(), new PostScriptInteger(PostScriptExecutionStack.MaximumCount));
        parameters.SetValue(PostScriptUserParameter.MaxFontItem.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MaxFormItem.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MaxLocalVM.ToLiteralName(), new PostScriptInteger(int.MaxValue));
        parameters.SetValue(PostScriptUserParameter.MaxOpStack.ToLiteralName(), new PostScriptInteger(int.MaxValue));
        parameters.SetValue(PostScriptUserParameter.MaxPatternItem.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MaxScreenItem.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MaxSuperScreen.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MaxUPathItem.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.MinFontCompress.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.VMReclaim.ToLiteralName(), new PostScriptInteger(0));
        parameters.SetValue(PostScriptUserParameter.VMThreshold.ToLiteralName(), new PostScriptInteger(DefaultMemoryThreshold));

        return parameters;
    }

    /// <summary>
    /// Creates a string every program can read and store, and none can change.
    /// </summary>
    private static PostScriptToken CreateSystemText(string text)
    {
        PostScriptString systemText = PostScriptString.FromText(text);
        systemText.SharedValue.IsGlobal = true;

        return systemText.WithAccess(PostScriptAccess.ReadOnly);
    }

    private static void CurrentUserParametersOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary parameters = state.Allocate(new PostScriptDictionary());
        parameters.CopyFrom(state.UserParameters);

        state.Stack.Push(parameters);
    }

    /// <summary>
    /// Changes the parameters a dictionary holds, all of them or, when one has an invalid value, none.
    /// </summary>
    private static void SetUserParametersOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary changes = state.Stack.PopReadable<PostScriptDictionary>();
        PostScriptDictionary validChanges = new();

        foreach (KeyValuePair<PostScriptToken, PostScriptToken> entry in changes.Entries)
        {
            PostScriptToken? currentValue = state.UserParameters.Find(entry.Key);

            // Unknown parameters are ignored.
            if (currentValue != null && entry.Key is PostScriptLiteralName key)
            {
                validChanges.SetValue(key, GetParameterValue(key.Name, entry.Value, currentValue));
            }
        }

        state.UserParameters.CopyFrom(validChanges);
    }

    /// <summary>
    /// Returns the value a user parameter gets when a program sets it.
    /// </summary>
    private static PostScriptToken GetParameterValue(string key, PostScriptToken value, PostScriptToken currentValue)
    {
        if (value.GetType() != currentValue.GetType())
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "wrong type of the user parameter " + key + ": " + value);
        }

        switch (key)
        {
            case nameof(PostScriptUserParameter.JobName):
            {
                return CreateJobName((PostScriptString)value);
            }
            case nameof(PostScriptUserParameter.MaxExecStack):
            {
                // The limit is fixed, so it is the nearest value to any other.
                return currentValue;
            }
            case nameof(PostScriptUserParameter.VMReclaim):
            {
                int mode = ((PostScriptInteger)value).IntegerValue;
                return new PostScriptInteger(Math.Min(Math.Max(mode, MinimumReclaimMode), 0));
            }
            case nameof(PostScriptUserParameter.VMThreshold):
            {
                return CreateMemoryThreshold(((PostScriptInteger)value).IntegerValue);
            }
            default:
            {
                return value;
            }
        }
    }

    // A null character ends the string.
    private static PostScriptToken CreateJobName(PostScriptString value)
    {
        value.EnsureAccess(PostScriptAccessOperation.Read);

        string text = value.ToText();
        int nullIndex = text.IndexOf('\0');
        int length = Math.Min((nullIndex < 0) ? text.Length : nullIndex, MaximumJobNameLength);

        return CreateSystemText(text.Substring(0, length));
    }
}
