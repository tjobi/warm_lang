using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedBinaryExpression : TypedExpression
{
    public TypedBinaryExpression(ExpressionNode node, TypedExpression left, TypedBinaryOperator op, TypedExpression right)
    : base(node, op.Type)
    {
        Left = left;
        Operator = op;
        Right = right;
    }

    public TypedExpression Left { get; }
    public TypedBinaryOperator Operator { get; }
    public TypedExpression Right { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedBinaryExpression(this);
    }

    public override string ToString()
    {
        return $"({Left} {Operator.Kind} {Right})";
    }
}