namespace WarmLangAST.Typs;

public sealed class TList(TextLocation location, Typ typ) : Typ(location)
{
    public Typ InnerType { get; } = typ;

    public override string ToString()
    {
        var innerStr = InnerType.ToString();
        return $"list<{innerStr}>";
    }
}