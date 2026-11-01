using System.Collections.Immutable;
using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public abstract class OwnedFunction(
    LocatableName name, ImmutableArray<TParameter>? typeParameters,
    ImmutableArray<Parameter> parameters, TFun fType, Typ ownerType, bool isGlobal = true)
 : Function(name, typeParameters, parameters, fType, isGlobal: isGlobal)
{
    public Typ OwnerType { get; } = ownerType;

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append(OwnerType); sb.Append('.'); sb.Append(Name);
        if (TypeParameters.Length > 0)
        {
            sb.Append('<');
            sb.Append(string.Join(", ", TypeParameters));
            sb.Append('>');
        }
        return sb.Append('(').AppendJoin(", ", Parameters.Select(p => p.Name)).Append(')').ToString();
    }
}

//These ones are defined directly in the type ... Currently only used by closures
public sealed class Method : OwnedFunction
{
    public Method(LocatableName name, ImmutableArray<TParameter>? typeParameters,
                  ImmutableArray<Parameter> parameters, TFun fType, Typ ownerType, bool isGlobal = true)
    : base(name, typeParameters, parameters, fType, ownerType, isGlobal: isGlobal)
    { }
}

//These functions are defined outside the type using the Type.functionName syntax
public sealed class ExtensionMethod : OwnedFunction
{
    public ExtensionMethod(
        LocatableName name, ImmutableArray<TParameter>? typeParameters,
        ImmutableArray<Parameter> parameters, TFun fType, Typ ownerType, bool isGlobal = true)
    : base(name, typeParameters, parameters, fType, ownerType, isGlobal: isGlobal)
    { }
}