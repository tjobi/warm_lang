namespace WarmLangAST.Typs;

public sealed class TFun : Typ
{
    public Typ ReturnType { get; }
    public IReadOnlyList<Typ> ParameterTypes { get; }

    internal TFun(Typ returnType, IReadOnlyList<Typ> parameterTypes, TextLocation location)
    :base(location)
    {
        ReturnType = returnType;
        ParameterTypes = parameterTypes;
    }

    public override string ToString()
    {
        var paramTypes = string.Join(", ", ParameterTypes.Select(t => t.ToString()));
        return $"({paramTypes}) -> {ReturnType}";
    }
}