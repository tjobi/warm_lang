using WarmLangAST.Parsed;

namespace WarmLangAST.Typed;

public sealed class TypedBinaryExpression : TypedExpression
{
    public TypedBinaryExpression(BinaryExpression node, TypedExpression left, TypedBinaryOperator op, TypedExpression right)
    : base(node, op.Type)
    {
        Left = left;
        Operator = op;
        Right = right;
    }

    public TypedExpression Left { get; }
    public TypedBinaryOperator Operator { get; }
    public TypedExpression Right { get; }
}