namespace WarmLangAST.Typs;

public sealed class TApp : Typ
{
    public TApp(Typ typ, ILocatable _, IList<Typ> typeArguments, ILocatable angleClose ) 
    : base(TextLocation.FromTo(typ.Location, angleClose.Location))
    {
        GenericType = typ;
        TypeArguments = typeArguments;
    }

    public Typ GenericType { get; }
    public IList<Typ> TypeArguments { get; }

    public override string ToString() 
    {
        return $"{GenericType}<{string.Join(",", TypeArguments)}>";
    }
}