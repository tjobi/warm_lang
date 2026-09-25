using System.Collections.Immutable;
using WarmLangAST.Typs;
using static WarmLangAST.Typs.Typ.WithNoLocation;
namespace WarmLangCompiler.ILGen;
public static class EmitterTypeSymbolHelpers
{
    private static readonly Typ _cilBaseType = Name("object");
    private static readonly Typ _closureType = Name("wl-closure");
    public static readonly Typ CILListBase = List(TypParameter("T"));
    private static readonly ImmutableDictionary<Typ, string> _toCIL = new (Typ, string)[]
    {
        (Int, "System.Int32"),       (Bool, "System.Boolean"), 
        (TypString, "System.String"),   (TypVoid, "System.Void"), 
        (_cilBaseType, "System.Object"),        (_closureType, "System.ValueType"),
        (CILListBase, "System.Collections.Generic.List`1")
    }.ToImmutableDictionary(tuple => tuple.Item1, tuple => tuple.Item2);
    private static readonly ImmutableDictionary<string,Typ> _fromCIL = _toCIL.ToImmutableDictionary(entry => entry.Value, entry => entry.Key);

    public static Typ FromCilName(string name) => _fromCIL[name];
    public static IEnumerable<Typ> BuiltInTypes() => _toCIL.Select(t => t.Key);

    public static Typ CILBaseTypeSymbol => _cilBaseType;
    public static Typ CILClosureType => _closureType;

    private static readonly string[] EMPTY_CIL_PARAM_NAMES = Array.Empty<string>();
    public static string[] GetCilParamNames() => EMPTY_CIL_PARAM_NAMES;
    
    public static string[] GetCilParamNames(params Typ[] types)
    {
        var res = new string[types.Length];
        for (int i = 0; i < types.Length; i++)
        {
            res[i] = types[i].ToCilName();
        }
        return res;
    }

    public static string ToCilName(this Typ type) => _toCIL[type.AsRecognisedType()];

    public static Typ AsRecognisedType(this Typ type) => type;
}