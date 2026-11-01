using System.Collections.Immutable;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public class TypedMethodCall(ExpressionNode node, TypedAccess target, Function method, ImmutableArray<TypedExpression> expressions) : TypedExpression(node, method.ReturnType)
{
    public TypedAccess Target { get; } = target;
    public Function Method { get; } = method;
    public ImmutableArray<TypedExpression> Arguments { get; } = expressions;

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedMethodCall(this);
    }

    public override string ToString()
    {
        return $"({Target}.{Method.Name}({string.Join(",", Arguments)}))";
    }
}