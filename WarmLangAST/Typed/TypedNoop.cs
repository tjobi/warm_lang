using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public class TypedNoop(StatementNode node) : TypedStatement(node)
{
    public override T Accept<T>(ITypedVisitor<T> visitor)
    {
        return visitor.VisitTypedNoop(this);
    }

    public override string ToString() => "Noop";
}