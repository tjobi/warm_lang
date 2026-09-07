using WarmLangCompiler.Symbols;
using WarmLangAST.Parsed;

namespace WarmLangCompiler.Binding;

public class BoundErrorExpression : BoundExpression
{
    public BoundErrorExpression(ExpressionNode expr)
    : base(expr, TypeSymbol.Error)
    { }
}