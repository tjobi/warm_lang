using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public sealed class FieldDeclaration(Typ type, LocatableName name) 
    : ASTNode(type.Location, name.Location)
{
    public Typ Type { get; } = type;
    public LocatableName Name { get; } = name;

    public override string ToString() => $"({Name.Name}:{Type})";
}