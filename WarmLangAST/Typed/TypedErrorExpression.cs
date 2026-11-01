using WarmLangAST.Typed;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public class TypedErrorExpression : TypedExpression
{
    public TypedErrorExpression(ExpressionNode expr)
    : base(expr, Typ.Error(expr.Location))
    { }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedErrorExpression(this);
    }

    public override string ToString()
    {
        return $"Error({Node})";
    }
}