using System.Collections.Immutable;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedListExpression(ExpressionNode node, Typ type, ImmutableArray<TypedExpression> expressions) : TypedExpression(node, type)
{
    public ImmutableArray<TypedExpression> Expressions { get; } = expressions;

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedListInitExpression(this);
    }

    public override string ToString()
    {
        return $"[{string.Join(",", Expressions)}]{Type}";
    }
}