using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public class TypedExprStatement : TypedStatement
{
    public TypedExprStatement(StatementNode syntax, TypedExpression expression)
        :base(syntax)
    {
        Expression = expression;
    }

    public TypedExpression Expression { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedExprStatement(this);
    }

    public override string ToString() => $"{Expression};";
}