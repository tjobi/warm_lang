using WarmLangAST;
using WarmLangAST.Typed;
using WarmLangAST.Typs;
using WarmLangUtility;
using static WarmLangAST.Typed.Function.Factory;

using Typs = WarmLangAST.Typs.Typ.WithNoLocation;
namespace WarmLangCompiler.Builtins;

public static class BuiltInFunctions
{
    private static Parameter Parameter(string n, Typ t, int p) => new(new LocatableName(n, TextLocation.EmptyFile), t, p);

    public static readonly Function StdWrite = CreateBuiltinFunction("stdWrite", Typs.Void, Parameter("toPrint", Typs.String, 0));
    public static readonly Function StdWriteC = CreateBuiltinFunction("stdWritec", Typs.Void, Parameter("toPrint", Typs.Int, 0));
    public static readonly Function StdWriteLine = CreateBuiltinFunction("stdWriteLine", Typs.Void, Parameter("toPrint", Typs.String, 0));
    public static readonly Function StdRead = CreateBuiltinFunction("stdRead", Typs.String);
    public static readonly Function StdClear = CreateBuiltinFunction("stdClear", Typs.Void);

    public static readonly Function StrLen = CreateBuiltinFunction("strLen", Typs.Int, Parameter("s", Typs.String, 0));

    public static IEnumerable<Function> GetBuiltInFunctions()
    {
        yield return StdWrite;
        yield return StdWriteLine;
        yield return StdWriteC;
        yield return StdRead;
        yield return StrLen;
        yield return StdClear;
    }

    extension(Function function)
    {
        public bool IsBuiltInFunction()
        {
            foreach (var func in GetBuiltInFunctions())
                if (func == function)
                    return true;
            return false;
        }
    }
}