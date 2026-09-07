namespace WarmLangAST;

public sealed class LocatableName(string name, TextLocation location) : ILocatable
{
    public string Name { get; } = name;
    public TextLocation Location { get; } = location;

    public override string ToString() => Name;
}