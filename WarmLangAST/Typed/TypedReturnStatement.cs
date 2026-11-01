using System.Text;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedReturnStatement : TypedStatement
{
    public TypedReturnStatement(StatementNode node)
    : base(node) { }

    public TypedReturnStatement(StatementNode node, TypedExpression? expression)
    : base(node)
    {
        Expression = expression;
    }

    public TypedExpression? Expression { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedReturnStatement(this);
    }

    public override string ToString() => "(return" + (Expression is not null ? " " + Expression : ")");
}