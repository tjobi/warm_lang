using WarmLangAST.Parsed;
using WarmLangAST.Typs;

namespace WarmLangAST.Typed;

public abstract class TypedExpression : ILocatable
{
    public TypedExpression(ExpressionNode node, Typ type)
    {
        Node = node;
        Type = type;
    }

    public ExpressionNode Node { get; }
    public Typ Type { get; }

    public TextLocation Location => Node.Location;

    public override string ToString() => Node.ToString();
}
