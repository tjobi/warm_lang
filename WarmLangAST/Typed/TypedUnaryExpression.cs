using WarmLangAST.Typed;
using WarmLangAST.Parsed;

namespace WarmLangAST.Typed;

public sealed class TypedUnaryExpression : TypedExpression
{
    public TypedUnaryExpression(ExpressionNode node, TypedUnaryOperator op, TypedExpression left)
    : base(node, op.Type)
    {
        Operator = op;
        Left = left;
    }

    public TypedUnaryOperator Operator { get; }
    public TypedExpression Left { get; }
}