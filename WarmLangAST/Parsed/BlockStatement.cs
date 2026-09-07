using System.Collections.Immutable;
using System.Text;

namespace WarmLangAST.Parsed;

public sealed class BlockStatement : StatementNode
{
    public ImmutableList<StatementNode> Children { get; }

    public BlockStatement(ILocatable leftloc, IList<StatementNode> children, ILocatable rightloc)
    :base(TextLocation.FromTo(leftloc, rightloc))
    {
        Children = [.. children];
    }

    public override string ToString()
    {
        StringBuilder sb = new();
        sb.Append('{');
        for (int i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            sb.Append(child.ToString());
            if(i < Children.Count - 1)
                sb.Append(", ");
        }
        sb.Append('}');
        return sb.ToString();
    }
}