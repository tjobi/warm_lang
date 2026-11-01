using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedLambdaExpression : TypedExpression
{
    public TypedLambdaExpression(ExpressionNode node, Function symbol)
    : base(node, symbol.Type)
    {
        Symbol = symbol;
    }

    public Function Symbol { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedLambdaExpression(this);
    }

    public override string ToString()
    {
        return $"(lambda {Symbol})";
    }
}