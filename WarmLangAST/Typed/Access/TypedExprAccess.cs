namespace WarmLangAST.Typed;

public sealed class TypedExprAccess : TypedAccess
{
    public TypedExprAccess(TypedExpression expression) : base(expression, expression.Type)
    {
        Expression = expression;
    }

    public TypedExpression Expression { get; }

    public override string ToString() => $"(Access {Expression})";
}
