using WarmLangAST.Parsed;

namespace WarmLangAST.Typed;

public sealed class TypedAssignment : TypedExpression
{
    public TypedAssignment(ExpressionNode node, TypedAccess access, TypedExpression rightHandSide)
    : base(node, access.Type)
    {
        Access = access;
        RightHandSide = rightHandSide;
    }

    public TypedAccess Access { get; }
    public TypedExpression RightHandSide { get; }
}