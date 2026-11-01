using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedTypeConversionExpression : TypedExpression
{
    public TypedTypeConversionExpression(ExpressionNode node, Typ type, TypedExpression expression) 
    : base(node, type)
    {
        Expression = expression;
    }

    public TypedExpression Expression { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedTypeConversionExpression(this);
    }

    public override string ToString()
    {
        return $"(cast<{Type}>({Expression}))";
    }
}