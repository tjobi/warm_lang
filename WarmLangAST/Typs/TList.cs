namespace WarmLangAST.Typs;

public sealed class TList : Typ
{
    public Typ InnerType { get; }

    internal TList(TextLocation location, Typ typ) : base(location)
    {
        InnerType = typ;
    }

    public override string ToString()
    {
        var innerStr = InnerType.ToString();
        return $"list<{innerStr}>";
    }
}