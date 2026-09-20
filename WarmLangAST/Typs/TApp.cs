namespace WarmLangAST.Typs;

public sealed class TApp : Typ
{
    internal TApp(Typ typ, IList<Typ> typeArguments, ILocatable location) 
    : base(location.Location)
    {
        Type = typ;
        TypeArguments = typeArguments;
    }

    public Typ Type { get; }
    public IList<Typ> TypeArguments { get; }

    public override string ToString() 
    {
        return $"{Type}<{string.Join(",", TypeArguments)}>";
    }
}