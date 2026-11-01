using System.Collections.Immutable;
using System.Text;
using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedWhileStatement : TypedStatement
{
    public TypedWhileStatement(
        StatementNode node, TypedExpression condition, 
        TypedStatement body, ImmutableArray<TypedExpression> @continue)
    : base(node)
    {
        Condition = condition;
        Body = body;
        Continue = @continue;
    }

    public TypedExpression Condition { get; }
    public TypedStatement Body { get; }
    public ImmutableArray<TypedExpression> Continue { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedWhileStatement(this);
    }

    public override string ToString()
    {
        var sb = new StringBuilder("while ");
        sb.Append(Condition);
        if(Continue.Length > 0) sb.Append(':').AppendJoin(",", Continue);
        sb.Append('{').Append(Body).Append('}');
        return sb.ToString();
    }
}