using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedUnaryExpression : TypedExpression
{
    public TypedUnaryExpression(ExpressionNode node, TypedUnaryOperator op, TypedExpression left)
    : base(node, op.Type)
    {
        Operator = op;
        Operand = left;
    }

    public TypedUnaryOperator Operator { get; }
    public TypedExpression Operand { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedUnaryExpression(this);
    }

    public override string ToString()
    {
        return $"({Operator.Kind} {Operand})";
    }
}