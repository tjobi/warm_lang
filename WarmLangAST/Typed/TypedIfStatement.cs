using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedIfStatement : TypedStatement
{
    public TypedIfStatement(StatementNode node, TypedExpression condition, TypedStatement then, TypedStatement? @else)
    : base(node)
    {
        Condition = condition;
        Then = then;
        Else = @else;
    }

    public TypedExpression Condition { get; }
    public TypedStatement Then { get; }
    public TypedStatement? Else { get; }

    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedIfStatement(this);
    }

    public override string ToString() => $$$"""if {{{Condition}}} { {{{Then}}} } else { {{{Else}}} }""";
}