namespace WarmLangAST.Parsed.NameAccess;

public sealed class NameAccess : Access
{
    public string Name { get; }

    public NameAccess(LocatableName nameToken)
    :base(nameToken.Location)
    {
        Name = nameToken.Name!;
    }

    public override string ToString() => Name;
}