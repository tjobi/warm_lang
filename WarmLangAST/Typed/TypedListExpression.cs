using System.Collections.Immutable;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedListExpression(ExpressionNode node, Typ type, ImmutableArray<TypedExpression> expressions) : TypedExpression(node, type)
{
    public ImmutableArray<TypedExpression> Expressions { get; } = expressions;
}