using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedAssignmentExpression : TypedExpression
{
    public TypedAssignmentExpression(ExpressionNode node, TypedAccess access, TypedExpression rightHandSide)
    : base(node, access.Type)
    {
        Access = access;
        RightHandSide = rightHandSide;
    }

    public TypedAccess Access { get; }
    public TypedExpression RightHandSide { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedAssignmentExpression(this);
    }

    public override string ToString()
    {
        return $"({Access} = {RightHandSide})";
    }
}