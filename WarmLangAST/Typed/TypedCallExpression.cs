using System.Collections.Immutable;
using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedCallExpression : TypedExpression
{
    public TypedCallExpression(ExpressionNode node, TypedAccess target, ImmutableArray<TypedExpression> arguments,
                                Typ returnedType, ImmutableDictionary<Typ, Typ> appliedTypeArguments)
    : base(node, returnedType)
    {
        Target = target;
        Arguments = arguments;
        AppliedTypeArguments = appliedTypeArguments;
    }
    public TypedAccess Target { get; }
    public ImmutableArray<TypedExpression> Arguments { get; }
    public ImmutableDictionary<Typ, Typ> AppliedTypeArguments { get; }

    public override string ToString() => $"(Call '{Target}'({string.Join(",", Arguments)}))";
}