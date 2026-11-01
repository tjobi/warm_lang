using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedVarDeclaration : TypedStatement
{
    public TypedVarDeclaration(StatementNode node, Variable name, TypedExpression rightHandSide)
    : base(node)
    {
        Symbol = name;
        RightHandSide = rightHandSide;
    }

    public Variable Symbol { get; }
    public TypedExpression RightHandSide { get; }

    public Typ Type => Symbol.Type;

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedVarDeclaration(this);
    }

    public override string ToString() => $"({Type} {Symbol.Name} = {RightHandSide})";
}