using System.Collections.Immutable;
using System.Text;
using WarmLangLexerParser;
using WarmLangUtility;

namespace WarmLangCompiler.Symbols;

public sealed class SpecializedFunctionSymbol : FunctionSymbol
{
    public List<Typ> TypeArguments { get; }
    public FunctionSymbol SpecializedFrom { get; }

    private static string FuncName(FunctionSymbol func, List<Typ> typeParams)
    {
        var sb = new StringBuilder(func.Name);
        sb.Append('<');
        sb.AppendJoin(", ", typeParams);
        sb.Append('>');
        return sb.ToString();
    }
    public SpecializedFunctionSymbol(FunctionSymbol func,
                                     List<Typ> typeArguments, ImmutableArray<ParameterSymbol> parameters,
                                     Typ funcType, Typ returnType,
                                     TextLocation location)
    : base(FuncName(func, typeArguments), func.TypeParameters,
           parameters, funcType, returnType, location)
    {
        TypeArguments = typeArguments;
        SpecializedFrom = func;
    }

    public override string ToString()
    {
        return Name;
    }
}