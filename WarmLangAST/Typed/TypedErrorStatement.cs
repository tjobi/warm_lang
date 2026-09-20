using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public sealed class TypedErrorStatement : TypedStatement
{
    public TypedErrorStatement(StatementNode node)
    : base(node) { }

    public override void Accept<T>(ITypedVisitor<T> visitor)
    {
        visitor.VisitTypedErrorStatement(this);
    }

    public override string ToString() => $"Error ({NodeString()})";
}