using WarmLangAST.Parsed;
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
}