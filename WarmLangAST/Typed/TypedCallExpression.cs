using System.Collections.Immutable;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public sealed class TypedCallExpression : TypedExpression
{
    public TypedCallExpression(ExpressionNode node, 
                               TypedAccess target, Function? function,
                               ImmutableArray<TypedExpression> arguments,
                               Typ returnedType)
    : base(node, returnedType)
    {
        Target = target;
        Function = function;
        Arguments = arguments;
    }
    public TypedAccess Target { get; }
    public Function? Function { get; }
    public ImmutableArray<TypedExpression> Arguments { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedCallExpression(this);
    }

    public override string ToString() => $"({Target}({string.Join(",", Arguments)}))";
}