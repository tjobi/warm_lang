namespace WarmLangAST.Typs;

public sealed class TName : Typ
{
    internal TName(string name, TextLocation location) : base(location)
    {
        Name = name;
    }

    public new string Name { get; }

    public static implicit operator string(TName name) => name.Name;

    public override string ToString() => Name;
}