namespace WarmLangAST.Typs;

public sealed class TParameter : Typ
{
    public string Name { get; }

    internal TParameter(LocatableName name) : base(name.Location)
    {
        Name = name.Name;
    }

    public override string ToString() => Name;
}
