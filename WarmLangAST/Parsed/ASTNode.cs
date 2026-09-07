namespace WarmLangAST.Parsed;

public abstract class ASTNode(TextLocation location) : ILocatable
{
    public abstract override string ToString();

    public TextLocation Location { get; } = location;

    protected ASTNode(TextLocation from, TextLocation to)
    :this(TextLocation.FromTo(from,to)) { }
}