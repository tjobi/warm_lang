using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public sealed class ObjectInitExpression : ExpressionNode
{
    public ObjectInitExpression(Typ objectType, ILocatable curlOpen, List<(LocatableName, ExpressionNode)> exprs, ILocatable curlClose)
    : base(TextLocation.FromTo(objectType.Location, curlClose.Location))
    {
        ObjectType = objectType;
        Members = exprs;
    }

    public Typ ObjectType { get; }
    public List<(LocatableName NameToken, ExpressionNode Rhs)> Members { get; }
    public string Name => ObjectType.ToString();
    public override string ToString()
    {
        var sb = new StringBuilder().Append("(Init ").Append(Name).Append('{');
        for (int i = 0; i < Members.Count; i++)
        {
            var (n, r) = Members[i];
            sb.Append('(').Append(n.Name).Append('=').Append(r).Append(')');
            if(i < Members.Count-1) sb.Append(", ");
        }
        return sb.Append("})").ToString();
    }
}