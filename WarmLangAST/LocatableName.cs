namespace WarmLangAST;

public class LocatableName(string name, TextLocation location) : ILocatable
{
    public string Name { get; } = name;
    public TextLocation Location { get; } = location;

    public override string ToString() => Name;
    public static implicit operator string(LocatableName name) => name.Name;
    public static LocatableName Dummy(string name) => new(name, TextLocation.EmptyFile);
    public static LocatableName Create(string name, TextLocation location) => new(name, location);
}