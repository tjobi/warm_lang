namespace WarmLangAST.Typs;

public sealed class TParameter(LocatableName name) : Typ(name.Location)
{
    public string Name { get; } = name.Name;

    public override string ToString() => Name;
}
