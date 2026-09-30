using System.Collections.Immutable;
using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class FunctionTypeApp : Function
{
    public List<Typ> TypeArguments { get; }
    public Function SpecializedFrom { get; }

    private static LocatableName FuncName(Function func, List<Typ> typeArgs, TextLocation location)
    {
        var sb = new StringBuilder();
        if (func.OwnerType is {} owner)
        {
            sb.Append(owner);
            sb.Append('.');
        }
        sb.Append(func.Name);
        sb.Append('<');
        sb.AppendJoin(", ", typeArgs);
        if (func.TypeParameters.Length > typeArgs.Count)
        {
            sb.Append(", ?");
            sb.AppendJoin(", ?", func.TypeParameters.Skip(typeArgs.Count).Select(tp => tp.Name));
        }
        sb.Append('>');
        return new LocatableName(sb.ToString(), location);
    }
    public FunctionTypeApp(Function func,
                           List<Typ> typeArguments, ImmutableArray<Parameter> parameters,
                           TFun funcType,
                           TextLocation location)
    : base(FuncName(func, typeArguments, location), func.TypeParameters,
           parameters, funcType, ownerType: func.OwnerType, isGlobal: func.IsGlobal)
    {
        TypeArguments = typeArguments;
        SpecializedFrom = func;
    }

    public override string ToString()
    {
        return Name;
    }
}