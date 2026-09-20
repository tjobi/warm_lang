using WarmLangAST.Typed;
using WarmLangAST.Parsed;

namespace WarmLangAST.Typed;

public sealed class TypedLambdaExpression : TypedExpression
{
    public TypedLambdaExpression(ExpressionNode node, Function symbol)
    : base(node, symbol.Type)
    {
        Symbol = symbol;
    }

    public Function Symbol { get; }
}