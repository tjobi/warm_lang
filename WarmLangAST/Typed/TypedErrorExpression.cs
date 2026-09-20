using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public class TypedErrorExpression : TypedExpression
{
    public TypedErrorExpression(ExpressionNode expr)
    : base(expr, Typ.Error(expr.Location))
    { }
}