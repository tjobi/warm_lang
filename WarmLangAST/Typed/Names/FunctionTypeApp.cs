using System.Collections.Immutable;
using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class FunctionTypeApp : Function
{
    public List<Typ> TypeArguments { get; }
    public Function SpecializedFrom { get; }

    private static LocatableName FuncName(Function func, List<Typ> typeParams, TextLocation location)
    {
        var sb = new StringBuilder(func.Name);
        sb.Append('<');
        sb.AppendJoin(", ", typeParams);
        sb.Append('>');
        return new LocatableName(sb.ToString(), location);
    }
    public FunctionTypeApp(Function func,
                                     List<Typ> typeArguments, ImmutableArray<Parameter> parameters,
                                     TFun funcType, Typ returnType,
                                     TextLocation location)
    : base(FuncName(func, typeArguments, location), func.TypeParameters,
           parameters, funcType, returnType)
    {
        TypeArguments = typeArguments;
        SpecializedFrom = func;
    }

    public override string ToString()
    {
        return Name;
    }
}