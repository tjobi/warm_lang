using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class Parameter(string name, Typ type, int position, TextLocation loc) : LocalVariable(name, type, loc)
{
    public int Position { get; } = position;

    public Parameter(LocatableName name, Typ type, int position) : this(name.Name, type, position, name.Location) { }

    public override string ToString() => $"{Type} {Name}";
}