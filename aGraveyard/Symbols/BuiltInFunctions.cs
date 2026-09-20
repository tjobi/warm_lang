namespace WarmLangCompiler.Symbols;

using static WarmLangCompiler.Symbols.FunctionFactory;
public static class BuiltInFunctions
{
    public static readonly FunctionSymbol StdWrite = CreateBuiltinFunction("stdWrite", Typ.Void, new ParameterSymbol("toPrint", Typ.String, 0));
    public static readonly FunctionSymbol StdWriteC = CreateBuiltinFunction("stdWritec", Typ.Void, new ParameterSymbol("toPrint", Typ.Int, 0));
    public static readonly FunctionSymbol StdWriteLine = CreateBuiltinFunction("stdWriteLine", Typ.Void, new ParameterSymbol("toPrint", Typ.String, 0));
    public static readonly FunctionSymbol StdRead = CreateBuiltinFunction("stdRead", Typ.String);
    public static readonly FunctionSymbol StdClear = CreateBuiltinFunction("stdClear", Typ.Void);

    public static readonly FunctionSymbol StrLen = CreateBuiltinFunction("strLen", Typ.Int, new ParameterSymbol("s", Typ.String, 0));

    public static IEnumerable<FunctionSymbol> GetBuiltInFunctions()
    {
        yield return StdWrite;
        yield return StdWriteLine;
        yield return StdWriteC;
        yield return StdRead;
        yield return StrLen;
        yield return StdClear;
    }
    public static bool IsBuiltInFunction(this FunctionSymbol function)
    {
        foreach (var func in GetBuiltInFunctions())
            if (func == function)
                return true;
        return false;
    }
}