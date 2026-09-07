using System.Text;
using WarmLangAST.Typs;

namespace WarmLangAST.Parsed;

public sealed class LambdaExpression : ExpressionNode
{
    public LambdaExpression(TextLocation location,
                            IList<(Typ? type, LocatableName nameToken)> parameters,
                            BlockStatement body)
    : base(location)
    {
        Parameters = parameters;
        Body = body;
    }

    public IList<(Typ? type, LocatableName nameToken)> Parameters { get; }
    public BlockStatement Body { get; }

    public override string ToString()
    {
        var sb = new StringBuilder().Append("((");

        for (int i = 0; i < Parameters.Count; i++)
        {
            var (type, nameToken) = Parameters[i];
            if (type is not null) sb.Append(type).Append(' ');
            sb.Append(nameToken.Name);
            if (i < Parameters.Count - 1) sb.Append(", ");
        }
        sb.Append(") => ").Append(Body).Append(')');
        return sb.ToString();
    }
}
