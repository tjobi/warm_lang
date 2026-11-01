using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public abstract class TypedStatement(StatementNode node)
{
    public StatementNode Node { get; } = node;

    public TextLocation Location => Node.Location;

    public abstract override string ToString();

    public abstract T Accept<T>(ITypedVisitor<T> visitor);
}