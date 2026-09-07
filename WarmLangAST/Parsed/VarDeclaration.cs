using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public sealed class VarDeclaration : StatementNode
{
    public LocatableName Identifier { get; }

    public Typ? Type { get; set; }
    public ExpressionNode RightHandSide { get; }


    public VarDeclaration(TextLocation typeOrVarLocation, Typ? type, LocatableName name, ExpressionNode rightHandSide)
    :base(TextLocation.FromTo(typeOrVarLocation, rightHandSide.Location))
    {
        Identifier = name;
        RightHandSide = rightHandSide;
        Type = type;
    }

    public VarDeclaration(Typ type, LocatableName name, ExpressionNode rightHandSide) 
    : this(type.Location, type, name, rightHandSide) { }

    public VarDeclaration(TextLocation typeOrVarLocation, Typ? type, LocatableName name, ILocatable equal, ExpressionNode rightHandSide)
    : this(typeOrVarLocation, type, name, rightHandSide) { }

    public override string ToString()
    {
        var rhs = RightHandSide.ToString();
        return $"({Identifier.Name!}:{Type} = {rhs})";
    }

}