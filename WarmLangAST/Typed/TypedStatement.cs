using WarmLangAST.Parsed;
using WarmLangAST.Typed.Utility;

namespace WarmLangAST.Typed;

public abstract class TypedStatement(StatementNode node)
{
    public StatementNode Node { get; } = node;

    public TextLocation Location => Node.Location;
    
    public string NodeString() => Node.ToString();

    public abstract override string ToString();

    public abstract void Accept<T>(ITypedVisitor<T> visitor);
}