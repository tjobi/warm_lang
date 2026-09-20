using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public abstract class Variable(string name, Typ type, TextLocation loc) : TypedName(name, type, loc)
{
    public override string ToString() => $"{Type} {Name}";

    public Variable(LocatableName name, Typ type) : this(name.Name, type, name.Location) { }
}

public sealed class GlobalVariable(string name, Typ type, TextLocation loc) : Variable(name, type, loc)
{ }

public class LocalVariable(string name, Typ type, TextLocation loc) : Variable(name, type, loc)
{ }