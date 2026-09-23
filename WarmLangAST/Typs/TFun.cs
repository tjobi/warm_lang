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
        if (ParameterTypes.Count > 0)
        {
            var paramTypes = string.Join(", ", ParameterTypes.Select(t => t.ToString()));
            return $"Func<{paramTypes}, {ReturnType}>";
        }
        return $"Func<{ReturnType}>";
    }
}